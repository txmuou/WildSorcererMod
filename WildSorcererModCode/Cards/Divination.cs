using BaseLib.Utils;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Mechanics;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 卜筮术（普通技能）：1费 + 1环位。
/// 获得 5(8) 点格挡，预见 3，然后将弃牌堆的 1 张牌放到抽牌堆顶部。
/// </summary>
public sealed class Divination() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Common,
    target: TargetType.Self,
    spellSlotCost: 1)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new DynamicVar("Scry", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("static_hover_tips", "WILDSORCERERMOD-SCRY.title"),
            new LocString("static_hover_tips", "WILDSORCERERMOD-SCRY.description"))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CommonActions.CardBlock(this, cardPlay);

        // 1. 先处理预见 3
        await ScryHelper.ScryAsync(choiceContext, Owner, DynamicVars["Scry"].IntValue);

        // 2. 再处理将弃牌堆的 1 张牌放到抽牌堆顶部
        var discardPile = Owner.PlayerCombatState?.DiscardPile;
        if (discardPile != null && !discardPile.IsEmpty)
        {
            var pickPrompt = new LocString("static_hover_tips", "WILDSORCERERMOD-PICK_DISCARD_TO_TOP_PROMPT");
            var pickPrefs = new CardSelectorPrefs(pickPrompt, 1);
            var selected = await CardSelectCmd.FromCombatPile(choiceContext, discardPile, Owner, pickPrefs);
            foreach (var card in selected)
            {
                await CardPileCmd.Add(card, PileType.Draw, CardPilePosition.Top);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}
