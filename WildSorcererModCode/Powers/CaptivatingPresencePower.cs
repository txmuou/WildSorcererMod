using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 倾城之姿：每当你给予敌人魅惑时，获得等同于层数的格挡。
/// </summary>
public sealed class CaptivatingPresencePower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public static async Task NotifyCharmAppliedAsync(Creature? applier)
    {
        if (applier == null || applier.IsDead) return;

        var power = applier.Powers.OfType<CaptivatingPresencePower>().FirstOrDefault();
        if (power == null || power.Amount <= 0) return;

        power.Flash();
        await CreatureCmd.GainBlock(applier, power.Amount, ValueProp.Unpowered, null);
    }
}
