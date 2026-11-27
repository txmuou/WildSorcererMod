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
/// 法术虹吸（罕见攻击）：1费。
/// 造成 10(12) 点伤害，这张牌在本场战斗中的伤害增加 4(8)。
/// 如果这张牌造成至少 14 点伤害，则获得 2 环位。
/// </summary>
public sealed class SpellSiphon() : WildSorcererCard(
    cost: 1,
    type: CardType.Attack,
    rarity: CardRarity.Uncommon,
    target: TargetType.AnyEnemy)
{
    protected override bool ShouldGlowGoldInternal =>
        DynamicVars.Damage.BaseValue >= DynamicVars["Threshold"].BaseValue;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move),
        new DynamicVar("Bonus", 4m),
        new DynamicVar("Threshold", 14m),
        new DynamicVar("Slots", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.title"),
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.description"))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var attackResult = await CommonActions.CardAttack(this, cardPlay, vfx: "vfx/vfx_attack_slash")
            .Execute(choiceContext);

        var totalDealt = attackResult.Results
            .SelectMany(list => list)
            .Sum(r => r.TotalDamage);
        var threshold = DynamicVars["Threshold"].BaseValue;

        // 本场战斗中伤害永久增加
        DynamicVars.Damage.BaseValue += DynamicVars["Bonus"].BaseValue;

        if (totalDealt >= threshold
            && CustomResources<SpellSlotResource>.TryGet(Owner.PlayerCombatState, out var slots))
        {
            slots.ModifyAmount(DynamicVars["Slots"].IntValue);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars["Bonus"].UpgradeValueBy(4m);
    }
}
