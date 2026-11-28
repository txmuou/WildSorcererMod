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
/// 卡尔萨斯登神术状态：
/// 本回合你的攻击牌造成 3 倍伤害；回合结束时承受 9999 点不可格挡伤害（可被无形/缓冲等机制抵挡）。
/// 标记为 Buff 以避免被人工制品抵消（与观者「渎神」一致）。
/// </summary>
public sealed class KarsusDivinityPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer != Owner) return 1m;
        if (!props.IsPoweredAttack()) return 1m;
        if (cardSource == null || cardSource.Type != CardType.Attack) return 1m;

        return 3m;
    }

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side) return;

        Flash();
        if (Owner.IsAlive)
        {
            await CreatureCmd.Damage(
                choiceContext,
                Owner,
                9999m,
                ValueProp.Unblockable | ValueProp.Unpowered,
                null,
                null);
        }

        await PowerCmd.Remove(this);
    }
}
