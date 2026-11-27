using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using WildSorcererMod.WildSorcererModCode.Mechanics;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 狂野魔法（基础技能）：0费，狂野 1（升级后可重掷 1 次），回复 1 点环位。
/// </summary>
public sealed class WildMagic() : WildSorcererCard(
    cost: 0,
    type: CardType.Skill,
    rarity: CardRarity.Basic,
    target: TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Surges", 1m),
        new DynamicVar("Rerolls", 0m),
        new DynamicVar("Slots", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("static_hover_tips", "WILDSORCERERMOD-WILD.title"),
            new LocString("static_hover_tips", "WILDSORCERERMOD-WILD.description"))
    ];

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CustomResources<SpellSlotResource>.TryGet(Owner.PlayerCombatState, out var slots))
        {
            slots.ModifyAmount(DynamicVars["Slots"].IntValue);
        }

        var surges = DynamicVars["Surges"].IntValue;
        var rerolls = DynamicVars["Rerolls"].IntValue;
        WildMagicSurge.QueueWild(Owner, surges, rerolls, this);
        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Rerolls"].UpgradeValueBy(1m);
    }
}
