using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 迷踪步（罕见技能）：1费。
/// 抽 3(4) 张牌；如果抽到的牌里有状态牌或诅咒牌，则将那些牌和这张牌消耗。
/// </summary>
public sealed class MistyStep() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Uncommon,
    target: TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(3)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var drawCount = DynamicVars.Cards.IntValue;
        var drawnBadCards = new List<CardModel>();

        for (var i = 0; i < drawCount; i++)
        {
            var drawn = await CardPileCmd.Draw(choiceContext, Owner);
            if (drawn == null) break;

            if (drawn.Type is CardType.Status or CardType.Curse)
            {
                drawnBadCards.Add(drawn);
            }
        }

        if (drawnBadCards.Count > 0)
        {
            foreach (var badCard in drawnBadCards)
            {
                if (badCard.Pile != null && badCard.Pile.Type != PileType.Exhaust)
                {
                    await CardCmd.Exhaust(choiceContext, badCard);
                }
            }

            if (Pile?.Type != PileType.Exhaust)
            {
                await CardCmd.Exhaust(choiceContext, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1m);
    }
}
