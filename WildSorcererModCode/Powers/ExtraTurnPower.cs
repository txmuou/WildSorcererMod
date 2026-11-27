using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 额外回合：当前回合结束时，立即再进行一个你的回合。
/// </summary>
public sealed class ExtraTurnPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldTakeExtraTurn(Player player)
    {
        return player == Owner.Player && Amount > 0;
    }

    public override async Task AfterTakingExtraTurn(Player player)
    {
        if (player != Owner.Player) return;

        Flash();
        await PowerCmd.Decrement(this);
    }
}
