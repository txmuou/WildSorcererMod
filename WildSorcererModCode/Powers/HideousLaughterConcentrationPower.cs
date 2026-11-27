using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 塔莎狂笑术（玩家端专注，持续 3 回合）：
/// 与目标敌人身上的「狂笑」双向绑定——任一方移除（或目标死亡/感化离场）时同步结束另一方。
/// </summary>
public sealed class HideousLaughterConcentrationPower : ConcentrationPower
{
    private Creature? _boundTarget;
    private HideousLaughterPower? _boundLaughPower;

    internal bool IsCleaningUp { get; private set; }

    internal void BindTarget(Creature target, HideousLaughterPower laughPower)
    {
        _boundTarget = target;
        _boundLaughPower = laughPower;
    }

    public override async Task AfterSideTurnStart(
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        await base.AfterSideTurnStart(side, participants, combatState);
        if (IsCleaningUp || side != Owner.Side || Amount <= 0) return;

        if (Amount > 1)
        {
            await PowerCmd.Decrement(this);
            if (_boundLaughPower != null && !_boundLaughPower.IsCleaningUp && _boundLaughPower.Amount > 1)
            {
                await PowerCmd.Decrement(_boundLaughPower);
            }
        }
        else
        {
            Flash();
            await PowerCmd.Remove(this);
        }
    }

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature target,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        await base.AfterDeath(choiceContext, target, source, wasRemovalPrevented, deathAnimLength);
        if (!IsCleaningUp && _boundTarget != null && target == _boundTarget && !wasRemovalPrevented)
        {
            await PowerCmd.Remove(this);
        }
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        IsCleaningUp = true;
        await base.AfterRemoved(oldOwner);

        if (_boundLaughPower != null
            && !_boundLaughPower.IsCleaningUp
            && _boundLaughPower.Owner is { IsAlive: true } enemyOwner
            && enemyOwner.Powers.Contains(_boundLaughPower))
        {
            await PowerCmd.Remove(_boundLaughPower);
        }
    }
}
