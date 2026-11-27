using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 命门（灾难表效果）：本回合该敌人从攻击牌受到的伤害增加对应百分比（默认 +50% 即 1.5 倍），玩家回合结束时移除。
/// </summary>
public sealed class CalamityExposedPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (Amount > 0
            && target == Owner
            && !props.HasFlag(ValueProp.Unpowered)
            && cardSource is { Type: CardType.Attack })
        {
            return 1m + (Amount / 100m);
        }

        return 1m;
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player) return;

        if (Owner.IsAlive)
        {
            await PowerCmd.Remove(this);
        }
    }
}
