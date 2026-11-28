using BaseLib.Abstracts;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Gold;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Mechanics;

public static partial class WildMagicSurge
{
    private static IReadOnlyList<SurgeEntry> NeutralSurges { get; } =
    [
        new(
            "WILD_FIREBALL",
            "狂野火球：对所有敌人造成 10 点伤害，自身受到 3 点伤害",
            "Wild Fireball: Deal 10 damage to ALL enemies and 3 to yourself",
            0.8f,
            async (ctx, combat, player, _) =>
            {
                await CreatureCmd.Damage(ctx, combat.HittableEnemies, 10m, ValueProp.Unpowered, player.Creature);
                await CreatureCmd.Damage(ctx, player.Creature, 3m, ValueProp.Unpowered, player.Creature);
            }),
        new(
            "MANA_BACKLASH",
            "魔力反噬：受到 3 点伤害，获得 2 点能量",
            "Mana Backlash: Take 3 damage and gain 2 Energy",
            1.0f,
            async (ctx, _, player, _) =>
            {
                await CreatureCmd.Damage(ctx, player.Creature, 3m, ValueProp.Unpowered, player.Creature);
                await PlayerCmd.GainEnergy(2m, player);
            }),
        new(
            "RAMPAGE",
            "暴走：持续抽牌直到抽到非攻击牌，途中抽到的攻击牌会自动打出",
            "Rampage: Draw cards until you draw a non-Attack card, auto-playing each Attack drawn",
            0.2f,
            async (ctx, combat, player, _) =>
            {
                const int maxDraws = 50;
                for (var i = 0; i < maxDraws; i++)
                {
                    if (combat.HittableEnemies.Count == 0) break;

                    var drawn = await CardPileCmd.Draw(ctx, player);
                    if (drawn == null) break;

                    if (drawn.Type != CardType.Attack)
                    {
                        break;
                    }

                    Creature? target = null;
                    if (drawn.TargetType == TargetType.AnyEnemy)
                    {
                        target = PickRandomEnemy(combat, player);
                        if (target == null) break;
                    }

                    await CardCmd.AutoPlay(ctx, drawn, target);
                }
            }),
        new(
            "PURIFY",
            "净化：选择并消耗 1 张手牌",
            "Purify: Choose and Exhaust 1 card in your hand",
            1.0f,
            async (ctx, _, player, source) =>
            {
                var hand = player.PlayerCombatState?.Hand.Cards;
                if (hand == null || hand.Count == 0) return;

                var prefs = new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, 1);
                var selected = await CardSelectCmd.FromHand(ctx, player, prefs, null, source ?? player.Character);
                foreach (var card in selected)
                {
                    await CardCmd.Exhaust(ctx, card);
                }
            }),
        new(
            "TACTICS",
            "战术：选择并丢弃 1 张手牌",
            "Tactics: Choose and Discard 1 card in your hand",
            1.0f,
            async (ctx, _, player, source) =>
            {
                var hand = player.PlayerCombatState?.Hand.Cards;
                if (hand == null || hand.Count == 0) return;

                var prefs = new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, 1);
                var selected = await CardSelectCmd.FromHandForDiscard(ctx, player, prefs, null, source ?? player.Character);
                foreach (var card in selected)
                {
                    await CardCmd.Discard(ctx, card);
                }
            }),
        new(
            "CHAOS_EXCHANGE",
            "混沌置换：丢弃所有手牌，然后抽等量的牌",
            "Chaos Exchange: Discard your hand, then draw that many cards",
            0.9f,
            async (ctx, combat, player, _) =>
            {
                var hand = player.PlayerCombatState?.Hand.Cards.ToList();
                if (hand == null || hand.Count == 0) return;

                var count = hand.Count;
                foreach (var card in hand)
                {
                    await CardCmd.Discard(ctx, card);
                }
                if (count > 0 && IsCombatActiveForSurge(player, combat))
                {
                    await CardPileCmd.Draw(ctx, count, player);
                }
            }),
        new(
            "BLOOD_WEAVE",
            "血契充能：失去 2 点生命，回复 3 点环位",
            "Blood Weave: Lose 2 HP and recover 3 Spell Slots",
            0.8f,
            async (ctx, _, player, _) =>
            {
                await CreatureCmd.Damage(ctx, player.Creature, 2m, ValueProp.Unblockable | ValueProp.Unpowered, player.Creature);
                if (CustomResources<SpellSlotResource>.TryGet(player.PlayerCombatState, out var slots)
                    && slots.Amount < slots.EffectiveMaxSlots)
                {
                    var recover = Math.Min(3, slots.EffectiveMaxSlots - slots.Amount);
                    if (recover > 0)
                    {
                        slots.ModifyAmount(recover);
                    }
                }
            }),
        new(
            "SYMMETRIC_STRENGTH",
            "狂热共鸣：你与所有敌人均获得 2 点力量",
            "Frenzied Resonance: You and ALL enemies gain 2 Strength",
            0.7f,
            async (ctx, combat, player, source) =>
            {
                await PowerCmd.Apply<StrengthPower>(ctx, player.Creature, 2m, player.Creature, source as CardModel);
                foreach (var enemy in combat.HittableEnemies.ToList())
                {
                    await PowerCmd.Apply<StrengthPower>(ctx, enemy, 2m, player.Creature, source as CardModel);
                }
            }),
        new(
            "SHARED_VULNERABILITY",
            "玻璃大炮：你与所有敌人均获得 1 层易伤",
            "Glass Cannon: You and ALL enemies gain 1 Vulnerable",
            0.6f,
            async (ctx, combat, player, source) =>
            {
                await PowerCmd.Apply<VulnerablePower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
                foreach (var enemy in combat.HittableEnemies.ToList())
                {
                    await PowerCmd.Apply<VulnerablePower>(ctx, enemy, 1m, player.Creature, source as CardModel);
                }
            })
    ];

    private static SurgeEntry CreateEnemySpeechSurge(string id, float weight, string lineZhs, string lineEng) =>
        new(
            id,
            "你尴尬地脚趾抠地！",
            "You curl your toes in sheer awkwardness!",
            weight,
            (_, combat, player, _) =>
            {
                var enemy = PickRandomEnemy(combat, player);
                if (enemy != null)
                {
                    ShowSpeechBubble(enemy, lineZhs, lineEng, VfxColor.White, 3.6);
                }
                return Task.CompletedTask;
            });

    private static IReadOnlyList<SurgeEntry> FunSurges { get; } =
    [
        new(
            "SQUAWK",
            "咔咔！：你突然有股大喊一声的冲动",
            "Caw Caw!: You feel an overwhelming urge to squawk",
            1.0f,
            (_, _, player, _) =>
            {
                SfxCmd.Play("event:/sfx/enemy/enemy_attacks/cultists/cultists_buff_calcified");
                ShowSpeechBubble(player.Creature, "咔咔！！", "CAW CAAAW!!", VfxColor.Cyan);
                return Task.CompletedTask;
            }),
        new(
            "BIASED_COGNITION",
            "偏差认知：获得 4 点集中。在你的回合开始时，失去 1 点集中",
            "Biased Cognition: Gain 4 Focus. At the start of your turn, lose 1 Focus",
            0.8f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<FocusPower>(ctx, player.Creature, 4m, player.Creature, source as CardModel);
                await PowerCmd.Apply<BiasedCognitionPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "BLUE_SKIN",
            "你的皮肤在魔力闪烁下变成了蓝色！",
            "Your skin turns blue in a flash of wild magic!",
            1.0f,
            (_, _, player, _) =>
            {
                ApplyCombatSkinTint(player.Creature, new Color(0.30f, 0.65f, 1.0f, 1f));
                return Task.CompletedTask;
            }),
        new(
            "UNCONTROLLABLE_GIGGLE",
            "莫名其妙的笑声在战场上回荡，连怪物都一脸迷惑！",
            "Unexplained laughter echoes across the room, leaving monsters baffled!",
            1.0f,
            (_, combat, player, _) =>
            {
                PlayOneShotLaughSfx();
                var enemy = PickRandomEnemy(combat, player);
                if (enemy != null)
                {
                    ShowSpeechBubble(enemy, "……她在笑什么？", "...What's so funny?", VfxColor.White);
                }
                return Task.CompletedTask;
            }),
        CreateEnemySpeechSurge("SPEECH_1", 1.0f, "天上天下，唯我独尊！", "Throughout Heaven and Earth, I alone am the honored one!"),
        CreateEnemySpeechSurge("SPEECH_2", 1.0f, "注意，时间并没有暂停。", "Note: time has NOT stopped."),
        CreateEnemySpeechSurge("SPEECH_3", 1.0f, "安8分钱", "*teleports behind you* Nothing personnel, kid."),
        CreateEnemySpeechSurge("SPEECH_4", 1.0f, "过家家就到此为止了。", "Playtime is over."),
        CreateEnemySpeechSurge("SPEECH_5", 1.0f, "你的痛苦很美味。", "Your suffering is delicious."),
        CreateEnemySpeechSurge("SPEECH_6", 1.0f, "真是无趣，下一秒我就会忘记你吧。", "How dull. I'll forget you by the next second."),
        CreateEnemySpeechSurge("SPEECH_7", 1.0f, "我的拳头想喝血了。", "My fists thirst for blood."),
        CreateEnemySpeechSurge("SPEECH_8", 1.0f, "你触碰了我的逆鳞。", "You have touched my reverse scale."),
        CreateEnemySpeechSurge("SPEECH_9", 0.6f, "呀嘞呀嘞，又是轻松的战斗~", "Yare yare, another effortless fight~"),
        CreateEnemySpeechSurge("SPEECH_10", 1.0f, "借过一下！", "Excuse me, coming through!")
    ];
}
