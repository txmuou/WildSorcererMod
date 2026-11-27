using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 秘法献祭（罕见技能）：1(0)费。
/// 消耗 1 张手牌，获得与其耗能相等的环位。
/// </summary>
public sealed class ArcaneSacrifice() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Uncommon,
    target: TargetType.Self)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        new HoverTip(
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.title"),
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.description"))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var pcs = Owner.PlayerCombatState;
        if (pcs == null || !pcs.Hand.Cards.Any(c => c != this)) return;

        var prefs = new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, 1);
        var selected = await CardSelectCmd.FromHand(choiceContext, Owner, prefs, c => c != this, this);

        foreach (var card in selected)
        {
            var slotGain = 0;
            if (!card.Keywords.Contains(CardKeyword.Unplayable))
            {
                if (card.EnergyCost.CostsX)
                {
                    slotGain = Math.Max(0, pcs.Energy);
                }
                else if (card.EnergyCost.Canonical >= 0)
                {
                    slotGain = Math.Max(0, card.EnergyCost.GetResolved());
                }
            }

            await CardCmd.Exhaust(choiceContext, card);

            if (slotGain > 0 && CustomResources<SpellSlotResource>.TryGet(pcs, out var slots))
            {
                slots.ModifyAmount(slotGain);
            }
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
