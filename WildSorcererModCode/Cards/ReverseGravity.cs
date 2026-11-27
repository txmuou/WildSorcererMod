using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 反重力（稀有技能）：1费 + 2环位，消耗。
/// 给予所有敌人 2(3) 层虚弱与「浮空」（下回合开始时受到 14(18) 点伤害并获得 2(3) 层易伤）。
/// </summary>
public sealed class ReverseGravity() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Rare,
    target: TargetType.AllEnemies,
    spellSlotCost: 2)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Exhaust
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Weak", 2m),
        new DynamicVar("FallDamage", 14m),
        new DynamicVar("Vulnerable", 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<LevitatePower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null) return;

        var weak = DynamicVars["Weak"].BaseValue;
        var fallDamage = DynamicVars["FallDamage"].BaseValue;
        var vuln = DynamicVars["Vulnerable"].BaseValue;

        foreach (var enemy in CombatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            if (!enemy.IsAlive) continue;
            await PowerCmd.Apply<WeakPower>(
                choiceContext,
                enemy,
                weak,
                Owner.Creature,
                this);

            if (!enemy.IsAlive) continue;
            var levitate = await PowerCmd.Apply<LevitatePower>(
                choiceContext,
                enemy,
                fallDamage,
                Owner.Creature,
                this);

            if (levitate != null && levitate.Owner == enemy && enemy.Powers.Contains(levitate))
            {
                levitate.AddVulnerable(vuln);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Weak"].UpgradeValueBy(1m);
        DynamicVars["FallDamage"].UpgradeValueBy(4m);
        DynamicVars["Vulnerable"].UpgradeValueBy(1m);
    }
}
