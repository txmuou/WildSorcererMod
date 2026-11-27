using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 催眠图纹（罕见技能）：2费 + 2环位。
/// 给予所有敌人 11(14) 点魅惑和 1(2) 层虚弱。
/// </summary>
public sealed class HypnoticPattern() : WildSorcererCard(
    cost: 2,
    type: CardType.Skill,
    rarity: CardRarity.Uncommon,
    target: TargetType.AllEnemies,
    spellSlotCost: 2)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Charm", 11m),
        new DynamicVar("Weak", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CharmPower>(),
        HoverTipFactory.FromPower<WeakPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = CombatState;
        if (combat == null) return;

        var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
        foreach (var enemy in enemies)
        {
            await PowerCmd.Apply<WeakPower>(
                choiceContext,
                enemy,
                DynamicVars["Weak"].BaseValue,
                Owner.Creature,
                this);

            await CharmPower.ApplyCharmAsync(
                choiceContext,
                enemy,
                DynamicVars["Charm"].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Charm"].UpgradeValueBy(3m);
        DynamicVars["Weak"].UpgradeValueBy(1m);
    }
}
