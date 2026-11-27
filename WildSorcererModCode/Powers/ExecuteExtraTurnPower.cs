using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using ModExtraTurnPower = WildSorcererMod.WildSorcererModCode.Powers.ExtraTurnPower;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 处决时隙监听状态：若本回合内有任意敌人死亡，则在回合结束后额外获得对应数量的回合。
/// 玩家回合结束时移除。
/// </summary>
public sealed class ExecuteExtraTurnPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature target,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (wasRemovalPrevented || target.Side != CombatSide.Enemy || Amount <= 0) return;

        Flash();
        await PowerCmd.Apply<ModExtraTurnPower>(choiceContext, Owner, Amount, Owner, null);
        await PowerCmd.Remove(this);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side) return;

        await PowerCmd.Remove(this);
    }
}
