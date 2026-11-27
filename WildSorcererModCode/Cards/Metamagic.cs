using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 超魔法（稀有技能）：1费。
/// 从 3 张超魔法选项卡中选择 1 项，作用于下 1(2) 张消耗环位的法术卡：
/// 1. 孪生：法术卡会额外释放 1 次
/// 2. 瞬发：法术卡能量消耗变为 0（环位消耗不变）
/// 3. 远程：单体伤害法术卡变为全体伤害
/// </summary>
public sealed class Metamagic() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Rare,
    target: TargetType.Self)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Charges", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("static_hover_tips", "WILDSORCERERMOD-SPELL.title"),
            new LocString("static_hover_tips", "WILDSORCERERMOD-SPELL.description")),
        HoverTipFactory.FromPower<TwinnedMetamagicPower>(),
        HoverTipFactory.FromPower<QuickenedMetamagicPower>(),
        HoverTipFactory.FromPower<DistantMetamagicPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not CombatState combat) return;

        var charges = DynamicVars["Charges"].BaseValue;
        var twinned = combat.CreateCard<MetamagicTwinnedOption>(Owner);
        var quickened = combat.CreateCard<MetamagicQuickenedOption>(Owner);
        var distant = combat.CreateCard<MetamagicDistantOption>(Owner);
        CardModel[] options = [twinned, quickened, distant];

        if (IsUpgraded)
        {
            foreach (var option in options)
            {
                CardCmd.Upgrade(option, CardPreviewStyle.None);
            }
        }

        CardModel? chosen;
        try
        {
            chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, options, Owner, canSkip: false);
        }
        finally
        {
            foreach (var option in options)
            {
                combat.RemoveCard(option);
            }
        }

        switch (chosen)
        {
            case MetamagicQuickenedOption:
                await PowerCmd.Apply<QuickenedMetamagicPower>(choiceContext, Owner.Creature, charges, Owner.Creature, this);
                break;
            case MetamagicDistantOption:
                await PowerCmd.Apply<DistantMetamagicPower>(choiceContext, Owner.Creature, charges, Owner.Creature, this);
                break;
            default:
                await PowerCmd.Apply<TwinnedMetamagicPower>(choiceContext, Owner.Creature, charges, Owner.Creature, this);
                break;
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Charges"].UpgradeValueBy(1m);
    }
}
