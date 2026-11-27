using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 魔网化身：在你的回合开始时，获得等同于层数的环位。
/// </summary>
public sealed class WeaveIncarnatePower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || Amount <= 0) return Task.CompletedTask;

        Flash();
        if (CustomResources<SpellSlotResource>.TryGet(player.PlayerCombatState, out var slots))
        {
            slots.ModifyAmount(Amount);
        }

        return Task.CompletedTask;
    }
}
