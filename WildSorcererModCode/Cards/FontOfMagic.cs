using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 魔力泉涌（罕见技能）：0费 + 3(2)环位，回复 2 点能量。
/// </summary>
public sealed class FontOfMagic() : WildSorcererCard(
    cost: 0,
    type: CardType.Skill,
    rarity: CardRarity.Uncommon,
    target: TargetType.Self,
    spellSlotCost: 3)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Energy", 2m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PlayerCmd.GainEnergy(DynamicVars["Energy"].BaseValue, Owner);
    }

    protected override void OnUpgrade()
    {
        SpellSlotCost?.UpgradeCostBy(-1);
    }
}
