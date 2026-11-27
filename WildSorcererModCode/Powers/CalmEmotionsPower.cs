using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 安抚：你的攻击不再减少魅惑；升级版每次出牌命中敌人时额外给予对应点数的魅惑（按出牌计数，多段攻击对同一目标只触发一次）。
/// </summary>
public sealed class CalmEmotionsPower : WildSorcererPower
{
    public const string CharmGainVarName = "CharmGain";

    private readonly HashSet<(CardModel Card, Creature Target)> _triggeredThisPlay = [];

    public int CharmGain { get; private set; }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(CharmGainVarName, 0m)
    ];

    internal void AddCharmGain(int delta)
    {
        CharmGain += delta;
        DynamicVars[CharmGainVarName].BaseValue = CharmGain;
        Flash();
    }

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (dealer != Owner || CharmGain <= 0 || !target.IsAlive || target.Side == Owner.Side)
        {
            return;
        }

        if (!props.HasFlag(ValueProp.Move))
        {
            return;
        }

        if (cardSource != null && !_triggeredThisPlay.Add((cardSource, target)))
        {
            return;
        }

        Flash();
        await CharmPower.ApplyCharmAsync(
            choiceContext,
            target,
            CharmGain,
            Owner,
            cardSource);
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        _triggeredThisPlay.RemoveWhere(pair => pair.Card == cardPlay.Card);
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        _triggeredThisPlay.Clear();
        return Task.CompletedTask;
    }
}
