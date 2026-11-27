using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 至圣斩（罕见攻击）：0费 + 2环位。
/// 对敌人造成 6(8) 点伤害 2 次，将此牌返回你的手牌。如果此牌击杀了敌人，回复 2 环位。
/// </summary>
public sealed class DivineSmite() : WildSorcererCard(
    cost: 0,
    type: CardType.Attack,
    rarity: CardRarity.Uncommon,
    target: TargetType.AnyEnemy,
    spellSlotCost: 2)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new RepeatVar(2),
        new DynamicVar("Slots", 2m)
    ];

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card,
        bool isAutoPlay,
        ResourceInfo resources,
        CardLocation cardLocation)
    {
        if (card == this && cardLocation.pileType == PileType.Discard)
        {
            return new CardLocation(cardLocation.player, PileType.Hand, cardLocation.position);
        }

        return cardLocation;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target == null) return;

        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .WithHitCount(DynamicVars.Repeat.IntValue)
            .FromCard(this, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (attack.Results.SelectMany(x => x).Any(r => r.WasTargetKilled))
        {
            if (CustomResources<SpellSlotResource>.TryGet(Owner.PlayerCombatState, out var slots))
            {
                slots.ModifyAmount(DynamicVars["Slots"].IntValue);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
