using MegaCrit.Sts2.Core.Entities.Powers;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 混沌血脉：每次触发狂野魔法浪涌并在其结算完毕后，抽等同于层数的牌。
/// </summary>
public sealed class ChaosBloodlinePower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    internal void TriggerFlash() => Flash();
}
