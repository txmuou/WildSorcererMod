using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 倦怠（加速术失去专注副作用）：
/// 在你的下个回合开始时，每层少获得 1 点能量、少抽 2 张牌，随后移除。
/// </summary>
public sealed class LethargyPower : WildSorcererPower
{
    public const string DrawLossVarName = "DrawLoss";
    public const int DrawLossPerStack = 2;

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(DrawLossVarName, DrawLossPerStack)
    ];

    private void RefreshVars()
    {
        DynamicVars[DrawLossVarName].BaseValue = Math.Max(1, Amount) * DrawLossPerStack;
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
        if (player == Owner.Player && Amount > 0)
        {
            await PlayerCmd.LoseEnergy(Amount, player);
        }
    }

    public override decimal ModifyHandDraw(Player player, decimal count)
    {
        if (player == Owner.Player && Amount > 0)
        {
            return Math.Max(0m, count - Amount * DrawLossPerStack);
        }
        return count;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return;

        Flash();
        await PowerCmd.Remove(this);
    }
}
