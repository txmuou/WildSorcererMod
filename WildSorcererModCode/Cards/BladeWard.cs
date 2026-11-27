using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using WildSorcererMod.WildSorcererModCode.Keywords;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 剑刃防护（罕见能力 / 专注）：1费 + 1环位，持续 3 回合：在你的回合结束时获得 6 点格挡（升级 8 点）。
/// </summary>
public sealed class BladeWard() : WildSorcererCard(
    cost: 1,
    type: CardType.Power,
    rarity: CardRarity.Uncommon,
    target: TargetType.Self,
    spellSlotCost: 1)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        WildSorcererKeywords.Concentration
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Block", 6m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BladeWardPower>(),
        HoverTipFactory.FromPower<ConcentrationShieldPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var power = await ActivateConcentrationAsync<BladeWardPower>(choiceContext, cardPlay);
        power?.Configure(DynamicVars["Block"].BaseValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Block"].UpgradeValueBy(2m);
    }
}
