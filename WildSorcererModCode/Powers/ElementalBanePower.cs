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
/// 元素灾祸（敌人 Debuff）：本回合内该敌人从「法术」中受到的伤害额外提高对应百分比（默认 +50% / +75%），玩家回合结束时移除。
/// </summary>
public sealed class ElementalBanePower : WildSorcererPower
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
        if (target == Owner
            && Amount > 0
            && !props.HasFlag(ValueProp.Unpowered)
            && CharismaPower.IsSpellSlotCard(cardSource))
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

        await PowerCmd.Remove(this);
    }
}
