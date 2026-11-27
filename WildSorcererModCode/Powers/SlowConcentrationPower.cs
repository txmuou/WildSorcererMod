using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 缓慢术（专注，持续 3 回合）：
/// 维持期间使受影响敌人处于缓慢并降低力量；
/// 经历 3 个敌方回合后（第 4 个玩家回合开始时）或提前失去专注时，移除由本专注施加的缓慢并返还力量。
/// </summary>
public sealed class SlowConcentrationPower : ConcentrationPower
{
    public const string StrLossVarName = "StrLoss";

    private readonly List<(Creature Enemy, bool AppliedSlow, int StrLoss)> _affectedEnemies = [];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ..base.CanonicalVars,
        new DynamicVar(StrLossVarName, 6m)
    ];

    internal void Configure(int strLoss)
    {
        DynamicVars[StrLossVarName].BaseValue = strLoss;
    }

    internal void RegisterAffectedEnemy(Creature enemy, bool appliedSlow, int strLoss)
    {
        _affectedEnemies.Add((enemy, appliedSlow, strLoss));
    }

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        await base.AfterSideTurnStart(side, participants, combatState);
        if (side != Owner.Side || Amount <= 0) return;

        if (Amount > 1)
        {
            await PowerCmd.Decrement(this);
        }
        else
        {
            Flash();
            await PowerCmd.Remove(this);
        }
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        await base.AfterRemoved(oldOwner);

        if (_affectedEnemies.Count == 0 || oldOwner.CombatState == null || !CombatManager.Instance.IsInProgress)
        {
            _affectedEnemies.Clear();
            return;
        }

        var snapshot = _affectedEnemies.ToList();
        _affectedEnemies.Clear();

        var ctx = new ThrowingPlayerChoiceContext();
        foreach (var (enemy, appliedSlow, strLoss) in snapshot)
        {
            if (!enemy.IsAlive) continue;

            if (appliedSlow)
            {
                var slowPower = enemy.Powers.OfType<SlowPower>().FirstOrDefault();
                if (slowPower != null)
                {
                    await PowerCmd.Remove(slowPower);
                }
            }

            if (strLoss > 0 && enemy.IsAlive)
            {
                await PowerCmd.Apply<StrengthPower>(ctx, enemy, strLoss, oldOwner, null);
            }
        }
    }
}
