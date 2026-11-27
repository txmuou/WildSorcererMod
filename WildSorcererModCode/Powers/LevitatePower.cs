using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 浮空（由「反重力」施加给敌方的 Debuff）：
/// 在玩家下回合开始时，该敌人受到等同于层数（Amount）的伤害并获得指定层数的易伤，随后移除。
/// </summary>
public sealed class LevitatePower : WildSorcererPower
{
    public const string VulnerableVarName = "Vulnerable";

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(VulnerableVarName, 0m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    internal void AddVulnerable(decimal amount)
    {
        if (amount <= 0m) return;
        DynamicVars[VulnerableVarName].BaseValue += amount;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (CombatState == null) return;

        var triggerPlayer = Applier?.Player ?? CombatState.Players.FirstOrDefault();
        if (player != triggerPlayer) return;

        var damage = Amount;
        var vuln = DynamicVars[VulnerableVarName].BaseValue;
        var dealer = Applier ?? player.Creature;

        Flash();
        await PowerCmd.Remove(this);

        if (Owner == null || Owner.IsDead) return;

        if (damage > 0)
        {
            await CreatureCmd.Damage(
                choiceContext,
                Owner,
                damage,
                ValueProp.Unpowered,
                dealer);
        }

        if (vuln > 0m && Owner.IsAlive)
        {
            await PowerCmd.Apply<VulnerablePower>(
                choiceContext,
                Owner,
                vuln,
                dealer,
                null);
        }
    }
}
