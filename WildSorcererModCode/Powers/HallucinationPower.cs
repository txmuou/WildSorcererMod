using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 幻觉（狂野魔法浪涌）：本回合你打出的下一张牌耗能增加等同于层数的数值，打出后或本回合结束时移除。
/// </summary>
public sealed class HallucinationPower : WildSorcererPower
{
    private CardPlay? _consumedPlay;

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        if (Amount > 0
            && _consumedPlay == null
            && card.Owner == Owner.Player
            && !card.EnergyCost.CostsX)
        {
            modifiedCost = originalCost + Amount;
            return true;
        }

        modifiedCost = originalCost;
        return false;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (Amount > 0 && _consumedPlay == null && cardPlay.Card.Owner == Owner.Player)
        {
            _consumedPlay = cardPlay;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!ReferenceEquals(cardPlay, _consumedPlay)) return;

        Flash();
        _consumedPlay = null;
        await PowerCmd.Remove(this);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player) return;

        _consumedPlay = null;
        if (Owner.IsAlive)
        {
            await PowerCmd.Remove(this);
        }
    }
}
