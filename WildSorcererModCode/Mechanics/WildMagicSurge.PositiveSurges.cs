using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Powers;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Mechanics;

public static partial class WildMagicSurge
{
    /// <summary>
    /// 正面狂野魔法浪涌加权随机表（共 53 项）。
    /// </summary>
    private static IReadOnlyList<SurgeEntry> PositiveSurges { get; } =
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
            "EXTRA_TURN",
            "时间静止：获得额外一回合",
            "Time Stop: Take an extra turn",
            0.1f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<WildSorcererMod.WildSorcererModCode.Powers.ExtraTurnPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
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
            0.3f,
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
            "SLOW",
            "缓慢：使 1 个随机敌人获得缓慢",
            "Slow: Apply Slow to a random enemy",
            0.2f,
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
            }),
        new(
            "GREATER_ARCANE_SURGE",
            "奥术洪流：获得 2 点能量",
            "Greater Arcane Surge: Gain 2 Energy",
            0.5f,
            async (_, _, player, _) =>
            {
                await PlayerCmd.GainEnergy(2m, player);
            }),
        new(
            "WEAVE_SPRING",
            "魔网甘泉：回复 2 点环位",
            "Weave Spring: Recover 2 Spell Slots",
            0.6f,
            (_, _, player, _) =>
            {
                if (CustomResources<SpellSlotResource>.TryGet(player.PlayerCombatState, out var slots)
                    && slots.Amount < slots.EffectiveMaxSlots)
                {
                    var gain = Math.Min(2, slots.EffectiveMaxSlots - slots.Amount);
                    if (gain > 0)
                    {
                        slots.ModifyAmount(gain);
                    }
                }
                return Task.CompletedTask;
            }),
        new(
            "WEAVE_EXPANSION",
            "魔网扩容：本场战斗环位上限 +1，并回复 1 点环位",
            "Weave Expansion: Gain +1 Max Spell Slot this combat and recover 1 Spell Slot",
            0.4f,
            (_, _, player, _) =>
            {
                if (CustomResources<SpellSlotResource>.TryGet(player.PlayerCombatState, out var slots))
                {
                    slots.AddBonusMaxSlots(1);
                    if (slots.Amount < slots.EffectiveMaxSlots)
                    {
                        slots.ModifyAmount(1);
                    }
                }
                return Task.CompletedTask;
            }),
        new(
            "FUTURE_ENERGY",
            "蓄能潮汐：下回合开始时获得 2 点能量",
            "Stored Tide: Gain 2 Energy next turn",
            0.9f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<EnergyNextTurnPower>(ctx, player.Creature, 2m, player.Creature, source as CardModel);
            }),
        new(
            "FUTURE_SLOTS",
            "延迟涌泉：下回合开始时回复 2 点环位",
            "Delayed Wellspring: Recover 2 Spell Slots next turn",
            0.8f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<SpellSlotsNextTurnPower>(ctx, player.Creature, 2m, player.Creature, source as CardModel);
            }),
        new(
            "ARCANE_INSIGHT",
            "奥术洞察：抽 2 张牌",
            "Arcane Insight: Draw 2 cards",
            0.8f,
            async (ctx, _, player, _) =>
            {
                await CardPileCmd.Draw(ctx, 2m, player);
            }),
        new(
            "FORESIGHT_DRAW",
            "预知未来：下回合额外抽 2 张牌",
            "Foresight: Draw 2 additional cards next turn",
            0.9f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<DrawCardsNextTurnPower>(ctx, player.Creature, 2m, player.Creature, source as CardModel);
            }),
        new(
            "STARGAZING",
            "观星占卜：预见 4 并抽 1 张牌",
            "Stargazing: Scry 4 and draw 1 card",
            1.0f,
            async (ctx, combat, player, _) =>
            {
                if (!IsCombatActiveForSurge(player, combat)) return;

                await ScryHelper.ScryAsync(ctx, player, 4);
                if (IsCombatActiveForSurge(player, combat))
                {
                    await CardPileCmd.Draw(ctx, 1m, player);
                }
            }),
        new(
            "FREE_SPELL_SLOT",
            "零环共鸣：你的下一张法术环位消耗变为 0",
            "Zero-Slot Resonance: Your next Spell costs 0 Spell Slots",
            0.8f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<ConsumeSoulPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "COST_SHAVE",
            "魔力减负：使手牌中随机 2 张牌本回合耗能减少 1",
            "Mana Relief: Reduce the cost of 2 random cards in your hand by 1 this turn",
            0.9f,
            (_, _, player, _) =>
            {
                var hand = player.PlayerCombatState?.Hand.Cards;
                if (hand == null || hand.Count == 0) return Task.CompletedTask;

                var candidates = hand.Where(c => !c.EnergyCost.CostsX && c.EnergyCost.GetResolved() > 0).ToList();
                var count = Math.Min(2, candidates.Count);
                for (var i = 0; i < count; i++)
                {
                    var idx = player.RunState.Rng.CombatCardGeneration.NextInt(candidates.Count);
                    var chosen = candidates[idx];
                    candidates.RemoveAt(idx);
                    chosen.EnergyCost.SetThisTurn(chosen.EnergyCost.GetResolved() - 1, true);
                }
                return Task.CompletedTask;
            }),
        new(
            "SUMMON_UNDEAD",
            "召唤亡灵：召唤6",
            "Summon Undead: Summon 6",
            0.6f,
            async (ctx, _, player, source) =>
            {
                await OstyCmd.Summon(ctx, player, 6m, source ?? player.Character);
            }),
        new(
            "NEXT_TURN_WARD",
            "延迟护盾：下回合开始时获得 10 点格挡",
            "Delayed Ward: Gain 10 Block next turn",
            0.9f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<BlockNextTurnPower>(ctx, player.Creature, 10m, player.Creature, source as CardModel);
            }),
        new(
            "BLUR_CLOAK",
            "虚影披风：获得 6 点格挡与 1 层残影",
            "Blur Cloak: Gain 6 Block and 1 Blur",
            0.7f,
            async (ctx, _, player, source) =>
            {
                await CreatureCmd.GainBlock(player.Creature, 6m, ValueProp.Unpowered, null);
                if (player.Creature.IsAlive)
                {
                    await PowerCmd.Apply<BlurPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
                }
            }),
        new(
            "MIRROR_BUFFER",
            "镜像缓冲：获得 1 层缓冲",
            "Mirror Buffer: Gain 1 Buffer",
            0.4f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<BufferPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "ETHEREAL_PHASE",
            "灵界虚化：获得 1 层无实体",
            "Ethereal Phase: Gain 1 Intangible",
            0.15f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<IntangiblePower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "BRAMBLE_ARMOR",
            "荆棘法袍：获得 3 层荆棘",
            "Bramble Robe: Gain 3 Thorns",
            0.8f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<ThornsPower>(ctx, player.Creature, 3m, player.Creature, source as CardModel);
            }),
        new(
            "PLATINUM_SKIN",
            "秘银护皮：获得 3 层覆甲",
            "Mithril Plating: Gain 3 Plating",
            0.7f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<PlatingPower>(ctx, player.Creature, 3m, player.Creature, source as CardModel);
            }),
        new(
            "RADIANT_CHARISMA",
            "璀璨魅力：获得 5 点魅力",
            "Radiant Charisma: Gain 5 Charisma",
            1.0f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<CharismaPower>(ctx, player.Creature, 5m, player.Creature, source as CardModel);
            }),
        new(
            "SWEET_WHISPER",
            "惑心低语：给予随机敌人 10 点魅惑",
            "Sweet Whisper: Apply 10 Charm to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await CharmPower.ApplyCharmAsync(ctx, target, 10, player.Creature, source as CardModel);
                }
            }),
        new(
            "MASS_ALLURE",
            "魅影扩散：给予所有敌人 6 点魅惑",
            "Mass Allure: Apply 6 Charm to ALL enemies",
            0.8f,
            async (ctx, combat, player, source) =>
            {
                foreach (var enemy in combat.HittableEnemies.ToList())
                {
                    if (enemy.IsAlive)
                    {
                        await CharmPower.ApplyCharmAsync(ctx, enemy, 6, player.Creature, source as CardModel);
                    }
                }
            }),
        new(
            "TWIN_SPARK",
            "孪生火花：获得 1 层超魔法：孪生",
            "Twin Spark: Gain 1 Metamagic: Twinned",
            0.6f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<TwinnedMetamagicPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "QUICKEN_SPARK",
            "瞬发火花：获得 1 层超魔法：瞬发",
            "Quicken Spark: Gain 1 Metamagic: Quickened",
            0.7f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<QuickenedMetamagicPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "DISTANT_SPARK",
            "远程火花：获得 1 层超魔法：远程",
            "Distant Spark: Gain 1 Metamagic: Distant",
            0.8f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<DistantMetamagicPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "FORTUNE_BLESSING",
            "幸运眷顾：获得 1 层幸运",
            "Fortune's Blessing: Gain 1 Luck",
            0.6f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<LuckPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "ENTROPIC_GIFT",
            "熵变馈赠：将 1 张随机拼接的「熵变牌」加入手牌",
            "Entropic Gift: Add a random stitched Entropy card to your hand",
            0.7f,
            async (_, combat, player, _) =>
            {
                if (combat is CombatState cs)
                {
                    var c = cs.CreateCard<Cards.EntropicStitch>(player);
                    c.RollRadicalBuild(player);
                    await CardPileCmd.AddGeneratedCardToCombat(c, PileType.Hand, player);
                }
            }),
        new(
            "ARCANE_BANE_CURSE",
            "元素裂痕：本回合所有敌人从法术中受到的伤害提高 50%",
            "Elemental Rift: ALL enemies take 50% more damage from Spells this turn",
            0.4f,
            async (ctx, combat, player, source) =>
            {
                foreach (var enemy in combat.HittableEnemies.ToList())
                {
                    if (enemy.IsAlive)
                    {
                        await PowerCmd.Apply<ElementalBanePower>(ctx, enemy, 50m, player.Creature, source as CardModel);
                    }
                }
            }),
        new(
            "MAGIC_VOLLEY",
            "飞弹齐射：对随机敌人造成 4 点伤害 3 次",
            "Missile Volley: Deal 4 damage to a random enemy 3 times",
            0.9f,
            async (ctx, combat, player, _) =>
            {
                for (var i = 0; i < 3; i++)
                {
                    if (!IsCombatActiveForSurge(player, combat)) break;

                    var target = PickRandomEnemy(combat, player);
                    if (target == null || !target.IsAlive) break;

                    await CreatureCmd.Damage(ctx, target, 4m, ValueProp.Unpowered, player.Creature);
                }
            }),
        new(
            "ARCANE_NOVA",
            "奥术新星：对所有敌人造成 8 点伤害",
            "Arcane Nova: Deal 8 damage to ALL enemies",
            0.9f,
            async (ctx, combat, player, _) =>
            {
                await CreatureCmd.Damage(ctx, combat.HittableEnemies, 8m, ValueProp.Unpowered, player.Creature);
            }),
        new(
            "VENOM_CLOUD",
            "毒雾弥漫：给予所有敌人 4 层中毒",
            "Venom Cloud: Apply 4 Poison to ALL enemies",
            0.8f,
            async (ctx, combat, player, source) =>
            {
                foreach (var enemy in combat.HittableEnemies.ToList())
                {
                    if (enemy.IsAlive)
                    {
                        await PowerCmd.Apply<PoisonPower>(ctx, enemy, 4m, player.Creature, source as CardModel);
                    }
                }
            }),
        new(
            "DOOM_OMEN",
            "末日预兆：给予随机敌人 12 层灾厄",
            "Doom Omen: Apply 12 Doom to a random enemy",
            0.7f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<DoomPower>(ctx, target, 12m, player.Creature, source as CardModel);
                }
            }),
        new(
            "WEAKEN_ALL",
            "群体衰弱：给予所有敌人 1 层虚弱与 1 层易伤",
            "Mass Debilitate: Apply 1 Weak and 1 Vulnerable to ALL enemies",
            0.7f,
            async (ctx, combat, player, source) =>
            {
                foreach (var enemy in combat.HittableEnemies.ToList())
                {
                    if (!enemy.IsAlive) continue;

                    await PowerCmd.Apply<WeakPower>(ctx, enemy, 1m, player.Creature, source as CardModel);
                    if (enemy.IsAlive)
                    {
                        await PowerCmd.Apply<VulnerablePower>(ctx, enemy, 1m, player.Creature, source as CardModel);
                    }
                }
            }),
        new(
            "VIGOR_SURGE",
            "活力迸发：获得 8 层活力",
            "Vigor Surge: Gain 8 Vigor",
            0.5f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<VigorPower>(ctx, player.Creature, 8m, player.Creature, source as CardModel);
            }),
        new(
            "ECHO_CAST",
            "魔力重影：下张牌额外打出 1 次",
            "Echo Cast: Your next card is played an extra time",
            0.4f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<DuplicationPower>(ctx, player.Creature, 1m, player.Creature, source as CardModel);
            }),
        new(
            "POTION_BREW",
            "炼金奇迹：随机获得 1 瓶战斗药水",
            "Alchemy Miracle: Obtain a random combat potion",
            0.4f,
            async (_, _, player, _) =>
            {
                var potion = PotionFactory.CreateRandomPotionInCombat(player, player.RunState.Rng.CombatPotionGeneration);
                if (potion != null)
                {
                    var mutablePotion = potion.IsMutable ? potion : potion.ToMutable();
                    await RewardsCmd.OfferCustom(player, [new PotionReward(mutablePotion, player)]);
                }
            })
    ];
}
