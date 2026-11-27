using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 复原术（稀有技能）：1费 + 1环位，虚无（升级去除虚无）。
/// 消耗你所有的状态牌和诅咒牌，每有 1 张被消耗的牌，就回复 1 环位。
/// </summary>
public sealed class Renew() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Rare,
    target: TargetType.Self,
    spellSlotCost: 1)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Ethereal
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.title"),
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.description"))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var pcs = Owner.PlayerCombatState;
        if (pcs == null) return;

        var toExhaust = new List<CardModel>();
        toExhaust.AddRange(pcs.Hand.Cards.Where(c => c != this && c.Type is CardType.Status or CardType.Curse));
        toExhaust.AddRange(pcs.DrawPile.Cards.Where(c => c != this && c.Type is CardType.Status or CardType.Curse));
        toExhaust.AddRange(pcs.DiscardPile.Cards.Where(c => c != this && c.Type is CardType.Status or CardType.Curse));

        var exhaustedCount = 0;
        foreach (var card in toExhaust)
        {
            if (card.Pile == null || card.Pile.Type == PileType.Exhaust) continue;
            await CardCmd.Exhaust(choiceContext, card);
            exhaustedCount++;
        }

        if (exhaustedCount > 0 && CustomResources<SpellSlotResource>.TryGet(pcs, out var slots))
        {
            slots.ModifyAmount(exhaustedCount);
        }
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Ethereal);
    }
}
