using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 笨拙（狂野魔法浪涌）：下回合开始时少抽等同于层数的牌，随后移除。
/// </summary>
public sealed class ClumsySurgePower : WildSorcererPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player == Owner.Player && Amount > 0)
        {
            return Math.Max(0m, count - Amount);
        }
        return count;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return;

        Flash();
        await PowerCmd.Remove(this);
    }
}
