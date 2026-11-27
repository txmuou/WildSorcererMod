using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;

namespace WildSorcererMod.WildSorcererModCode.Mechanics;

/// <summary>
/// 预见（Scry）通用执行器：查看抽牌堆顶部的 N 张牌，选择任意张丢弃到弃牌堆，其余留在抽牌堆顶部。
/// </summary>
public static class ScryHelper
{
    public static async Task ScryAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        int count)
    {
        if (count <= 0) return;

        var drawPile = player.PlayerCombatState?.DrawPile;
        if (drawPile == null || drawPile.IsEmpty) return;

        var topCards = drawPile.Cards.Take(count).ToList();
        if (topCards.Count == 0) return;

        var prompt = new LocString("static_hover_tips", "WILDSORCERERMOD-SCRY_PROMPT");
        var prefs = new CardSelectorPrefs(prompt, 0, topCards.Count)
        {
            Cancelable = false
        };

        var toDiscard = await CardSelectCmd.FromSimpleGrid(choiceContext, topCards, player, prefs);
        foreach (var card in toDiscard)
        {
            await CardCmd.Discard(choiceContext, card);
        }
    }
}
