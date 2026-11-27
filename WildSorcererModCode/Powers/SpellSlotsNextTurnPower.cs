using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 下回合环位：在下回合开始时回复等同于层数的环位，随后移除。
/// </summary>
public sealed class SpellSlotsNextTurnPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || Amount <= 0) return;

        Flash();
        if (CustomResources<SpellSlotResource>.TryGet(player.PlayerCombatState, out var slots))
        {
            slots.ModifyAmount(Amount);
        }

        await PowerCmd.Remove(this);
    }
}
