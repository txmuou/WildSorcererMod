using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Vfx;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 律令死亡（稀有技能）：2费 + 3环位，保留，消耗。
/// 如果目标敌人的生命值小于等于 30(40) 点，则将其击杀（无视格挡与无实体，直接将血量归零）。
/// 这张牌被保留时，可击杀的生命值增加 7(10) 点。
/// </summary>
public sealed class PowerWordKill() : WildSorcererCard(
    cost: 2,
    type: CardType.Skill,
    rarity: CardRarity.Rare,
    target: TargetType.AnyEnemy,
    spellSlotCost: 3)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Retain,
        CardKeyword.Exhaust
    ];

    protected override bool ShouldGlowGoldInternal =>
        CombatState != null
        && CombatState.HittableEnemies.Any(e => e.IsAlive && e.CurrentHp <= DynamicVars["Threshold"].IntValue);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Threshold", 30m),
        new DynamicVar("Bonus", 7m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target == null || !target.IsAlive) return;

        if (target.CurrentHp <= DynamicVars["Threshold"].IntValue)
        {
            var vfxContainer = target.GetVfxContainer();
            if (vfxContainer != null)
            {
                vfxContainer.AddChildSafely(NBigSlashVfx.Create(target));
                vfxContainer.AddChildSafely(NBigSlashImpactVfx.Create(target));
            }

            await CreatureCmd.SetCurrentHp(target, 0m);
        }
    }

    public override Task AfterFlush(
        PlayerChoiceContext choiceContext,
        Player player,
        IReadOnlyCollection<CardModel> flushedCards,
        IReadOnlyCollection<CardModel> retainedCards)
    {
        if (player == Owner && retainedCards.Contains(this))
        {
            DynamicVars["Threshold"].BaseValue += DynamicVars["Bonus"].BaseValue;
        }

        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Threshold"].UpgradeValueBy(10m);
        DynamicVars["Bonus"].UpgradeValueBy(3m);
    }
}
