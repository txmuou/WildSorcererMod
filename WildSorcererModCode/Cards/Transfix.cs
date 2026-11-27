using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 沉鱼落雁（稀有技能）：1费。
/// 给予敌人 15(20) 点魅惑；如果敌人没有动摇，则将给予的魅惑翻倍。
/// </summary>
public sealed class Transfix() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Rare,
    target: TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Charm", 15m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CharmPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target == null || !target.IsAlive) return;

        var charmGain = DynamicVars["Charm"].BaseValue;
        await CharmPower.ApplyCharmAsync(
            choiceContext,
            target,
            charmGain,
            Owner.Creature,
            this);

        if (target.IsAlive && !CharmPower.IsWavering(target, Owner.Creature))
        {
            await CharmPower.ApplyCharmAsync(
                choiceContext,
                target,
                charmGain,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Charm"].UpgradeValueBy(5m);
    }
}
