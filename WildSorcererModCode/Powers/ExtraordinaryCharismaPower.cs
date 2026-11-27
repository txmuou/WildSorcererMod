using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using WildSorcererMod.WildSorcererModCode.Cards;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 超凡魅力监听状态：若本回合内有非爪牙敌人死亡，则使本次打出的「超凡魅力」永久增加 2 点魅力。
/// </summary>
public sealed class ExtraordinaryCharismaPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    internal ExtraordinaryCharisma? CardInstance { get; set; }

    public override async Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature target,
        CardModel? source,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (wasRemovalPrevented || target.Side == Owner.Side) return;
        if (target.HasPower<MinionPower>() || !target.Powers.All(p => p.ShouldOwnerDeathTriggerFatal())) return;

        if (CardInstance != null)
        {
            Flash();
            CardInstance.PermanentlyIncreaseCharisma(ExtraordinaryCharisma.PermanentGain);
            CardInstance = null;
        }

        await PowerCmd.Remove(this);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side) return;

        await PowerCmd.Remove(this);
    }
}
