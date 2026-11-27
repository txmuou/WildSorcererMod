using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 天谴（灾难表效果）：在你的下个回合开始时，所有敌人受到等同于层数的伤害，随后移除。
/// </summary>
public sealed class CalamityMeteorPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || CombatState == null) return;

        var damage = Amount;
        Flash();
        await PowerCmd.Remove(this);

        if (Owner.IsDead || damage <= 0) return;

        var aliveEnemies = CombatState.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (aliveEnemies.Count > 0)
        {
            await CreatureCmd.Damage(
                choiceContext,
                aliveEnemies,
                damage,
                ValueProp.Unpowered,
                Owner);
        }
    }
}
