using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 蚀命（熵变负面代价）：在你的下回合开始时，失去等同于层数的生命（不可格挡），随后移除。
/// </summary>
public sealed class LifeErosionPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return;

        var hpLoss = Amount;
        Flash();
        await PowerCmd.Remove(this);

        if (hpLoss > 0 && !Owner.IsDead)
        {
            await CreatureCmd.Damage(
                choiceContext,
                Owner,
                hpLoss,
                ValueProp.Unblockable | ValueProp.Unpowered,
                Owner);
        }
    }
}
