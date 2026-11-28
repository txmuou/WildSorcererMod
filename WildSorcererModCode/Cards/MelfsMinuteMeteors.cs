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

        var amountSpent = CustomResources<SpellSlotResource>.AmountSpent(cardPlay);
        var capturedX = SpellSlotCost?.CapturedXValue ?? -1;
        var x = amountSpent > 0
            ? amountSpent
            : (SpellSlotCost is { CostsX: true, CapturedXValue: > 0 } ? SpellSlotCost.CapturedXValue : 0);

        if (x <= 0)
        {
            MainFile.Logger.Info(
                $"[MelfsMinuteMeteors] Skipped attack: amountSpent={amountSpent}, capturedX={capturedX}, x={x}");
            return;
        }

        var hits = x <= 4 ? x : 4 + (x - 4) * 2;
        var targetHpBefore = cardPlay.Target.CurrentHp;
        var targetBlockBefore = cardPlay.Target.Block;
        var slotsRemaining = CustomResources<SpellSlotResource>.TryGet(Owner.PlayerCombatState, out var s) ? s.Amount : -1;

        var attack = await CommonActions.CardAttack(this, cardPlay, hitCount: hits, vfx: "vfx/vfx_attack_slash")
            .Execute(choiceContext);

        MainFile.Logger.Info(
            $"[MelfsMinuteMeteors] amountSpent={amountSpent}, capturedX={capturedX}, x={x}, hits={hits}, slotsAfter={slotsRemaining}, target={cardPlay.Target.Name}, hp={targetHpBefore}->{cardPlay.Target.CurrentHp}, block={targetBlockBefore}->{cardPlay.Target.Block}, alive={cardPlay.Target.IsAlive}, resultRounds={attack.Results.Count()}");
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
