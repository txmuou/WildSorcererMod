using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 魅影纱衣：本回合中，带有魅惑的敌人对你造成的伤害降低 25%，动摇的敌人对你造成的伤害降低 50%，敌方回合结束后移除。
/// </summary>
public sealed class GlamourVeilPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CharmPower>()
    ];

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
            && dealer != null
            && dealer != Owner)
        {
            if (CharmPower.IsWavering(dealer, Owner))
            {
                return 0.50m;
            }
            if (CharmPower.GetCharmAmount(dealer, Owner) > 0)
            {
                return 0.75m;
            }
        }

        return 1m;
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Enemy) return;

        if (Owner.IsAlive)
        {
            await PowerCmd.Remove(this);
        }
    }
}
