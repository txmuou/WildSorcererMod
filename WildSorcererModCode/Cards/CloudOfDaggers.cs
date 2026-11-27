using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using WildSorcererMod.WildSorcererModCode.Keywords;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 匕首云（罕见能力 / 专注）：1费 + 2环位，持续 3 回合：在你的回合结束时对所有敌人造成 10 点伤害（升级 13 点）。
/// </summary>
public sealed class CloudOfDaggers() : WildSorcererCard(
    cost: 1,
    type: CardType.Power,
    rarity: CardRarity.Uncommon,
    target: TargetType.Self,
    spellSlotCost: 2)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        WildSorcererKeywords.Concentration
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Damage", 10m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CloudOfDaggersPower>(),
        HoverTipFactory.FromPower<ConcentrationShieldPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var power = await ActivateConcentrationAsync<CloudOfDaggersPower>(choiceContext, cardPlay);
        power?.Configure(DynamicVars["Damage"].BaseValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Damage"].UpgradeValueBy(3m);
    }
}
