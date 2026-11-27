using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using WildSorcererMod.WildSorcererModCode.Keywords;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 缓慢术（稀有能力 / 专注）：1费 + 2环位。
/// 专注（持续 3 回合）：给予所有敌人缓慢，所有敌人失去 3(5) 点力量；
/// 失去专注时取消缓慢并返还失去的力量。
/// </summary>
public sealed class SlowSpell() : WildSorcererCard(
    cost: 1,
    type: CardType.Power,
    rarity: CardRarity.Rare,
    target: TargetType.Self,
    spellSlotCost: 2)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        WildSorcererKeywords.Concentration
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("StrLoss", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<SlowConcentrationPower>(),
        HoverTipFactory.FromPower<ConcentrationShieldPower>(),
        HoverTipFactory.FromPower<SlowPower>(),
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var strLoss = DynamicVars["StrLoss"].IntValue;

        var concPower = await ActivateConcentrationAsync<SlowConcentrationPower>(
            choiceContext,
            cardPlay,
            ConcentrationPower.DefaultDuration);

        if (concPower == null || CombatState == null) return;

        concPower.Configure(strLoss);

        foreach (var enemy in CombatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            if (!enemy.IsAlive) continue;

            var hadSlowBefore = enemy.HasPower<SlowPower>();
            var appliedSlow = false;
            if (!hadSlowBefore)
            {
                var slow = await PowerCmd.Apply<SlowPower>(choiceContext, enemy, 1m, Owner.Creature, this);
                appliedSlow = slow != null && slow.Owner == enemy && enemy.HasPower<SlowPower>();
            }

            var strBefore = enemy.GetPowerAmount<StrengthPower>();
            await PowerCmd.Apply<StrengthPower>(choiceContext, enemy, -strLoss, Owner.Creature, this);
            var recordedStrLoss = Math.Max(0, strBefore - enemy.GetPowerAmount<StrengthPower>());

            if (appliedSlow || recordedStrLoss > 0)
            {
                concPower.RegisterAffectedEnemy(enemy, appliedSlow, recordedStrLoss);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["StrLoss"].UpgradeValueBy(2m);
    }
}
