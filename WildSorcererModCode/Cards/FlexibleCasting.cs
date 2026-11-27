using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 灵活施法（普通技能）：1费，回复 3(5) 点环位。
/// </summary>
public sealed class FlexibleCasting() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Common,
    target: TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Slots", 3m)
    ];

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CustomResources<SpellSlotResource>.TryGet(Owner.PlayerCombatState, out var slots))
        {
            slots.ModifyAmount(DynamicVars["Slots"].IntValue);
        }

        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Slots"].UpgradeValueBy(2m);
    }
}
