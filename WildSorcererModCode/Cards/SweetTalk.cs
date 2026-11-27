using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 甜言蜜语（普通技能）：1费，获得 8(11) 点格挡，给予 5(8) 点魅惑。
/// </summary>
public sealed class SweetTalk() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Common,
    target: TargetType.AnyEnemy)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move),
        new DynamicVar("Charm", 5m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CharmPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CommonActions.CardBlock(this, cardPlay);

        var target = cardPlay.Target;
        if (target != null && target.IsAlive)
        {
            await CharmPower.ApplyCharmAsync(
                choiceContext,
                target,
                DynamicVars["Charm"].BaseValue,
                Owner.Creature,
                this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
        DynamicVars["Charm"].UpgradeValueBy(3m);
    }
}
