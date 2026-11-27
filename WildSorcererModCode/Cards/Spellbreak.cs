using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 破法震击（稀有攻击）：2费。
/// 造成 19(23) 点伤害；如果你正在专注，结束你的专注使伤害翻倍。
/// </summary>
public sealed class Spellbreak() : WildSorcererCard(
    cost: 2,
    type: CardType.Attack,
    rarity: CardRarity.Rare,
    target: TargetType.AnyEnemy)
{
    private bool IsConcentrating =>
        Owner?.Creature?.Powers.OfType<ConcentrationPower>().Any() == true;

    protected override bool ShouldGlowGoldInternal => IsConcentrating;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(19m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("card_keywords", "WILDSORCERERMOD-CONCENTRATION.title"),
            new LocString("card_keywords", "WILDSORCERERMOD-CONCENTRATION.description"))
    ];

    public override decimal ModifyDamageMultiplicative(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (cardSource == this
            && dealer == Owner?.Creature
            && IsConcentrating)
        {
            return 2m;
        }

        return 1m;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target == null || !target.IsAlive) return;

        var activeConcentrations = Owner.Creature.Powers
            .OfType<ConcentrationPower>()
            .ToList();

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        foreach (var concentration in activeConcentrations)
        {
            await PowerCmd.Remove(concentration);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(4m);
    }
}
