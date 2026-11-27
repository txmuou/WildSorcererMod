using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using WildSorcererMod.WildSorcererModCode.Mechanics;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 混沌漩涡（罕见技能）：1费。
/// 狂野 4(5)，由该牌触发的每一次狂野都可以重掷 1 次。
/// </summary>
public sealed class ChaosVortex() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Uncommon,
    target: TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Surges", 4m),
        new DynamicVar("Rerolls", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("static_hover_tips", "WILDSORCERERMOD-WILD.title"),
            new LocString("static_hover_tips", "WILDSORCERERMOD-WILD.description"))
    ];

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        WildMagicSurge.QueueWild(
            Owner,
            DynamicVars["Surges"].IntValue,
            DynamicVars["Rerolls"].IntValue,
            this);
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Surges"].UpgradeValueBy(1m);
    }
}
