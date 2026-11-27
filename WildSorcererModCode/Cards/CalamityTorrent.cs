using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Mechanics;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 灾厄洪流（先古攻击 / 欧洛巴斯的远古牙齿由「混乱箭」蜕变获得）：0费 + 1环位。
/// 先给予所有敌人 1(2) 层虚弱和易伤，再对所有敌人造成 12(18) 点伤害，随后触发 1(2) 次灾难。
/// </summary>
public sealed class CalamityTorrent() : WildSorcererCard(
    cost: 0,
    type: CardType.Attack,
    rarity: CardRarity.Ancient,
    target: TargetType.AllEnemies,
    spellSlotCost: 1)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(12m, ValueProp.Move),
        new DynamicVar("Weak", 1m),
        new DynamicVar("Vulnerable", 1m),
        new DynamicVar("Calamities", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
        new HoverTip(
            new LocString("static_hover_tips", "WILDSORCERERMOD-CALAMITY.title"),
            new LocString("static_hover_tips", "WILDSORCERERMOD-CALAMITY.description"))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null) return;

        var weak = DynamicVars["Weak"].BaseValue;
        var vuln = DynamicVars["Vulnerable"].BaseValue;

        foreach (var enemy in CombatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            if (!enemy.IsAlive) continue;
            await PowerCmd.Apply<WeakPower>(choiceContext, enemy, weak, Owner.Creature, this);
            if (enemy.IsAlive)
            {
                await PowerCmd.Apply<VulnerablePower>(choiceContext, enemy, vuln, Owner.Creature, this);
            }
        }

        if (CombatState.HittableEnemies.Count > 0)
        {
            await CommonActions.CardAttack(this, cardPlay, vfx: "vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }

        WildMagicSurge.QueueCalamity(Owner, DynamicVars["Calamities"].IntValue, 0, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Weak"].UpgradeValueBy(1m);
        DynamicVars["Vulnerable"].UpgradeValueBy(1m);
        DynamicVars.Damage.UpgradeValueBy(6m);
        DynamicVars["Calamities"].UpgradeValueBy(1m);
    }
}
