using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 超魔法·孪生：本回合你打出的下 Amount 张消耗环位的法术卡会额外释放 1 次，回合结束时移除。
/// </summary>
public sealed class TwinnedMetamagicPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (Amount > 0
            && card.Owner == Owner.Player
            && CharismaPower.IsSpellSlotCard(card))
        {
            return playCount + 1;
        }

        return playCount;
    }

    public override async Task AfterModifyingCardPlayCount(CardModel card)
    {
        if (Amount > 0
            && card.Owner == Owner.Player
            && CharismaPower.IsSpellSlotCard(card))
        {
            Flash();
            await PowerCmd.Decrement(this);
        }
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
