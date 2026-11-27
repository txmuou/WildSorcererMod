using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 鼓动贪欲（罕见技能，原「魅惑人类」）：1费 + 1环位。
/// 你每有 10(7) 金币，就给予敌人 1 点魅惑。
/// </summary>
public sealed class CharmPerson() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Uncommon,
    target: TargetType.AnyEnemy,
    spellSlotCost: 1)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar(10),
        new CalculationBaseVar(0m),
        new CalculationExtraVar(1m),
        new CalculatedVar("CalculatedCharm").WithMultiplier(
            (card, _) => Math.Floor((decimal)card.Owner.Gold / Math.Max(1m, card.DynamicVars.Gold.BaseValue)))
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CharmPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target == null || !target.IsAlive) return;

        var charmAmount = Math.Floor(((CalculatedVar)DynamicVars["CalculatedCharm"]).Calculate(target));
        if (charmAmount <= 0m) return;

        await CharmPower.ApplyCharmAsync(
            choiceContext,
            target,
            charmAmount,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Gold.UpgradeValueBy(-3m);
    }
}
