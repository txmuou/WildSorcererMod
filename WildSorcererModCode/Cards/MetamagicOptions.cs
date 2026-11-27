using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using WildSorcererMod.WildSorcererModCode.Character;
using WildSorcererMod.WildSorcererModCode.Extensions;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 「超魔法」三选一界面展示用的衍生选项卡牌基类（仅用于选牌界面展示，不进入牌池或战斗随机池）。
/// </summary>
[Pool(typeof(TokenCardPool))]
public abstract class MetamagicOptionCard : CustomCardModel
{
    protected MetamagicOptionCard()
        : base(baseCost: -1, type: CardType.Skill, rarity: CardRarity.Token, target: TargetType.Self, showInCardLibrary: false)
    {
    }

    public override CardPoolModel VisualCardPool => ModelDb.CardPool<WildSorcererCardPool>();
    public override bool CanBeGeneratedInCombat => false;

    protected abstract string PortraitFileName { get; }

    public override string CustomPortraitPath => PortraitFileName.BigCardImagePath();
    public override string PortraitPath => PortraitFileName.CardImagePath();
    public override string BetaPortraitPath => $"beta/{PortraitFileName}".CardImagePath();

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Charges", 1m)
    ];

    protected static IHoverTip SpellHoverTip =>
        new HoverTip(
            new LocString("static_hover_tips", "WILDSORCERERMOD-SPELL.title"),
            new LocString("static_hover_tips", "WILDSORCERERMOD-SPELL.description"));

    protected override void OnUpgrade()
    {
        DynamicVars["Charges"].UpgradeValueBy(1m);
    }
}

public sealed class MetamagicTwinnedOption : MetamagicOptionCard
{
    protected override string PortraitFileName => "metamagic_twinned.png";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SpellHoverTip,
        HoverTipFactory.FromPower<TwinnedMetamagicPower>()
    ];
}

public sealed class MetamagicQuickenedOption : MetamagicOptionCard
{
    protected override string PortraitFileName => "metamagic_quickened.png";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SpellHoverTip,
        HoverTipFactory.FromPower<QuickenedMetamagicPower>()
    ];
}

public sealed class MetamagicDistantOption : MetamagicOptionCard
{
    protected override string PortraitFileName => "metamagic_distant.png";

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SpellHoverTip,
        HoverTipFactory.FromPower<DistantMetamagicPower>()
    ];
}
