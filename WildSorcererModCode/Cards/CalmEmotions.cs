using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 安抚（稀有能力）：1费。
/// 基础：你的攻击不再减少魅惑。
/// 升级：获得「固有」，且你的攻击改为给予 1 点魅惑（多次打出可叠加；按出牌计数，多段攻击对同一目标只触发一次）。
/// </summary>
public sealed class CalmEmotions() : WildSorcererCard(
    cost: 1,
    type: CardType.Power,
    rarity: CardRarity.Rare,
    target: TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("CharmGain", 0m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CalmEmotionsPower>(),
        HoverTipFactory.FromPower<CharmPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var existing = Owner.Creature.GetPower<CalmEmotionsPower>();
        existing ??= await PowerCmd.Apply<CalmEmotionsPower>(
            choiceContext,
            Owner.Creature,
            1m,
            Owner.Creature,
            this);

        var gain = DynamicVars["CharmGain"].IntValue;
        if (gain > 0)
        {
            existing?.AddCharmGain(gain);
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
        DynamicVars["CharmGain"].UpgradeValueBy(1m);
    }
}
