using MegaCrit.Sts2.Core.Entities.Powers;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 幸运（Luck）：每 1 层幸运都会使你在每次「狂野魔法浪涌」中的可重掷次数 +1。
/// </summary>
public sealed class LuckPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
}
