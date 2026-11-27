using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 昏迷：玩家本回合无法打出任何卡牌，并自动跳过本回合（用于加速术结束/失去专注后的倦怠昏迷）。
/// </summary>
public sealed class StunnedPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType)
    {
        if (Amount > 0 && card.Owner == Owner.Player)
        {
            return false;
        }
        return true;
    }

    public override async Task AfterAutoPrePlayPhaseEnteredLate(
        PlayerChoiceContext choiceContext,
        Player player)
    {
        if (player != Owner.Player || Amount <= 0) return;

        Flash();
        await Cmd.Wait(0.45f);
        PlayerCmd.EndTurn(player, canBackOut: false);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || Amount <= 0) return;

        await PowerCmd.Decrement(this);
    }
}
