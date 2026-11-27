using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using WildSorcererMod.WildSorcererModCode.Powers;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 术法复苏（稀有能力）：2(1)费。
/// 你在回合结束时减少 2 点环位。在每个回合开始时获得 1 点能量。
/// </summary>
public sealed class ArcaneRecovery() : WildSorcererCard(
    cost: 2,
    type: CardType.Power,
    rarity: CardRarity.Rare,
    target: TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("SlotLoss", ArcaneRecoveryPower.SlotLossPerStack),
        new DynamicVar("Energy", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ArcaneRecoveryPower>(),
        new HoverTip(
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.title"),
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.description"))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ArcaneRecoveryPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["Energy"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
