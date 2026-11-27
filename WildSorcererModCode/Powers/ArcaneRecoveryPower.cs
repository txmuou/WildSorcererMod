using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 术法复苏（Arcane Recovery）：
/// 在回合结束时（在默认自动 +1 环位之后）减少 2 * Amount 点环位；
/// 在每个回合开始时获得 Amount 点能量。
/// </summary>
public sealed class ArcaneRecoveryPower : WildSorcererPower
{
    public const string SlotLossVarName = "SlotLoss";
    public const int SlotLossPerStack = 2;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(SlotLossVarName, SlotLossPerStack)
    ];

    private void RefreshVars()
    {
        DynamicVars[SlotLossVarName].BaseValue = Math.Max(1, Amount) * SlotLossPerStack;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        RefreshVars();
        return base.AfterApplied(applier, cardSource);
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power == this)
        {
            RefreshVars();
        }
        return base.AfterPowerAmountChanged(choiceContext, power, amount, applier, cardSource);
    }

    public override async Task AfterEnergyReset(Player player)
    {
        if (player != Owner.Player || Amount <= 0) return;

        Flash();
        await PlayerCmd.GainEnergy(Amount, player);
    }

    public override Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || Amount <= 0) return Task.CompletedTask;

        Flash();
        if (CustomResources<SpellSlotResource>.TryGet(Owner.Player?.PlayerCombatState, out var spellSlots))
        {
            spellSlots.LoseSlotsWithoutSpendTracking(Amount * SlotLossPerStack);
        }

        return Task.CompletedTask;
    }
}
