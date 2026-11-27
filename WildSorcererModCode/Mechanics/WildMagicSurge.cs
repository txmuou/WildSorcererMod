using BaseLib.Abstracts;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Powers;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Mechanics;

/// <summary>
/// 狂野魔法浪涌（Wild Magic Surge）核心触发器与加权随机效果表。
/// </summary>
public static class WildMagicSurge
{
    public sealed record SurgeEntry(
        string Id,
        string NameZhs,
        string NameEng,
        float Weight,
        Func<PlayerChoiceContext, ICombatState, Player, AbstractModel?, Task> Execute);

    internal static Creature? PickRandomEnemy(ICombatState combat, Player player)
    {
        var enemies = combat.HittableEnemies;
        if (enemies.Count == 0) return null;

        var index = player.RunState.Rng.CombatCardGeneration.NextInt(enemies.Count);
        return enemies[index];
    }

    private static bool IsCardAllowedForRunMode(CardModel card, Player player)
    {
        var isMultiplayer = player.RunState.Players.Count > 1;
        if (card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly && !isMultiplayer)
            return false;
        if (card.MultiplayerConstraint == CardMultiplayerConstraint.SingleplayerOnly && isMultiplayer)
            return false;
        if (!isMultiplayer && card.TargetType is TargetType.AnyAlly or TargetType.AllAllies)
            return false;

        return true;
    }

    internal static CardModel? PickRandomFromPool(CardPoolModel pool, Player player, Func<CardModel, bool>? filter = null)
    {
        var candidates = pool.AllCards
            .Where(card => IsCardAllowedForRunMode(card, player) && (filter == null || filter(card)))
            .ToList();
        if (candidates.Count == 0) return null;

        var index = player.RunState.Rng.CombatCardGeneration.NextInt(candidates.Count);
        return candidates[index];
    }

    internal static CardModel? PickRandomFromOtherCharacters(Player player, CardType? cardType = null, CardRarity? rarityFilter = null)
    {
        CardPoolModel[] otherPools =
        [
            ModelDb.CardPool<IroncladCardPool>(),
            ModelDb.CardPool<SilentCardPool>(),
            ModelDb.CardPool<DefectCardPool>(),
            ModelDb.CardPool<RegentCardPool>(),
            ModelDb.CardPool<NecrobinderCardPool>()
        ];

        var candidates = new List<CardModel>();
        foreach (var pool in otherPools)
        {
            foreach (var card in pool.AllCards)
            {
                if (!IsCardAllowedForRunMode(card, player)) continue;
                if (!card.CanBeGeneratedInCombat) continue;
                if (cardType.HasValue && card.Type != cardType.Value) continue;
                if (card.Type is CardType.Status or CardType.Curse or CardType.Quest) continue;

                if (rarityFilter.HasValue)
                {
                    if (card.Rarity != rarityFilter.Value) continue;
                }
                else if (card.Rarity is not (CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare))
                {
                    continue;
                }

                candidates.Add(card);
            }
        }

        if (candidates.Count == 0) return null;

        var index = player.RunState.Rng.CombatCardGeneration.NextInt(candidates.Count);
        return candidates[index];
    }

    /// <summary>
    /// 狂野魔法浪涌加权随机表（与设计表「狂野魔法浪涌表」完全同步，共 36 项）。
    /// </summary>
    public static IReadOnlyList<SurgeEntry> SurgeTable { get; } =
    [
        new(
            "ARCANE_SURGE",
            "奥术涌动：获得 1 点能量",
            "Arcane Surge: Gain 1 Energy",
            1.0f,
            async (_, _, player, _) =>
            {
                await PlayerCmd.GainEnergy(1m, player);
            }),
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
            "MAGE_BARRIER",
            "魔力护盾：获得 5 点格挡",
            "Mage Barrier: Gain 5 Block",
            1.0f,
            async (_, _, player, _) =>
            {
                await CreatureCmd.GainBlock(player.Creature, 5m, ValueProp.Unpowered, null);
            }),
        new(
            "WEAVE_ECHO",
            "魔网回响：回复 1 点环位",
            "Weave Echo: Recover 1 Spell Slot",
            1.0f,
            (_, _, player, _) =>
            {
                if (CustomResources<SpellSlotResource>.TryGet(player.PlayerCombatState, out var slots)
                    && slots.Amount < slots.EffectiveMaxSlots)
                {
                    slots.ModifyAmount(1);
                }
                return Task.CompletedTask;
            }),
        new(
            "HEX_OF_FRAILTY",
            "脆弱诅咒：给予随机敌人 1 层易伤",
            "Hex of Frailty: Apply 1 Vulnerable to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null)
                {
                    await PowerCmd.Apply<VulnerablePower>(ctx, target, 1m, player.Creature, source as CardModel);
                }
            }),
        new(
            "FOG_OF_WEAKNESS",
            "衰弱迷雾：给予随机敌人 1 层虚弱",
            "Fog of Weakness: Apply 1 Weak to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null)
                {
                    await PowerCmd.Apply<WeakPower>(ctx, target, 1m, player.Creature, source as CardModel);
                }
            }),
        new(
            "MAGIC_OVERLOAD",
            "魔力激荡：获得 1 点力量",
            "Magic Overload: Gain 1 Strength",
            1.0f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<StrengthPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "HASTE",
            "时空加速：获得 1 点敏捷",
            "Time Surge: Gain 1 Dexterity",
            0.8f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<DexterityPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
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
            "EXTRA_TURN",
            "时间静止：获得额外一回合",
            "Time Stop: Take an extra turn",
            0.1f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<WildSorcererMod.WildSorcererModCode.Powers.ExtraTurnPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "SQUAWK",
            "咔咔！：你觉得自己有开腔的欲望",
            "Caw Caw!: You feel an overwhelming urge to squawk.",
            1.0f,
            (_, _, _, _) =>
            {
                SfxCmd.Play("event:/sfx/enemy/enemy_attacks/cultists/cultists_buff_calcified");
                return Task.CompletedTask;
            }),
        new(
            "ENLIGHTENMENT",
            "开悟：在这个回合，你当前手牌中所有牌的耗能降低至 1",
            "Enlightenment: Reduce the cost of all cards in your hand to 1 this turn",
            1.0f,
            (_, _, player, _) =>
            {
                var hand = player.PlayerCombatState?.Hand.Cards;
                if (hand != null)
                {
                    foreach (var card in hand)
                    {
                        if (!card.EnergyCost.CostsX && card.EnergyCost.GetResolved() > 1)
                        {
                            card.EnergyCost.SetThisTurn(1, true);
                        }
                    }
                }
                return Task.CompletedTask;
            }),
        new(
            "JUMP",
            "跳跃：抽 1 张牌",
            "Jump: Draw 1 card",
            1.0f,
            async (ctx, _, player, _) =>
            {
                await CardPileCmd.Draw(ctx, 1m, player);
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
            "ENHANCE",
            "强化：选择并升级 1 张手牌",
            "Enhance: Choose and Upgrade 1 card in your hand",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                if (!IsCombatActiveForSurge(player, combat)) return;

                var hand = player.PlayerCombatState?.Hand.Cards;
                if (hand == null || !hand.Any(c => c.IsUpgradable)) return;

                var selected = await CardSelectCmd.FromHandForUpgrade(ctx, player, source ?? player.Character);
                if (selected != null
                    && IsCombatActiveForSurge(player, combat)
                    && selected.Pile?.Type == PileType.Hand
                    && selected.IsUpgradable)
                {
                    CardCmd.Upgrade(selected);
                }
            }),
        new(
            "BACKSTAB",
            "背刺：对 1 个随机敌人造成 10 点伤害",
            "Backstab: Deal 10 damage to a random enemy",
            1.0f,
            async (ctx, combat, player, _) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null)
                {
                    await CreatureCmd.Damage(ctx, target, 10m, ValueProp.Unpowered, player.Creature);
                }
            }),
        new(
            "STORE",
            "储存：本回合保留你的手牌",
            "Store: Retain your hand this turn",
            1.0f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<RetainHandPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "MADNESS",
            "疯狂：使 1 张随机手牌在本场战斗中耗能变为 0",
            "Madness: Reduce the cost of a random card in your hand to 0 this combat",
            0.5f,
            (_, _, player, _) =>
            {
                var hand = player.PlayerCombatState?.Hand.Cards;
                if (hand == null || hand.Count == 0) return Task.CompletedTask;

                var candidates = hand.Where(c => !c.EnergyCost.CostsX && c.EnergyCost.GetResolved() > 0).ToList();
                if (candidates.Count == 0)
                {
                    candidates = hand.Where(c => !c.EnergyCost.CostsX).ToList();
                }
                if (candidates.Count == 0) return Task.CompletedTask;

                var chosen = candidates[player.RunState.Rng.CombatCardGeneration.NextInt(candidates.Count)];
                chosen.EnergyCost.SetThisCombat(0);
                return Task.CompletedTask;
            }),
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
            "RAMPAGE",
            "暴走：抽牌直到抽到一张非攻击牌，如果抽到了攻击牌则自动打出。",
            "Rampage: Draw cards until you draw a non-Attack card. Auto-play each Attack drawn.",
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
            "SLOW",
            "缓慢：使 1 个随机敌人获得缓慢",
            "Slow: Apply Slow to a random enemy",
            0.8f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null)
                {
                    await PowerCmd.Apply<SlowPower>(ctx, target, 1m, player.Creature, source as CardModel);
                }
            }),
        new(
            "FLASH_OF_INSIGHT",
            "灵光一闪：将一张其他角色的随机技能卡加入手牌，这张牌在本回合可以免费打出",
            "Flash of Insight: Add a random Skill from another character to your hand. It is free to play this turn.",
            1.0f,
            async (_, combat, player, _) =>
            {
                var canonical = PickRandomFromOtherCharacters(player, CardType.Skill);
                if (canonical == null) return;

                var card = combat.CreateCard(canonical, player);
                card.SetToFreeThisTurn();
                await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
            }),
        new(
            "STROKE_OF_GENIUS",
            "灵机一动：将一张其他角色的随机攻击卡加入手牌，这张牌在本回合可以免费打出",
            "Stroke of Genius: Add a random Attack from another character to your hand. It is free to play this turn.",
            1.0f,
            async (_, combat, player, _) =>
            {
                var canonical = PickRandomFromOtherCharacters(player, CardType.Attack);
                if (canonical == null) return;

                var card = combat.CreateCard(canonical, player);
                card.SetToFreeThisTurn();
                await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
            }),
        new(
            "EXCAVATE",
            "挖掘：随机获得一个只在本场战斗生效的遗物",
            "Excavate: Gain a random relic for this combat only",
            0.2f,
            async (_, _, player, _) =>
            {
                await CombatTemporaryRelics.ExcavateAsync(player);
            }),
        new(
            "SCRAWL",
            "潦草急就：抽牌直到手牌上限",
            "Scrawl: Draw cards until your hand is full",
            0.5f,
            async (ctx, _, player, _) =>
            {
                _scrawlTriggeredThisTurn = true;
                var hand = player.PlayerCombatState?.Hand;
                if (hand == null) return;

                var toDraw = CardPile.MaxCardsInHand - hand.Cards.Count;
                if (toDraw > 0)
                {
                    await CardPileCmd.Draw(ctx, toDraw, player);
                }
            })
    ];

    /// <summary>
    /// 灾难加权随机表（「奇迹于你」激活后取代狂野魔法浪涌表，共 20 项，仅对敌方生效）。
    /// </summary>
    public static IReadOnlyList<SurgeEntry> CalamityTable { get; } =
    [
        new(
            "CALAMITY_WEAK",
            "虚脱：给予随机敌人 2 层虚弱",
            "Exhaustion: Apply 2 Weak to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<WeakPower>(ctx, target, 2m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_VULNERABLE",
            "破绽：给予随机敌人 2 层易伤",
            "Opening: Apply 2 Vulnerable to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<VulnerablePower>(ctx, target, 2m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_DOUBLE_DEBUFFS",
            "恶化：将随机敌人的负面效果翻倍",
            "Escalation: Double all numerical debuffs on a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target == null || !target.IsAlive) return;

                var cardSource = source as CardModel;
                var debuffs = target.Powers
                    .Where(p => p.Type == PowerType.Debuff
                        && p.StackType == PowerStackType.Counter
                        && p.Amount != 0
                        && p is not (SlowPower or HideousLaughterPower))
                    .ToList();

                foreach (var p in debuffs)
                {
                    if (!target.IsAlive) break;
                    if (p is CharmPower charm && charm.Amount > 0)
                    {
                        await CharmPower.ApplyCharmAsync(ctx, target, charm.Amount, player.Creature, cardSource);
                    }
                    else if (target.Powers.Contains(p) && p.Amount != 0)
                    {
                        await PowerCmd.ModifyAmount(ctx, p, p.Amount, player.Creature, cardSource);
                    }
                }
            }),
        new(
            "CALAMITY_METEOR",
            "天谴：下个回合开始时，所有敌人受到 30 点伤害",
            "Skyfall: At the start of next turn, ALL enemies take 30 damage",
            1.0f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<CalamityMeteorPower>(ctx, player.Creature, 30m, player.Creature, source as CardModel);
            }),
        new(
            "CALAMITY_PAIN_LINK",
            "剧痛：这个回合，你每打出一张牌，该随机敌人就失去 5 点生命",
            "Agony: Whenever you play a card this turn, a random enemy loses 5 HP",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<PainSurgePower>(ctx, target, 5m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_SAP_STRENGTH",
            "脱力：所有敌人减少 2 点力量",
            "Enfeeblement: ALL enemies lose 2 Strength",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                foreach (var enemy in combat.HittableEnemies.Where(e => e.IsAlive).ToList())
                {
                    if (enemy.IsAlive)
                    {
                        await PowerCmd.Apply<StrengthPower>(ctx, enemy, -2m, player.Creature, source as CardModel);
                    }
                }
            }),
        new(
            "CALAMITY_POISON",
            "剧毒：给予随机敌人 10 层中毒",
            "Venom: Apply 10 Poison to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<PoisonPower>(ctx, target, 10m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_DOOM",
            "灾厄：给予随机敌人 30 点灾厄",
            "Impending Doom: Apply 30 Doom to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<DoomPower>(ctx, target, 30m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_STRIKE",
            "横祸：对随机敌人造成 15 点伤害",
            "Freak Accident: Deal 15 damage to a random enemy",
            1.0f,
            async (ctx, combat, player, _) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await CreatureCmd.Damage(ctx, target, 15m, ValueProp.Unpowered, player.Creature);
                }
            }),
        new(
            "CALAMITY_CHARM",
            "迷魂：给予随机敌人 20 点魅惑",
            "Infatuation: Apply 20 Charm to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await CharmPower.ApplyCharmAsync(ctx, target, 20m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_EXPOSED",
            "命门：使 1 名随机敌人本回合受到的攻击伤害变为 1.5 倍",
            "Vital Exposed: A random enemy takes 1.5x Attack damage this turn",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<CalamityExposedPower>(ctx, target, 50m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_SHATTER",
            "崩解：去除所有敌人的格挡值和人工制品，并造成 10 点伤害",
            " Ward Shatter: Remove all Block and Artifact from ALL enemies, then deal 10 damage",
            1.0f,
            async (ctx, combat, player, _) =>
            {
                var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsAlive) continue;
                    if (enemy.Block > 0)
                    {
                        await CreatureCmd.LoseBlock(ctx, enemy, enemy.Block, player.Creature);
                    }
                    if (enemy.IsAlive && enemy.HasPower<ArtifactPower>())
                    {
                        await PowerCmd.Remove<ArtifactPower>(enemy);
                    }
                }

                var aliveAfterStrip = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
                if (aliveAfterStrip.Count > 0)
                {
                    await CreatureCmd.Damage(ctx, aliveAfterStrip, 10m, ValueProp.Unpowered, player.Creature);
                }
            }),
        new(
            "CALAMITY_DEBILITATE",
            "摧残：给予随机敌人 2 层摧残",
            "Debilitate: Apply 2 Debilitate to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<DebilitatePower>(ctx, target, 2m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_MIRE",
            "泥沼：给予所有敌人 1 层易伤与 1 层虚弱",
            "Quagmire: Apply 1 Vulnerable and 1 Weak to ALL enemies",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var cardSource = source as CardModel;
                foreach (var enemy in combat.HittableEnemies.Where(e => e.IsAlive).ToList())
                {
                    if (!enemy.IsAlive) continue;
                    await PowerCmd.Apply<VulnerablePower>(ctx, enemy, 1m, player.Creature, cardSource);
                    if (enemy.IsAlive)
                    {
                        await PowerCmd.Apply<WeakPower>(ctx, enemy, 1m, player.Creature, cardSource);
                    }
                }
            }),
        new(
            "CALAMITY_LIGHTNING",
            "落雷：对随机敌人造成 6 点伤害 4 次",
            "Chain Bolt: Deal 6 damage to a random enemy 4 times",
            1.0f,
            async (ctx, combat, player, _) =>
            {
                for (var i = 0; i < 4; i++)
                {
                    var target = PickRandomEnemy(combat, player);
                    if (target == null || !target.IsAlive) break;
                    await CreatureCmd.Damage(ctx, target, 6m, ValueProp.Unpowered, player.Creature);
                }
            }),
        new(
            "CALAMITY_SPELL_BANE",
            "蚀骨：本回合所有敌人从法术中受到的伤害提高 50%",
            "Arcane Rupture: ALL enemies take 50% more damage from Spells this turn",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var cardSource = source as CardModel;
                foreach (var enemy in combat.HittableEnemies.Where(e => e.IsAlive).ToList())
                {
                    if (enemy.IsAlive)
                    {
                        await PowerCmd.Apply<ElementalBanePower>(ctx, enemy, 50m, player.Creature, cardSource);
                    }
                }
            })
    ];

    private static bool _scrawlTriggeredThisTurn;

    private static bool CanRollEntry(SurgeEntry entry, Player player)
    {
        // 「潦草急就」与「疲惫（无法再抽牌）」双向互斥
        if (entry.Id == "SCRAWL" && player.Creature.HasPower<NoDrawPower>())
        {
            return false;
        }
        if (entry.Id == "FATIGUE" && _scrawlTriggeredThisTurn)
        {
            return false;
        }

        return true;
    }

    public static SurgeEntry RollRandomEntry(Player player)
    {
        return RollFromTable(SurgeTable, player, filterBySurgeRules: true);
    }

    public static SurgeEntry RollRandomCalamityEntry(Player player)
    {
        return RollFromTable(CalamityTable, player, filterBySurgeRules: false);
    }

    private static SurgeEntry RollFromTable(IReadOnlyList<SurgeEntry> table, Player player, bool filterBySurgeRules)
    {
        var totalWeight = 0f;
        foreach (var entry in table)
        {
            if (entry.Weight > 0f && (!filterBySurgeRules || CanRollEntry(entry, player)))
            {
                totalWeight += entry.Weight;
            }
        }

        if (totalWeight <= 0f)
        {
            return table[player.RunState.Rng.CombatCardGeneration.NextInt(table.Count)];
        }

        var roll = player.RunState.Rng.CombatCardGeneration.NextFloat(totalWeight);
        var acc = 0f;
        foreach (var entry in table)
        {
            if (entry.Weight <= 0f || (filterBySurgeRules && !CanRollEntry(entry, player))) continue;
            acc += entry.Weight;
            if (roll < acc) return entry;
        }

        return table[^1];
    }

    private sealed record PendingSurge(
        Player Player,
        int BonusRerolls,
        AbstractModel? Source,
        bool ForceCalamity = false);

    private static readonly Queue<PendingSurge> _pendingSurges = new();
    private static int _activeCardSeriesDepth;
    private static bool _isFlushing;

    /// <summary>
    /// 本回合已触发狂野魔法浪涌的次数（供「法术轰击」等卡牌判断）。
    /// </summary>
    public static int SurgesTriggeredThisTurn { get; private set; }

    /// <summary>
    /// 回合开始时重置本回合狂野触发计数，并自愈清理可能残留的异常卡死状态。
    /// </summary>
    public static void ResetTurnState()
    {
        SurgesTriggeredThisTurn = 0;
        _scrawlTriggeredThisTurn = false;
        _activeCardSeriesDepth = 0;
        _isFlushing = false;
    }

    internal static void RecoverFromFaultedCardPlay()
    {
        _activeCardSeriesDepth = 0;
    }

    /// <summary>
    /// 战斗结束或重置时清理延迟浪涌队列与出牌深度。
    /// </summary>
    public static void ResetCombatState()
    {
        _pendingSurges.Clear();
        _activeCardSeriesDepth = 0;
        _isFlushing = false;
        SurgesTriggeredThisTurn = 0;
        _scrawlTriggeredThisTurn = false;
        CombatTemporaryRelics.CleanupSyncFallback();
    }

    internal static void EnterCardSeries()
    {
        _activeCardSeriesDepth++;
    }

    internal static void ExitCardSeries()
    {
        _activeCardSeriesDepth = Math.Max(0, _activeCardSeriesDepth - 1);
    }

    /// <summary>
    /// 「狂野 X」词条统一入口：将 X 次狂野魔法浪涌加入待结算队列，
    /// 等待当前卡牌及其全部重放完全结算完毕后再依次弹窗结算。
    /// </summary>
    public static void QueueWild(
        Player player,
        int count = 1,
        int bonusRerolls = 0,
        AbstractModel? source = null)
    {
        if (count <= 0) return;

        for (var i = 0; i < count; i++)
        {
            _pendingSurges.Enqueue(new PendingSurge(player, bonusRerolls, source, ForceCalamity: false));
        }
    }

    /// <summary>
    /// 「灾难 X」词条统一入口：将 X 次灾难表效果加入待结算队列（必定从灾难表抽取，不受是否激活「奇迹于你」限制），
    /// 等待当前卡牌及其全部重放完全结算完毕后再依次弹窗结算。
    /// </summary>
    public static void QueueCalamity(
        Player player,
        int count = 1,
        int bonusRerolls = 0,
        AbstractModel? source = null)
    {
        if (count <= 0) return;

        for (var i = 0; i < count; i++)
        {
            _pendingSurges.Enqueue(new PendingSurge(player, bonusRerolls, source, ForceCalamity: true));
        }
    }

    /// <summary>
    /// 非卡牌来源触发浪涌时调用：若当前正处于出牌系列中则排队等待，否则立即结算。
    /// </summary>
    public static async Task TriggerOrQueueAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        int bonusRerolls = 0,
        AbstractModel? source = null)
    {
        QueueWild(player, 1, bonusRerolls, source);
        await FlushPendingIfReadyAsync(choiceContext);
    }

    private static bool IsCombatActiveForSurge(Player player, ICombatState? combatState)
    {
        return combatState != null
            && CombatManager.Instance.IsInProgress
            && !CombatManager.Instance.IsOverOrEnding
            && !CombatManager.Instance.IsEnding
            && !player.Creature.IsDead
            && combatState.HittableEnemies.Count > 0;
    }

    /// <summary>
    /// 若所有正在进行的卡牌（含重放）均已结算完毕，则依次弹出并结算队列中的所有狂野魔法浪涌。
    /// </summary>
    public static async Task FlushPendingIfReadyAsync(PlayerChoiceContext choiceContext)
    {
        if (_activeCardSeriesDepth > 0 || _isFlushing || _pendingSurges.Count == 0)
        {
            return;
        }

        _isFlushing = true;
        try
        {
            while (_pendingSurges.Count > 0)
            {
                var next = _pendingSurges.Dequeue();
                var combatState = next.Player.Creature.CombatState;
                if (!IsCombatActiveForSurge(next.Player, combatState))
                {
                    _pendingSurges.Clear();
                    break;
                }

                var hasWonder = next.Player.Creature.Powers.OfType<WonderOfUPower>().Any();
                var remainingWild = 0;
                var remainingCalamity = 0;
                foreach (var pending in _pendingSurges)
                {
                    if (pending.ForceCalamity || hasWonder)
                    {
                        remainingCalamity++;
                    }
                    else
                    {
                        remainingWild++;
                    }
                }

                await TriggerWithRerollAsync(
                    choiceContext,
                    next.Player,
                    next.BonusRerolls,
                    next.Source,
                    remainingInQueue: _pendingSurges.Count,
                    forceCalamity: next.ForceCalamity,
                    remainingWild: remainingWild,
                    remainingCalamity: remainingCalamity);
            }
        }
        finally
        {
            _isFlushing = false;
        }
    }

    public static Task<SurgeEntry?> TriggerAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        AbstractModel? source = null)
    {
        return TriggerWithRerollAsync(choiceContext, player, 0, source);
    }

    public static async Task<SurgeEntry?> TriggerWithRerollAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        int rerolls,
        AbstractModel? source = null,
        int remainingInQueue = 0,
        bool forceCalamity = false,
        int remainingWild = 0,
        int remainingCalamity = 0)
    {
        var combatState = player.Creature.CombatState;
        if (!IsCombatActiveForSurge(player, combatState)) return null;

        var wonderPower = player.Creature.Powers.OfType<WonderOfUPower>().FirstOrDefault();
        var isCalamity = forceCalamity || wonderPower != null;
        var triggeredByWonder = !forceCalamity && wonderPower != null;
        var activeTable = isCalamity ? CalamityTable : SurgeTable;
        if (activeTable.Count == 0) return null;

        var luckBonus = player.Creature.Powers.OfType<LuckPower>().FirstOrDefault()?.Amount ?? 0;
        var totalRerolls = Math.Max(0, rerolls) + Math.Max(0, luckBonus);

        var currentEntry = isCalamity ? RollRandomCalamityEntry(player) : RollRandomEntry(player);
        currentEntry = await ShowSurgePopupAsync(
            player,
            currentEntry,
            totalRerolls,
            source,
            remainingInQueue,
            isCalamity,
            triggeredByWonder,
            remainingWild,
            remainingCalamity);

        // 等待弹窗期间若战斗已经结束或进入结束流程，立刻终止不再执行浪涌效果
        if (!IsCombatActiveForSurge(player, combatState)) return null;

        var safeContext = choiceContext is ThrowingPlayerChoiceContext
            ? new BlockingPlayerChoiceContext()
            : choiceContext;

        var modeTag = isCalamity ? "Calamity" : "WildMagicSurge";
        MainFile.Logger.Info($"[{modeTag}] Finalized [{currentEntry.Id}] ({currentEntry.NameZhs})");
        SurgesTriggeredThisTurn++;

        if (triggeredByWonder)
        {
            wonderPower?.TriggerFlash();
        }

        await currentEntry.Execute(safeContext, combatState!, player, source);

        // 混乱之潮：结算完狂野魔法浪涌后再抽牌
        var bloodline = player.Creature.Powers.OfType<ChaosBloodlinePower>().FirstOrDefault();
        if (bloodline != null
            && bloodline.Amount > 0
            && IsCombatActiveForSurge(player, combatState))
        {
            bloodline.TriggerFlash();
            await CardPileCmd.Draw(safeContext, bloodline.Amount, player);
        }

        // 术法爆裂：每次触发狂野时从弃牌堆返回手牌
        if (IsCombatActiveForSurge(player, combatState))
        {
            var discardBursts = player.PlayerCombatState?.DiscardPile.Cards
                .OfType<Cards.SorcerousBurst>()
                .ToList();
            if (discardBursts != null)
            {
                foreach (var burst in discardBursts)
                {
                    if (!IsCombatActiveForSurge(player, combatState)) break;
                    await CardPileCmd.Add(burst, PileType.Hand);
                }
            }
        }

        return currentEntry;
    }

    private static string? GetSourceDisplayName(AbstractModel? source)
    {
        return source switch
        {
            CardModel card => card.Title,
            RelicModel relic => relic.Title.GetFormattedText(),
            PowerModel power => power.Title.GetFormattedText(),
            _ => null
        };
    }

    private static async Task<SurgeEntry> ShowSurgePopupAsync(
        Player player,
        SurgeEntry initialEntry,
        int initialRerolls,
        AbstractModel? source = null,
        int remainingInQueue = 0,
        bool isCalamity = false,
        bool triggeredByWonder = false,
        int remainingWild = 0,
        int remainingCalamity = 0)
    {
        var root = (Engine.GetMainLoop() as SceneTree)?.Root;
        if (root == null) return initialEntry;

        var isZhs = LocManager.Instance.Language is "zhs" or "zht";
        var canReroll = initialRerolls > 0;
        var currentEntry = initialEntry;
        var remainingRerolls = initialRerolls;
        var tcs = new TaskCompletionSource<SurgeEntry>();

        var layer = new CanvasLayer { Layer = 100 };

        var backdrop = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.62f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(backdrop);

        var center = new CenterContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(center);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(600f, 260f)
        };
        var panelStyle = new StyleBoxFlat
        {
            BgColor = isCalamity ? new Color("2a1018") : new Color("1b122b"),
            BorderColor = isCalamity ? new Color("ff5c77") : new Color("b84dff"),
            BorderWidthTop = 3,
            BorderWidthBottom = 3,
            BorderWidthLeft = 3,
            BorderWidthRight = 3,
            CornerRadiusTopLeft = 14,
            CornerRadiusTopRight = 14,
            CornerRadiusBottomLeft = 14,
            CornerRadiusBottomRight = 14,
            ContentMarginLeft = 28,
            ContentMarginRight = 28,
            ContentMarginTop = 24,
            ContentMarginBottom = 24
        };
        panel.AddThemeStyleboxOverride("panel", panelStyle);
        center.AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 18);
        panel.AddChild(vbox);

        var baseHeader = isCalamity
            ? (triggeredByWonder
                ? (isZhs ? "奇迹于你 · 灾难降临" : "Wonder of U · Calamity")
                : (isZhs ? "灾难降临" : "Calamity"))
            : (isZhs ? "狂野魔法浪涌" : "Wild Magic Surge");
        var titleLabel = new Label
        {
            Text = baseHeader,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        titleLabel.AddThemeFontSizeOverride("font_size", 28);
        titleLabel.AddThemeColorOverride("font_color", isCalamity ? new Color("ffb3c1") : new Color("e7b8ff"));
        vbox.AddChild(titleLabel);

        var sourceName = GetSourceDisplayName(source);
        var tableBadge = isCalamity
            ? (isZhs ? "灾难 · 仅对敌方生效" : "Calamity · Enemies Only")
            : (isZhs ? "狂野魔法浪涌" : "Wild Magic Surge");
        var sourcePart = string.IsNullOrWhiteSpace(sourceName)
            ? tableBadge
            : (isZhs ? $"来源：{sourceName}（{tableBadge}）" : $"Source: {sourceName} ({tableBadge})");

        var pendingParts = new List<string>();
        if (remainingWild > 0)
        {
            pendingParts.Add(isZhs ? $"狂野 ×{remainingWild}" : $"Wild ×{remainingWild}");
        }
        if (remainingCalamity > 0)
        {
            pendingParts.Add(isZhs ? $"灾难 ×{remainingCalamity}" : $"Calamity ×{remainingCalamity}");
        }
        if (pendingParts.Count == 0 && remainingInQueue > 0)
        {
            pendingParts.Add(isZhs ? $"剩余 {remainingInQueue} 次" : $"{remainingInQueue} more");
        }

        var sourceText = pendingParts.Count > 0
            ? (isZhs
                ? $"{sourcePart}  |  后续待结算：{string.Join("、", pendingParts)}"
                : $"{sourcePart}  |  Pending: {string.Join(", ", pendingParts)}")
            : sourcePart;

        var sourceLabel = new Label
        {
            Text = sourceText,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        sourceLabel.AddThemeFontSizeOverride("font_size", 17);
        sourceLabel.AddThemeColorOverride("font_color", isCalamity ? new Color("ffd1da") : new Color("d6b8ff"));
        vbox.AddChild(sourceLabel);

        var effectBox = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0f, 108f)
        };
        effectBox.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = isCalamity ? new Color("3b1622") : new Color("281b3f"),
            BorderColor = isCalamity ? new Color("a83c54") : new Color("6f3ca8"),
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            ContentMarginLeft = 18,
            ContentMarginRight = 18,
            ContentMarginTop = 14,
            ContentMarginBottom = 14
        });
        vbox.AddChild(effectBox);

        var effectLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        effectLabel.AddThemeFontSizeOverride("font_size", 22);
        effectLabel.AddThemeColorOverride("font_color", new Color("fff7e6"));
        effectBox.AddChild(effectLabel);

        var hintLabel = new Label
        {
            Text = canReroll
                ? (isZhs ? "选择直接触发当前效果，或消耗重掷次数重新抽取。" : "Confirm this effect or spend a reroll to roll again.")
                : (isCalamity
                    ? (isZhs ? "灾难已锁定敌方！点击确认降下灾厄。" : "Calamity locked onto enemies! Click Confirm to unleash.")
                    : (isZhs ? "狂野魔法浪涌已触发！点击确认使效果生效。" : "Wild Magic Surge triggered! Click Confirm to apply the effect.")),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        hintLabel.AddThemeFontSizeOverride("font_size", 16);
        hintLabel.AddThemeColorOverride("font_color", isCalamity ? new Color("e0b5bf") : new Color("c2b5d6"));
        vbox.AddChild(hintLabel);

        var btnRow = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center
        };
        btnRow.AddThemeConstantOverride("separation", 24);
        vbox.AddChild(btnRow);

        Button? rerollBtn = null;
        if (canReroll)
        {
            rerollBtn = new Button
            {
                CustomMinimumSize = new Vector2(200f, 48f)
            };
            rerollBtn.AddThemeFontSizeOverride("font_size", 20);
            btnRow.AddChild(rerollBtn);
        }

        var confirmBtn = new Button
        {
            Text = isZhs ? "确认生效" : "Confirm",
            CustomMinimumSize = new Vector2(180f, 48f)
        };
        confirmBtn.AddThemeFontSizeOverride("font_size", 20);
        btnRow.AddChild(confirmBtn);

        void RefreshUi()
        {
            effectLabel.Text = (isZhs ? currentEntry.NameZhs : currentEntry.NameEng).Trim();

            if (rerollBtn != null)
            {
                rerollBtn.Text = isZhs
                    ? $"重掷 (剩余 {remainingRerolls} 次)"
                    : $"Reroll ({remainingRerolls} left)";
                rerollBtn.Disabled = remainingRerolls <= 0;
            }
        }

        if (rerollBtn != null)
        {
            rerollBtn.Pressed += () =>
            {
                if (remainingRerolls <= 0) return;

                remainingRerolls--;
                currentEntry = isCalamity ? RollRandomCalamityEntry(player) : RollRandomEntry(player);
                RefreshUi();
            };
        }

        confirmBtn.Pressed += () =>
        {
            tcs.TrySetResult(currentEntry);
        };

        RefreshUi();
        root.AddChild(layer);

        try
        {
            return await tcs.Task;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(layer))
            {
                layer.QueueFree();
            }
        }
    }
}

/// <summary>
/// 战斗开始与结束时均清理狂野浪涌静态队列与出牌深度（兼容 QuickSL / 读档重进战斗）。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeCombatStart))]
internal static class WildMagicSurgeBeforeCombatStartPatch
{
    [HarmonyPrefix]
    private static void OnBeforeCombatStart()
    {
        WildMagicSurge.ResetCombatState();
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCombatEnd))]
internal static class WildMagicSurgeAfterCombatEndPatch
{
    [HarmonyPostfix]
    private static void OnAfterCombatEnd()
    {
        WildMagicSurge.ResetCombatState();
    }
}

/// <summary>
/// 玩家回合开始时重置本回合狂野魔法触发计数。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeSideTurnStart))]
internal static class WildMagicSurgeBeforeTurnStartPatch
{
    [HarmonyPrefix]
    private static void OnBeforeSideTurnStart(CombatSide side)
    {
        if (side == CombatSide.Player)
        {
            WildMagicSurge.ResetTurnState();
        }
    }
}

/// <summary>
/// 兜底守护：若卡牌结算过程中因任何异常中断而未走到 Hook.AfterCardPlayed，立即归零出牌深度并冲刷队列，防止后续狂野永久卡死。
/// </summary>
[HarmonyPatch(typeof(CardModel), "OnPlayWrapper")]
internal static class WildMagicSurgeOnPlayWrapperSafetyPatch
{
    [HarmonyPostfix]
    private static void GuardOnPlayWrapper(PlayerChoiceContext choiceContext, ref Task __result)
    {
        __result = ObservePlayWrapperAsync(__result, choiceContext);
    }

    private static async Task ObservePlayWrapperAsync(Task originalTask, PlayerChoiceContext choiceContext)
    {
        try
        {
            await originalTask;
        }
        catch
        {
            WildMagicSurge.RecoverFromFaultedCardPlay();
            await WildMagicSurge.FlushPendingIfReadyAsync(choiceContext);
            throw;
        }
    }
}

/// <summary>
/// 追踪完整出牌系列（包含所有重放与嵌套 AutoPlay）：
/// 确保任何由卡牌或命运之骰入队的狂野魔法浪涌，都在整张卡牌（含全部重放）彻底结算完毕后再依次弹窗结算。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeCardPlayed))]
internal static class WildMagicSurgeBeforeCardPlayPatch
{
    [HarmonyPrefix]
    private static void OnBeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.IsFirstInSeries)
        {
            WildMagicSurge.EnterCardSeries();
        }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardPlayed))]
internal static class WildMagicSurgeAfterCardPlayPatch
{
    [HarmonyPostfix]
    private static void OnAfterCardPlayed(
        PlayerChoiceContext choiceContext,
        CardPlay cardPlay,
        ref Task __result)
    {
        if (!cardPlay.IsLastInSeries) return;

        __result = AwaitAndFlushAsync(__result, choiceContext);
    }

    private static async Task AwaitAndFlushAsync(Task originalTask, PlayerChoiceContext choiceContext)
    {
        try
        {
            await originalTask;
        }
        finally
        {
            WildMagicSurge.ExitCardSeries();
        }

        await WildMagicSurge.FlushPendingIfReadyAsync(choiceContext);
    }
}
