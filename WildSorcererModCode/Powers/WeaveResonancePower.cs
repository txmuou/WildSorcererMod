using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 魔网共鸣（多实例能力）：
/// 每累计花费 Threshold（4 或 3）点环位，就获得 Amount 点能量。
/// 图标层数显示距离下次触发还需花费的环位点数（类似神气制胜）。
/// </summary>
public sealed class WeaveResonancePower : WildSorcererPower
{
    public const string ThresholdVarName = "Threshold";
    public const string SlotsLeftVarName = "SlotsLeft";

    private int _progress;
    private int _pendingTriggers;

    public int Threshold { get; private set; } = 4;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    public override int DisplayAmount => DynamicVars[SlotsLeftVarName].IntValue;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(ThresholdVarName, 4m),
        new DynamicVar(SlotsLeftVarName, 4m)
    ];

    internal void Configure(int threshold)
    {
        Threshold = Math.Max(1, threshold);
        _progress = 0;
        DynamicVars[ThresholdVarName].BaseValue = Threshold;
        DynamicVars[SlotsLeftVarName].BaseValue = Threshold;
        InvokeDisplayAmountChanged();
    }

    internal static void NotifySlotsSpent(Player? player, int spent)
    {
        if (player == null || spent <= 0) return;

        foreach (var power in player.Creature.Powers.OfType<WeaveResonancePower>())
        {
            power.OnOwnerSpentSlots(spent);
        }
    }

    private void OnOwnerSpentSlots(int spent)
    {
        if (Amount <= 0 || Threshold <= 0) return;

        _progress += spent;
        var triggers = _progress / Threshold;
        _progress %= Threshold;

        DynamicVars[SlotsLeftVarName].BaseValue = Threshold - _progress;
        InvokeDisplayAmountChanged();

        if (triggers > 0)
        {
            _pendingTriggers += triggers;
        }
    }

    private async Task FlushPendingEnergyAsync()
    {
        if (_pendingTriggers <= 0 || Owner.Player == null) return;

        var triggers = _pendingTriggers;
        _pendingTriggers = 0;
        Flash();
        await PlayerCmd.GainEnergy(triggers * Amount, Owner.Player);
    }

    public override async Task BeforeCardPlayed(CardPlay cardPlay)
    {
        await base.BeforeCardPlayed(cardPlay);
        if (cardPlay.Card.Owner == Owner.Player)
        {
            await FlushPendingEnergyAsync();
        }
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await base.AfterCardPlayed(choiceContext, cardPlay);
        if (cardPlay.Card.Owner == Owner.Player)
        {
            await FlushPendingEnergyAsync();
        }
    }
}
