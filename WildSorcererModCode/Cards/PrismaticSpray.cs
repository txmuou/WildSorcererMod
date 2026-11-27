using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 虹光喷射（稀有攻击）：X费。
/// 造成 9(12) 点伤害 X 次，每次伤害附带随机效果：
/// 1. 额外造成 6 点伤害（权重 1）；
/// 2. 给予 1 层易伤（权重 1）；
/// 3. 给予 1 层虚弱（权重 1）；
/// 4. 获得 4 点格挡（权重 1）；
/// 5. 返还 1 点能量（权重 0.5，为其他效果的一半）；
/// 6. 给予 3 层中毒（权重 1）；
/// 7. 抽 1 张牌（权重 1）。
/// </summary>
public sealed class PrismaticSpray() : WildSorcererCard(
    cost: 0,
    type: CardType.Attack,
    rarity: CardRarity.Rare,
    target: TargetType.AnyEnemy)
{
    private enum RayEffect
    {
        ExtraDamage,
        Vulnerable,
        Weak,
        Block,
        RefundEnergy,
        Poison,
        DrawCard
    }

    // 整数权重表（总权重 13）：返还能量占 1 份，其余 6 项各占 2 份（精确满足权重为其他效果的一半）
    private static readonly RayEffect[] WeightedPool =
    [
        RayEffect.ExtraDamage, RayEffect.ExtraDamage,
        RayEffect.Vulnerable, RayEffect.Vulnerable,
        RayEffect.Weak, RayEffect.Weak,
        RayEffect.Block, RayEffect.Block,
        RayEffect.RefundEnergy,
        RayEffect.Poison, RayEffect.Poison,
        RayEffect.DrawCard, RayEffect.DrawCard
    ];

    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move),
        new DynamicVar("ExtraDamage", 6m),
        new BlockVar(4m, ValueProp.Move),
        new DynamicVar("Debuff", 1m),
        new DynamicVar("EnergyRefund", 1m),
        new DynamicVar("Poison", 3m),
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("static_hover_tips", "WILDSORCERERMOD-PRISMATIC_SPRAY_TIP.title"),
            new LocString("static_hover_tips", "WILDSORCERERMOD-PRISMATIC_SPRAY_TIP.description")),
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<PoisonPower>(),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target == null || !target.IsAlive) return;

        var hits = ResolveEnergyXValue();
        if (hits <= 0) return;

        var rng = Owner.RunState.Rng.CombatCardGeneration;
        var baseDamage = DynamicVars.Damage.BaseValue;
        var extraDamage = DynamicVars["ExtraDamage"].BaseValue;
        var debuffAmount = DynamicVars["Debuff"].BaseValue;
        var energyRefund = DynamicVars["EnergyRefund"].BaseValue;
        var poisonAmount = DynamicVars["Poison"].BaseValue;
        var drawCount = DynamicVars.Cards.BaseValue;

        for (var i = 0; i < hits; i++)
        {
            if (!target.IsAlive || Owner.Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
            {
                break;
            }

            var picked = WeightedPool[rng.NextInt(WeightedPool.Length)];

            var hitDamage = picked == RayEffect.ExtraDamage
                ? baseDamage + extraDamage
                : baseDamage;

            await DamageCmd.Attack(hitDamage)
                .FromCard(this, cardPlay)
                .Targeting(target)
                .WithHitFx("vfx/vfx_attack_slash")
                .Execute(choiceContext);

            if (Owner.Creature.IsDead || CombatManager.Instance.IsOverOrEnding)
            {
                break;
            }

            switch (picked)
            {
                case RayEffect.ExtraDamage:
                    break;

                case RayEffect.Vulnerable:
                    if (target.IsAlive)
                    {
                        await PowerCmd.Apply<VulnerablePower>(
                            choiceContext,
                            target,
                            debuffAmount,
                            Owner.Creature,
                            this);
                    }
                    break;

                case RayEffect.Weak:
                    if (target.IsAlive)
                    {
                        await PowerCmd.Apply<WeakPower>(
                            choiceContext,
                            target,
                            debuffAmount,
                            Owner.Creature,
                            this);
                    }
                    break;

                case RayEffect.Block:
                    await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
                    break;

                case RayEffect.RefundEnergy:
                    await PlayerCmd.GainEnergy(energyRefund, Owner);
                    break;

                case RayEffect.Poison:
                    if (target.IsAlive)
                    {
                        await PowerCmd.Apply<PoisonPower>(
                            choiceContext,
                            target,
                            poisonAmount,
                            Owner.Creature,
                            this);
                    }
                    break;

                case RayEffect.DrawCard:
                    await CardPileCmd.Draw(choiceContext, drawCount, Owner);
                    break;
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
