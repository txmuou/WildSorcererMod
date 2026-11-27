using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 心灵低语（罕见攻击）：1费 + 1环位。
/// 造成 6 点伤害，给予 8(12) 点魅惑；若目标动摇，回复 1 点能量并抽 1 张牌。
/// </summary>
public sealed class DissonantWhispers() : WildSorcererCard(
    cost: 1,
    type: CardType.Attack,
    rarity: CardRarity.Uncommon,
    target: TargetType.AnyEnemy,
    spellSlotCost: 1)
{
    public override bool ExemptFromCharmAttackLoss => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new DynamicVar("Charm", 8m),
        new DynamicVar("Energy", 1m),
        new CardsVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CharmPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target == null) return;

        var wasWavering = CharmPower.IsWavering(target, Owner.Creature);

        await CommonActions.CardAttack(this, cardPlay, vfx: "vfx/vfx_attack_slash")
            .Execute(choiceContext);

        var charmedNow = false;
        if (target.IsAlive)
        {
            var beforeCharm = CharmPower.GetCharmAmount(target, Owner.Creature);
            var charmGain = DynamicVars["Charm"].IntValue;
            charmedNow = CharmPower.WouldBeWavering(target, beforeCharm + charmGain);

            await CharmPower.ApplyCharmAsync(
                choiceContext,
                target,
                DynamicVars["Charm"].BaseValue,
                Owner.Creature,
                this);
        }

        if (wasWavering || charmedNow || CharmPower.IsWavering(target, Owner.Creature))
        {
            await PlayerCmd.GainEnergy(DynamicVars["Energy"].BaseValue, Owner);
            await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Charm"].UpgradeValueBy(4m);
    }
}
