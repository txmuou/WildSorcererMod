using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 臭云术（专注，持续 3 回合）：
/// 在你的回合结束时，给予所有敌人指定层数的中毒和 1 层虚弱，随后剩余回合数减 1。
/// （因敌方回合开始时结算中毒，施放当回合结束挂毒后敌方回合即刻扣血。）
/// </summary>
public sealed class StinkingCloudPower : ConcentrationPower
{
    public const string PoisonVarName = "Poison";
    public const string WeakVarName = "Weak";

    public decimal PoisonAmount { get; private set; } = 3m;
    public decimal WeakAmount { get; private set; } = 1m;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ..base.CanonicalVars,
        new DynamicVar(PoisonVarName, 3m),
        new DynamicVar(WeakVarName, 1m)
    ];

    internal void Configure(decimal poisonAmount, decimal weakAmount)
    {
        PoisonAmount = poisonAmount;
        WeakAmount = weakAmount;
        DynamicVars[PoisonVarName].BaseValue = poisonAmount;
        DynamicVars[WeakVarName].BaseValue = weakAmount;
    }

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || CombatState == null || Amount <= 0) return;

        Flash();
        var enemies = CombatState.HittableEnemies.ToList();
        foreach (var enemy in enemies)
        {
            if (enemy.IsDead) continue;
            await PowerCmd.Apply<PoisonPower>(choiceContext, enemy, PoisonAmount, Owner, null);
            await PowerCmd.Apply<WeakPower>(choiceContext, enemy, WeakAmount, Owner, null);
        }

        await PowerCmd.Decrement(this);
    }
}
