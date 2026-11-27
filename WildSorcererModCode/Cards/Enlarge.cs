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
/// 变巨术（稀有能力 / 专注）：1费 + 1环位。
/// 基础：在你的回合开始时，获得 2 点力量和 1 点敏捷（持续 3 回合）。
/// 升级：打出时立即获得 1 点力量和 1 点敏捷，并在你的回合开始时获得 2 点力量和 1 点敏捷。
/// 停止专注时不会失去已获得的力量和敏捷。
/// </summary>
public sealed class Enlarge() : WildSorcererCard(
    cost: 1,
    type: CardType.Power,
    rarity: CardRarity.Rare,
    target: TargetType.Self,
    spellSlotCost: 1)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        WildSorcererKeywords.Concentration
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("InstantGain", 0m),
        new DynamicVar("StrengthGain", 2m),
        new DynamicVar("DexterityGain", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<EnlargePower>(),
        HoverTipFactory.FromPower<ConcentrationShieldPower>(),
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var instantGain = DynamicVars["InstantGain"].BaseValue;
        if (instantGain > 0m)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, instantGain, Owner.Creature, this);
            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, instantGain, Owner.Creature, this);
        }

        var power = await ActivateConcentrationAsync<EnlargePower>(choiceContext, cardPlay);
        power?.Configure(DynamicVars["StrengthGain"].IntValue, DynamicVars["DexterityGain"].IntValue);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["InstantGain"].UpgradeValueBy(1m);
    }
}
