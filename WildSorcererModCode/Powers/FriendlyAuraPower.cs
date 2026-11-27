using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 友善之域：在你的回合结束时，给予所有敌人等同于层数的魅惑。
/// </summary>
public sealed class FriendlyAuraPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || Amount <= 0) return;

        var enemies = CombatState.HittableEnemies.Where(e => e.IsAlive).ToList();
        if (enemies.Count == 0) return;

        Flash();
        foreach (var enemy in enemies)
        {
            await CharmPower.ApplyCharmAsync(choiceContext, enemy, Amount, Owner, null);
        }
    }
}
