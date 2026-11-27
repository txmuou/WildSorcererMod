using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 心灵尖啸（稀有攻击）：1费 + 2环位。
/// 对所有敌人造成 2(3) 点伤害 3 次，给予等同于伤害的魅惑；如果有敌人动摇，就重复此效果。
/// </summary>
public sealed class PsychicScream() : WildSorcererCard(
    cost: 1,
    type: CardType.Attack,
    rarity: CardRarity.Rare,
    target: TargetType.AllEnemies,
    spellSlotCost: 2)
{
    public override bool ExemptFromCharmAttackLoss => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(2m, ValueProp.Move),
        new RepeatVar(3)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CharmPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var combat = CombatState;
        if (combat == null) return;

        var wasAnyWavering = combat.HittableEnemies.Any(e => e.IsAlive && CharmPower.IsWavering(e, Owner.Creature));
        var reachedWaveringThisPass = await ExecutePassAsync(choiceContext, combat, cardPlay);

        var shouldRepeat = wasAnyWavering
            || reachedWaveringThisPass
            || combat.HittableEnemies.Any(e => e.IsAlive && CharmPower.IsWavering(e, Owner.Creature));

        if (shouldRepeat && combat.HittableEnemies.Any(e => e.IsAlive))
        {
            await ExecutePassAsync(choiceContext, combat, cardPlay);
        }
    }

    private async Task<bool> ExecutePassAsync(
        PlayerChoiceContext choiceContext,
        MegaCrit.Sts2.Core.Combat.ICombatState combat,
        CardPlay cardPlay)
    {
        if (!combat.HittableEnemies.Any(e => e.IsAlive)) return false;

        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(DynamicVars.Repeat.IntValue)
            .FromCard(this, cardPlay)
            .TargetingAllOpponents(combat)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        var damageByTarget = new Dictionary<Creature, int>();
        foreach (var hit in attack.Results.SelectMany(x => x))
        {
            if (hit.Receiver == null) continue;
            if (hit.TotalDamage > 0)
            {
                damageByTarget[hit.Receiver] = damageByTarget.GetValueOrDefault(hit.Receiver) + hit.TotalDamage;
            }
        }

        var reachedWavering = false;
        foreach (var (enemy, totalDamage) in damageByTarget)
        {
            if (!enemy.IsAlive || totalDamage <= 0) continue;

            var beforeCharm = CharmPower.GetCharmAmount(enemy, Owner.Creature);
            if (CharmPower.WouldBeWavering(enemy, beforeCharm + totalDamage))
            {
                reachedWavering = true;
            }

            await CharmPower.ApplyCharmAsync(
                choiceContext,
                enemy,
                totalDamage,
                Owner.Creature,
                this);
        }

        return reachedWavering;
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}
