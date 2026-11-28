using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Runs;
using WildSorcererMod.WildSorcererModCode.Cards;
using WildSorcererMod.WildSorcererModCode.Character;
using WildSorcererMod.WildSorcererModCode.Extensions;

namespace WildSorcererMod.WildSorcererModCode.Events;

/// <summary>
/// 第3幕（荣光之巅）米源专属事件：渗血的巨石。
/// </summary>
public sealed class BleedingStone : CustomEventModel
{
    public override ActModel[] Acts => [ModelDb.Act<Glory>()];
    public override string CustomInitialPortraitPath => "events/bleeding_stone.png".ImagePath();

    public override bool IsAllowed(IRunState runState) =>
        runState.Players.Any(p => p.Character is WildSorcerer);

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        return
        [
            Option(
                EternalForbidden,
                "INITIAL",
                HoverTipFactory.FromCard<WeaveRift>(),
                HoverTipFactory.FromCard<ForbiddenReagents>()),
            Option(CollectFragments, "INITIAL"),
            Option(UpholdBan, "INITIAL")
        ];
    }

    private async Task EternalForbidden()
    {
        if (Owner?.RunState is RunState runState)
        {
            var curse = runState.CreateCard<WeaveRift>(Owner);
            var reagents = runState.CreateCard<ForbiddenReagents>(Owner);
            var results = await CardPileCmd.Add([curse, reagents], PileType.Deck);
            CardCmd.PreviewCardPileAdd(results);
        }

        SetEventFinished(PageDescription("ETERNAL_FORBIDDEN"));
    }

    private async Task CollectFragments()
    {
        if (Owner?.RunState is RunState runState)
        {
            var rarePool = Owner.Character.CardPool
                .GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint)
                .Where(c => c.Rarity == CardRarity.Rare
                    && c.Type is not (CardType.Status or CardType.Curse or CardType.Quest))
                .ToList();

            if (rarePool.Count > 0)
            {
                var chosen = rarePool[Rng.NextInt(rarePool.Count)];
                var card = runState.CreateCard(chosen, Owner);
                var result = await CardPileCmd.Add(card, PileType.Deck);
                CardCmd.PreviewCardPileAdd(result);
            }
        }

        SetEventFinished(PageDescription("COLLECT_FRAGMENTS"));
    }

    private async Task UpholdBan()
    {
        if (Owner != null)
        {
            var prefs = new CardSelectorPrefs(CardSelectorPrefs.RemoveSelectionPrompt, 1);
            var selected = (await CardSelectCmd.FromDeckForRemoval(Owner, prefs)).FirstOrDefault();
            if (selected != null)
            {
                await CardPileCmd.RemoveFromDeck(selected);
            }
        }

        SetEventFinished(PageDescription("UPHOLD_BAN"));
    }
}
