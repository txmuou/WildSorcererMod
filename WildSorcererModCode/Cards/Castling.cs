using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 王车易位（普通技能）：0费。
/// 丢弃 1 张手牌，将弃牌堆的 1 张牌放入手牌（先丢弃，再从弃牌堆取回）。
/// 升级后获得「保留」。
/// </summary>
public sealed class Castling() : WildSorcererCard(
    cost: 0,
    type: CardType.Skill,
    rarity: CardRarity.Common,
    target: TargetType.Self)
{
    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combatState = Owner.PlayerCombatState;
        if (combatState == null) return;

        // 1. 先处理丢弃 1 张手牌
        if (!combatState.Hand.IsEmpty)
        {
            var discardPrefs = new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt, 1);
            var toDiscard = await CardSelectCmd.FromHandForDiscard(choiceContext, Owner, discardPrefs, null, this);
            foreach (var card in toDiscard)
            {
                await CardCmd.Discard(choiceContext, card);
            }
        }

        // 2. 再处理从弃牌堆选 1 张牌放入手牌
        if (!combatState.DiscardPile.IsEmpty)
        {
            var pickPrompt = new LocString("static_hover_tips", "WILDSORCERERMOD-PICK_DISCARD_TO_HAND_PROMPT");
            var pickPrefs = new CardSelectorPrefs(pickPrompt, 1);
            var selected = await CardSelectCmd.FromCombatPile(choiceContext, combatState.DiscardPile, Owner, pickPrefs);
            foreach (var card in selected)
            {
                await CardPileCmd.Add(card, PileType.Hand);
            }
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
