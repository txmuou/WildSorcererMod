using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Powers;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Mechanics;

public static partial class WildMagicSurge
{
    private static IReadOnlyList<SurgeEntry> NegativeSurges { get; } =
    [
        new(
            "DOUBT",
            "疑惑：你获得 1 层虚弱",
            "Doubt: Gain 1 Weak",
            0.8f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<WeakPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "INJURED",
            "受伤：你获得 1 层易伤",
            "Injured: Gain 1 Vulnerable",
            0.2f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<VulnerablePower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "SHAME",
            "羞耻：你获得 1 层脆弱",
            "Shame: Gain 1 Frail",
            0.8f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<FrailPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "REGRET",
            "悔恨：在你的回合结束时，每有一张手牌就失去 1 点生命",
            "Regret: At the end of your turn, lose 1 HP for each card in your hand",
            1.0f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<RegretSurgePower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "PAIN",
            "疼痛：这个回合，你每打出一张牌，失去 1 点生命",
            "Pain: Whenever you play a card this turn, lose 1 HP",
            0.5f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<PainSurgePower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "HALLUCINATION",
            "幻觉：本回合下一张牌耗能增加 1",
            "Hallucination: The next card you play this turn costs 1 more Energy",
            0.5f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<HallucinationPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "FATIGUE",
            "疲惫：这回合你无法再抽牌",
            "Fatigue: You cannot draw any more cards this turn",
            0.5f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<NoDrawPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "GREASY",
            "油腻：在弃牌堆加入 1 张粘液",
            "Greasy: Add 1 Slimed to your discard pile",
            1.0f,
            async (_, combat, player, _) =>
            {
                var slimed = combat.CreateCard<Slimed>(player);
                await CardPileCmd.AddGeneratedCardToCombat(slimed, PileType.Discard, player);
            }),
        new(
            "CURSED",
            "诅咒：在手牌中加入 1 张随机诅咒",
            "Cursed: Add a random Curse to your hand for this combat",
            0.2f,
            async (_, combat, player, _) =>
            {
                var cursePool = ModelDb.CardPool<CurseCardPool>();
                var canonical = PickRandomFromPool(
                    cursePool,
                    player,
                    c => c.Id.Entry != "ASCENDERS_BANE" && c.Id.Entry != "CURSE_OF_THE_BELL");
                if (canonical == null) return;

                var card = combat.CreateCard(canonical, player);
                await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
            }),
        new(
            "MALICE",
            "恶意：在抽牌堆中加入 1 张随机状态卡",
            "Malice: Shuffle a random Status card into your draw pile",
            0.5f,
            async (_, combat, player, _) =>
            {
                var statusPool = ModelDb.CardPool<StatusCardPool>();
                var canonical = PickRandomFromPool(statusPool, player);
                if (canonical == null) return;

                var card = combat.CreateCard(canonical, player);
                await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Draw, player, CardPilePosition.Random);
            }),
        new(
            "CLUMSY",
            "笨拙：下回合少抽 1 张牌",
            "Clumsy: Draw 1 fewer card next turn",
            1.0f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<ClumsySurgePower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "SLOT_LEAK",
            "魔力泄漏：失去 1 点当前环位",
            "Slot Leak: Lose 1 Spell Slot",
            0.8f,
            (_, _, player, _) =>
            {
                if (CustomResources<SpellSlotResource>.TryGet(player.PlayerCombatState, out var slots) && slots.Amount > 0)
                {
                    slots.LoseSlotsWithoutSpendTracking(1);
                }
                return Task.CompletedTask;
            }),
        new(
            "ARCANE_BURN",
            "灼热反噬：在弃牌堆加入 1 张灼伤",
            "Arcane Burn: Add 1 Burn to your discard pile",
            0.9f,
            async (_, combat, player, _) =>
            {
                var burn = combat.CreateCard<Burn>(player);
                await CardPileCmd.AddGeneratedCardToCombat(burn, PileType.Discard, player);
            }),
        new(
            "DAZED_MIND",
            "思维恍惚：在抽牌堆加入 2 张晕眩",
            "Dazed Mind: Shuffle 2 Dazed into your draw pile",
            0.8f,
            async (_, combat, player, _) =>
            {
                for (var i = 0; i < 2; i++)
                {
                    var dazed = combat.CreateCard<Dazed>(player);
                    await CardPileCmd.AddGeneratedCardToCombat(dazed, PileType.Draw, player, CardPilePosition.Random);
                }
            }),
        new(
            "VOID_SIPHON",
            "虚空虹吸：在抽牌堆加入 1 张虚空",
            "Void Siphon: Shuffle 1 Void into your draw pile",
            0.6f,
            async (_, combat, player, _) =>
            {
                var voidCard = combat.CreateCard<MegaCrit.Sts2.Core.Models.Cards.Void>(player);
                await CardPileCmd.AddGeneratedCardToCombat(voidCard, PileType.Draw, player, CardPilePosition.Random);
            }),
        new(
            "SHATTERED_GUARD",
            "护盾碎裂：失去当前一半格挡，本回合无法从卡牌获得格挡",
            "Shattered Guard: Lose half your Block and cannot gain Block from cards this turn",
            0.4f,
            async (ctx, _, player, source) =>
            {
                var loss = Math.Ceiling(player.Creature.Block / 2m);
                if (loss > 0)
                {
                    await CreatureCmd.LoseBlock(ctx, player.Creature, loss, player.Creature);
                }
                await PowerCmd.Apply<NoBlockPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "ENERGY_DRAIN",
            "魔能枯竭：失去 1 点当前能量",
            "Energy Drain: Lose 1 Energy",
            0.7f,
            async (_, _, player, _) =>
            {
                if ((player.PlayerCombatState?.Energy ?? 0) > 0)
                {
                    await PlayerCmd.LoseEnergy(1m, player);
                }
            }),
        new(
            "ENEMY_EMPOWER",
            "魔力外溢：所有敌人获得 1 点力量",
            "Mana Spill: ALL enemies gain 1 Strength",
            0.6f,
            async (ctx, combat, player, source) =>
            {
                foreach (var enemy in combat.HittableEnemies.ToList())
                {
                    await PowerCmd.Apply<StrengthPower>(ctx, enemy, 1m, player.Creature, source as CardModel);
                }
            }),
        new(
            "ENEMY_FORTIFY",
            "敌阵庇护：所有敌人获得 8 点格挡",
            "Enemy Fortify: ALL enemies gain 8 Block",
            0.9f,
            async (_, combat, _, _) =>
            {
                foreach (var enemy in combat.HittableEnemies.ToList())
                {
                    await CreatureCmd.GainBlock(enemy, 8m, ValueProp.Unpowered, null);
                }
            }),
        new(
            "LIFE_SIPHON",
            "生命蚀刻：下回合开始时失去 4 点生命",
            "Life Siphon: Lose 4 HP at the start of your next turn",
            0.7f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<LifeErosionPower>(ctx, player.Creature, 4m, player.Creature, source as CardModel);
            })
    ];
}
