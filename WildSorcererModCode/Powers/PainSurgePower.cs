using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 疼痛（狂野魔法浪涌）：本回合每打出一张牌，失去等同于层数的生命值，回合结束时移除。
/// </summary>
public sealed class PainSurgePower : WildSorcererPower
{
    private readonly HashSet<CardPlay> _trackedPlays = [];

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (Amount <= 0 || Owner.IsDead) return Task.CompletedTask;

        var trackedPlayer = Owner.IsPlayer ? Owner.Player : Applier?.Player;
        if (trackedPlayer == null || cardPlay.Card.Owner == trackedPlayer)
        {
            _trackedPlays.Add(cardPlay);
        }
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (!_trackedPlays.Remove(cardPlay) || Amount <= 0 || Owner.IsDead) return;

        Flash();
        var dealer = Owner.IsPlayer ? Owner : cardPlay.Card.Owner.Creature;
        await CreatureCmd.Damage(
            choiceContext,
            Owner,
            Amount,
            ValueProp.Unblockable | ValueProp.Unpowered,
            dealer);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player) return;

        _trackedPlays.Clear();
        if (Owner.IsAlive)
        {
            await PowerCmd.Remove(this);
        }
    }
}
