using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 超魔法·瞬发：本回合你打出的下 Amount 张消耗环位的法术卡能量消耗变为 0（环位消耗不变），回合结束时移除。
/// </summary>
public sealed class QuickenedMetamagicPower : WildSorcererPower
{
    private readonly HashSet<CardPlay> _trackedPlays = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        if (Amount > 0
            && card.Owner == Owner.Player
            && !card.EnergyCost.CostsX
            && CharismaPower.IsSpellSlotCard(card))
        {
            modifiedCost = 0m;
            return true;
        }

        modifiedCost = originalCost;
        return false;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (Amount > 0
            && cardPlay.Card.Owner == Owner.Player
            && CharismaPower.IsSpellSlotCard(cardPlay.Card))
        {
            _trackedPlays.Add(cardPlay);
        }

        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_trackedPlays.Remove(cardPlay) && Amount > 0)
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

        _trackedPlays.Clear();
        await PowerCmd.Remove(this);
    }
}
