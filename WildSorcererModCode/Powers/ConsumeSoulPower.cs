using BaseLib.Abstracts;
using BaseLib.Hooks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 吞噬灵魂（Consume Soul）：
/// 你的下 Amount 张法术环位消耗变为 0（不含 X 环位法术）。
/// </summary>
public sealed class ConsumeSoulPower : WildSorcererPower, IModifyResourceCostInCombat<SpellSlotResource>
{
    private readonly HashSet<CardPlay> _trackedPlays = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    private bool AppliesTo(CardModel? card)
    {
        if (Amount <= 0 || card == null || card.Owner != Owner.Player) return false;

        var slotCost = CustomResources<SpellSlotResource>.Cost(card);
        return slotCost != null && !slotCost.CostsX && (slotCost.Canonical > 0 || slotCost.Base > 0);
    }

    public decimal ModifyResourceCostInCombat(CardModel card, SpellSlotResource resource, decimal cost)
    {
        return AppliesTo(card) ? 0m : cost;
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (AppliesTo(cardPlay.Card))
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
}
