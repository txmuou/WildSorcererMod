using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 法师护甲（普通技能）：2费 + 1环位。
/// 获得 11(13) 点格挡；如果你没有格挡（获得第一段格挡前判定），则额外获得 3(4) 点格挡。
/// 两段格挡各自享受敏捷与魅力加成；无格挡时手牌发黄光。
/// </summary>
public sealed class MageArmor() : WildSorcererCard(
    cost: 2,
    type: CardType.Skill,
    rarity: CardRarity.Common,
    target: TargetType.Self,
    spellSlotCost: 1)
{
    public const string BonusBlockVarName = "BonusBlock";

    protected override bool ShouldGlowGoldInternal => Owner?.Creature?.Block <= 0;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(11m, ValueProp.Move),
        new BlockVar(BonusBlockVarName, 3m, ValueProp.Move)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var hadNoBlock = Owner.Creature.Block <= 0;

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (hadNoBlock && DynamicVars[BonusBlockVarName] is BlockVar bonusBlock)
        {
            await CreatureCmd.GainBlock(Owner.Creature, bonusBlock, cardPlay);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars[BonusBlockVarName].UpgradeValueBy(1m);
    }
}
