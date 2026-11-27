using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Mechanics;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 法术轰击（罕见攻击）：1费。
/// 造成 9(11) 点伤害。如果本回合触发过狂野，则攻击 2 次。
/// </summary>
public sealed class SpellBombardment() : WildSorcererCard(
    cost: 1,
    type: CardType.Attack,
    rarity: CardRarity.Uncommon,
    target: TargetType.AnyEnemy)
{
    protected override bool ShouldGlowGoldInternal =>
        WildMagicSurge.SurgesTriggeredThisTurn > 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("static_hover_tips", "WILDSORCERERMOD-WILD.title"),
            new LocString("static_hover_tips", "WILDSORCERERMOD-WILD.description"))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var hits = WildMagicSurge.SurgesTriggeredThisTurn > 0 ? 2 : 1;
        await CommonActions.CardAttack(this, cardPlay, hitCount: hits, vfx: "vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
