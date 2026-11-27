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
/// 魔网化身（稀有能力）：2(1)费。
/// 在你的回合开始时，获得 2 点环位。
/// </summary>
public sealed class WeaveIncarnate() : WildSorcererCard(
    cost: 2,
    type: CardType.Power,
    rarity: CardRarity.Rare,
    target: TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Slots", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeaveIncarnatePower>(),
        new HoverTip(
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.title"),
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.description"))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<WeaveIncarnatePower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["Slots"].BaseValue,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
