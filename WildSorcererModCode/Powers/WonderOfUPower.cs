using MegaCrit.Sts2.Core.Entities.Powers;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 奇迹于你：
/// 将你触发的狂野魔法浪涌替换为「灾难」，从灾难表中抽取仅对敌方生效的灾厄效果。
/// </summary>
public sealed class WonderOfUPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    internal void TriggerFlash()
    {
        Flash();
    }
}
