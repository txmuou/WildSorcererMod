using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 悔恨（狂野魔法浪涌）：在本回合结束时，每有一张手牌便失去等同于层数的生命值，随后移除。
/// </summary>
public sealed class RegretSurgePower : WildSorcererPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (Amount <= 0 || Owner.IsDead) return;

        var trackedPlayer = Owner.IsPlayer ? Owner.Player : (Applier?.Player ?? player);
        if (player != trackedPlayer) return;

        var handCount = player.PlayerCombatState?.Hand.Cards.Count ?? 0;
        if (handCount > 0)
        {
            Flash();
            await CreatureCmd.Damage(
                choiceContext,
                Owner,
                handCount * Amount,
                ValueProp.Unblockable | ValueProp.Unpowered,
                Owner.IsPlayer ? Owner : player.Creature);
        }

        if (Owner.IsAlive)
        {
            await PowerCmd.Remove(this);
        }
    }
}
