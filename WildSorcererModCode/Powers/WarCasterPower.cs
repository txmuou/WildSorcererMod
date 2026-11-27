using MegaCrit.Sts2.Core.Entities.Powers;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 战地施法者（War Caster）：
/// 你的专注不会再因受到伤害而被打断（即使专注护盾归零也不会中断专注）。
/// </summary>
public sealed class WarCasterPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    internal void TriggerFlash() => Flash();
}
