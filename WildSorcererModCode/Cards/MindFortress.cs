using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 心神壁垒（罕见技能）：1费。
/// 获得 5(6) 点格挡；如果你正在专注，额外获得 5(6) 点格挡，并使专注回合数 +1。
/// </summary>
public sealed class MindFortress() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Uncommon,
    target: TargetType.Self)
{
    private bool IsConcentrating =>
        Owner?.Creature?.Powers.OfType<ConcentrationPower>().Any() == true;

    protected override bool ShouldGlowGoldInternal => IsConcentrating;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new DynamicVar("DurationGain", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("card_keywords", "WILDSORCERERMOD-CONCENTRATION.title"),
            new LocString("card_keywords", "WILDSORCERERMOD-CONCENTRATION.description"))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var activeConcentrations = Owner.Creature.Powers
            .OfType<ConcentrationPower>()
            .ToList();

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (activeConcentrations.Count > 0)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

            var gain = DynamicVars["DurationGain"].BaseValue;
            foreach (var concentration in activeConcentrations)
            {
                await PowerCmd.ModifyAmount(choiceContext, concentration, gain, Owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(1m);
    }
}
