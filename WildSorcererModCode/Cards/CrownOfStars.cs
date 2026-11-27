using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 众星冠冕（罕见攻击）：1费。
/// 本场战斗中每消耗过 1 次环位，此牌就造成 4(5) 点伤害一次。
/// </summary>
public sealed class CrownOfStars() : WildSorcererCard(
    cost: 1,
    type: CardType.Attack,
    rarity: CardRarity.Uncommon,
    target: TargetType.AnyEnemy)
{
    private static decimal GetSpendCount(Player? player)
    {
        if (player?.PlayerCombatState == null) return 0m;
        return CustomResources<SpellSlotResource>.TryGet(player.PlayerCombatState, out var slots)
            ? slots.SpendCountThisCombat
            : 0m;
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move),
        new CalculationBaseVar(0m),
        new CalculationExtraVar(1m),
        new CalculatedVar("Hits").WithMultiplier((card, _) => GetSpendCount(card.Owner))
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

        var hits = CustomResources<SpellSlotResource>.TryGet(Owner.PlayerCombatState, out var slots)
            ? slots.SpendCountThisCombat
            : 0;
        if (hits <= 0) return;

        await CommonActions.CardAttack(this, cardPlay, hitCount: hits, vfx: "vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}
