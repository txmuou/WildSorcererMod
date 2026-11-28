using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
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
    private readonly HashSet<CardModel> _convertedCards = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>
    /// 将即将执行的单体 AttackCommand 原生转换为全体敌人攻击，
    /// 避免原目标在多段攻击中途阵亡时提前中断剩余段数。
    /// </summary>
    internal bool TryConvertAttackToAllOpponents(AttackCommand attackCommand)
    {
        if (Amount <= 0 || Owner.CombatState == null) return false;
        if (!attackCommand.IsSingleTargeted) return false;
        if (attackCommand.ModelSource is not CardModel card) return false;
        if (card.TargetType != TargetType.AnyEnemy || !CharismaPower.IsSpellSlotCard(card)) return false;

        var traverse = Traverse.Create(attackCommand);
        traverse.Field("_singleTarget").SetValue(null);
        traverse.Field("_combatState").SetValue(null);
        traverse.Field("_spawnVfxOnEachCreature").SetValue(true);
        attackCommand.TargetingAllOpponents(Owner.CombatState);

        MainFile.Logger.Info(
            $"[DistantMetamagic] Converted {card.Id.Entry} AttackCommand to AllOpponents (hitCount={traverse.Field("_hitCount").GetValue<int>()}, aliveEnemies={Owner.CombatState.HittableEnemies.Count(e => e.IsAlive)}).");

        _convertedCards.Add(card);
        _triggeredCards.Add(card);
        Flash();
        return true;
    }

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
            || _convertedCards.Contains(cardSource)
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
        if (!cardPlay.IsLastInSeries) return;

        _convertedCards.Remove(cardPlay.Card);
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
        _convertedCards.Clear();
        await PowerCmd.Remove(this);
    }
}

[HarmonyPatch(typeof(AttackCommand), nameof(AttackCommand.Execute))]
internal static class DistantMetamagicAttackCommandPatch
{
    [HarmonyPrefix]
    private static void ConvertSingleTargetSpellToAoe(AttackCommand __instance)
    {
        var distant = __instance.Attacker?.Powers
            .OfType<DistantMetamagicPower>()
            .FirstOrDefault();
        distant?.TryConvertAttackToAllOpponents(__instance);
    }
}
