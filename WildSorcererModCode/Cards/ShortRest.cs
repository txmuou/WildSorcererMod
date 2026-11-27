using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 短休（罕见技能）：1费。
/// 将弃牌堆的 1(2) 张牌加入手牌并保留，在下回合获得 2 能量，结束你的回合。
/// </summary>
public sealed class ShortRest() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Uncommon,
    target: TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("PickCount", 1m),
        new DynamicVar("Energy", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Retain),
        HoverTipFactory.FromPower<EnergyNextTurnPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var discardPile = Owner.PlayerCombatState?.DiscardPile;
        if (discardPile != null && !discardPile.IsEmpty)
        {
            var pickCount = Math.Min(DynamicVars["PickCount"].IntValue, discardPile.Cards.Count);
            if (pickCount > 0)
            {
                var prompt = new LocString("static_hover_tips", "WILDSORCERERMOD-PICK_DISCARD_TO_HAND_PROMPT");
                var prefs = new CardSelectorPrefs(prompt, pickCount);
                var selected = await CardSelectCmd.FromCombatPile(choiceContext, discardPile, Owner, prefs);
                foreach (var card in selected)
                {
                    await CardPileCmd.Add(card, PileType.Hand);
                    CardCmd.ApplySingleTurnRetain(card);
                }
            }
        }

        await PowerCmd.Apply<EnergyNextTurnPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["Energy"].BaseValue,
            Owner.Creature,
            this);

        PlayerCmd.EndTurn(Owner, canBackOut: false);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["PickCount"].UpgradeValueBy(1m);
    }
}
