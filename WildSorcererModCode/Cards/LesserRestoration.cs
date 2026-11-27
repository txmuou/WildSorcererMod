using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 次级复原术（罕见技能）：1费 + 2环位。
/// 获得 7(10) 点格挡，清除你的虚弱、易伤、脆弱。
/// </summary>
public sealed class LesserRestoration() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Uncommon,
    target: TargetType.Self,
    spellSlotCost: 2)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(7m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<FrailPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CommonActions.CardBlock(this, cardPlay);

        if (Owner.Creature.HasPower<WeakPower>())
        {
            await PowerCmd.Remove<WeakPower>(Owner.Creature);
        }

        if (Owner.Creature.HasPower<VulnerablePower>())
        {
            await PowerCmd.Remove<VulnerablePower>(Owner.Creature);
        }

        if (Owner.Creature.HasPower<FrailPower>())
        {
            await PowerCmd.Remove<FrailPower>(Owner.Creature);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(3m);
    }
}
