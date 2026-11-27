using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using WildSorcererMod.WildSorcererModCode.Mechanics;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 元素灾祸（罕见技能）：1费。
/// 使目标本回合中从法术中额外受到 50%(75%) 伤害，狂野 1。
/// </summary>
public sealed class ElementalBane() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Uncommon,
    target: TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Percent", 50m),
        new DynamicVar("Surges", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ElementalBanePower>(),
        new HoverTip(
            new LocString("static_hover_tips", "WILDSORCERERMOD-SPELL.title"),
            new LocString("static_hover_tips", "WILDSORCERERMOD-SPELL.description")),
        new HoverTip(
            new LocString("static_hover_tips", "WILDSORCERERMOD-WILD.title"),
            new LocString("static_hover_tips", "WILDSORCERERMOD-WILD.description"))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target == null || target.IsDead) return;

        await PowerCmd.Apply<ElementalBanePower>(
            choiceContext,
            target,
            DynamicVars["Percent"].BaseValue,
            Owner.Creature,
            this);

        WildMagicSurge.QueueWild(Owner, DynamicVars["Surges"].IntValue, 0, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Percent"].UpgradeValueBy(25m);
    }
}
