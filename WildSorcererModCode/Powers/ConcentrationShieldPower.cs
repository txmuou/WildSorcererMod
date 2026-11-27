using MegaCrit.Sts2.Core.Entities.Powers;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 专注护盾：施放专注法术后获得 1 层。
/// 受到敌方伤害时消耗 1 层以抵挡专注被打断；失去专注时一并消失。
/// </summary>
public sealed class ConcentrationShieldPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    internal void TriggerFlash() => Flash();
}
