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
/// 超魔法·远程：本回合你打出的下 Amount 张消耗环位的单体伤害法术卡变为全体伤害，回合结束时移除。
/// </summary>
public sealed class DistantMetamagicPower : WildSorcererPower
{
    private bool _isSpreading;
    private readonly HashSet<CardModel> _triggeredCards = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (_isSpreading || Amount <= 0 || dealer != Owner || CombatState == null)
        {
            return;
        }

        if (cardSource == null
            || cardSource.TargetType != TargetType.AnyEnemy
            || !CharismaPower.IsSpellSlotCard(cardSource))
        {
            return;
        }

        _triggeredCards.Add(cardSource);

        var otherEnemies = CombatState.HittableEnemies
            .Where(e => e != target && e.IsAlive)
            .ToList();

        if (otherEnemies.Count == 0)
        {
            return;
        }

        _isSpreading = true;
        try
        {
            Flash();
            await CreatureCmd.Damage(
                choiceContext,
                otherEnemies,
                result.TotalDamage,
                ValueProp.Unpowered,
                Owner,
                cardSource,
                null);
        }
        finally
        {
            _isSpreading = false;
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_triggeredCards.Remove(cardPlay.Card) && Amount > 0)
        {
            await PowerCmd.Decrement(this);
        }
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side) return;

        _triggeredCards.Clear();
        await PowerCmd.Remove(this);
    }
}
