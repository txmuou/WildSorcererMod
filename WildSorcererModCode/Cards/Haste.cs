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
/// 加速术（稀有能力 / 专注）：1费 + 3环位。
/// 获得 1 点敏捷和 2 点能量，抽 2 张牌；
/// 专注期间（持续 3 回合），回合开始时获得 1 点能量并额外抽 1(2) 张牌；
/// 失去专注时失去敏捷加成并获得 1 层倦怠。
/// </summary>
public sealed class Haste() : WildSorcererCard(
    cost: 1,
    type: CardType.Power,
    rarity: CardRarity.Rare,
    target: TargetType.Self,
    spellSlotCost: 3)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        WildSorcererKeywords.Concentration
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Dexterity", HastePower.DexterityBonus),
        new DynamicVar("InstantEnergy", 2m),
        new DynamicVar("InstantDraw", 2m),
        new DynamicVar("TurnEnergy", 1m),
        new DynamicVar("TurnDraw", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<HastePower>(),
        HoverTipFactory.FromPower<ConcentrationShieldPower>(),
        HoverTipFactory.FromPower<LethargyPower>(),
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var turnEnergy = DynamicVars["TurnEnergy"].IntValue;
        var turnDraw = DynamicVars["TurnDraw"].IntValue;
        var instantEnergy = DynamicVars["InstantEnergy"].BaseValue;
        var instantDraw = DynamicVars["InstantDraw"].BaseValue;

        var existingHaste = Owner.Creature.Powers.OfType<HastePower>().FirstOrDefault();
        if (existingHaste != null)
        {
            var delta = HastePower.TotalDuration - existingHaste.Amount;
            if (delta != 0)
            {
                await PowerCmd.Apply<HastePower>(choiceContext, Owner.Creature, delta, Owner.Creature, this);
            }
            existingHaste.RefreshBonus(turnEnergy, turnDraw);
            await PowerCmd.Apply<ConcentrationShieldPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
            await PlayerCmd.GainEnergy(instantEnergy, Owner);
            await CardPileCmd.Draw(choiceContext, instantDraw, Owner);
            return;
        }

        var hastePower = await ActivateConcentrationAsync<HastePower>(
            choiceContext,
            cardPlay,
            HastePower.TotalDuration);

        await PowerCmd.Apply<DexterityPower>(
            choiceContext,
            Owner.Creature,
            HastePower.DexterityBonus,
            Owner.Creature,
            this);

        hastePower?.Configure(turnEnergy, turnDraw, HastePower.DexterityBonus);

        await PlayerCmd.GainEnergy(instantEnergy, Owner);
        await CardPileCmd.Draw(choiceContext, instantDraw, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["TurnDraw"].UpgradeValueBy(1m);
    }
}
