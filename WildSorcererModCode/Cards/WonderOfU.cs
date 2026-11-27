using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 奇迹于你（先古能力 / 达弗的尘封魔典专属）：3(2)费。
/// 把你的「狂野」改为「灾难」（从灾难表中抽取，效果仅对敌方生效）。
/// </summary>
public sealed class WonderOfU() : WildSorcererCard(
    cost: 3,
    type: CardType.Power,
    rarity: CardRarity.Ancient,
    target: TargetType.Self), ITomeCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WonderOfUPower>(),
        new HoverTip(
            new LocString("static_hover_tips", "WILDSORCERERMOD-CALAMITY.title"),
            new LocString("static_hover_tips", "WILDSORCERERMOD-CALAMITY.description"))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<WonderOfUPower>(
            choiceContext,
            Owner.Creature,
            1m,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
