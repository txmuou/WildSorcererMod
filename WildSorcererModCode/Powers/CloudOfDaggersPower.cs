using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 匕首云（专注，持续 3 回合）：在你的回合结束时，对所有敌人造成指定伤害，随后剩余回合数减 1。
/// </summary>
public sealed class CloudOfDaggersPower : ConcentrationPower
{
    public const string DamageVarName = "Damage";

    public decimal DamageAmount { get; private set; } = 12m;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ..base.CanonicalVars,
        new DynamicVar(DamageVarName, 12m)
    ];

    internal void Configure(decimal damageAmount)
    {
        DamageAmount = damageAmount;
        DynamicVars[DamageVarName].BaseValue = damageAmount;
    }

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || CombatState == null || Amount <= 0) return;

        Flash();
        await CreatureCmd.Damage(
            choiceContext,
            CombatState.HittableEnemies,
            DamageAmount,
            ValueProp.Unpowered,
            Owner);
        await PowerCmd.Decrement(this);
    }
}
