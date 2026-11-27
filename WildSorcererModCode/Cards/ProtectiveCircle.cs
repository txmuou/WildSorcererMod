using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 防护法阵（罕见技能）：1费 + 1环位。
/// 获得 7(9) 点格挡；如果你正在专注，则再获得 7(9) 点格挡。
/// 两段格挡均享受敏捷与魅力加成；专注期间手牌发黄光。
/// </summary>
public sealed class ProtectiveCircle() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Uncommon,
    target: TargetType.Self,
    spellSlotCost: 1)
{
    private bool IsConcentrating =>
        Owner?.Creature?.Powers.OfType<ConcentrationPower>().Any() == true;

    protected override bool ShouldGlowGoldInternal => IsConcentrating;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(7m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("card_keywords", "WILDSORCERERMOD-CONCENTRATION.title"),
            new LocString("card_keywords", "WILDSORCERERMOD-CONCENTRATION.description"))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var concentrating = IsConcentrating;

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (concentrating)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}
