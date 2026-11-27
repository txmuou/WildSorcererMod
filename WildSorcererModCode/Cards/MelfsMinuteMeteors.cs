using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 马友夫微流星（罕见攻击）：0费 + X环位。
/// 造成 5(7) 点伤害 X 次，X 大于 4 的部分造成 2 次伤害（即 X≤4 为 X 次，X>4 为 4 + (X-4)*2 次）。
/// </summary>
public sealed class MelfsMinuteMeteors() : WildSorcererCard(
    cost: 0,
    type: CardType.Attack,
    rarity: CardRarity.Uncommon,
    target: TargetType.AnyEnemy,
    spellSlotCostsX: true)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.title"),
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.description"))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target == null) return;

        var x = CustomResources<SpellSlotResource>.AmountSpent(cardPlay);
        if (x <= 0 && SpellSlotCost is { CostsX: true, CapturedXValue: > 0 })
        {
            x = SpellSlotCost.CapturedXValue;
        }

        if (x <= 0) return;

        var hits = x <= 4 ? x : 4 + (x - 4) * 2;
        await CommonActions.CardAttack(this, cardPlay, hitCount: hits, vfx: "vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
