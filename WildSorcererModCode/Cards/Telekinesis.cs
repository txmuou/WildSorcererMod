using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 心灵遥控（稀有攻击）：1费 + 1环位。
/// 选择并消耗抽牌堆的 1 张卡。
/// 被消耗的卡每有 1 点费用就造成 10(13) 点伤害；如果是状态或诅咒，则给予 1 层虚弱和 1 层易伤。
/// （没有费用或 X 费的卡牌视为 0 费）
/// </summary>
public sealed class Telekinesis() : WildSorcererCard(
    cost: 1,
    type: CardType.Attack,
    rarity: CardRarity.Rare,
    target: TargetType.AnyEnemy,
    spellSlotCost: 1)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move),
        new DynamicVar("Debuff", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(CardKeyword.Exhaust),
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    private static int ResolveExhaustedCardCost(CardModel card)
    {
        if (card.Keywords.Contains(CardKeyword.Unplayable)) return 0;
        if (card.EnergyCost.CostsX) return 0;
        if (card.EnergyCost.Canonical < 0) return 0;
        return Math.Max(0, card.EnergyCost.GetWithModifiers(CostModifiers.All));
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        var drawPile = PileType.Draw.GetPile(Owner);
        if (drawPile.Cards.Count == 0) return;

        var prefs = new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, 1);
        var selected = (await CardSelectCmd.FromCombatPile(choiceContext, drawPile, Owner, prefs))
            .FirstOrDefault();
        if (selected == null) return;

        var cardCost = ResolveExhaustedCardCost(selected);
        var isStatusOrCurse = selected.Type is CardType.Status or CardType.Curse;

        await CardCmd.Exhaust(choiceContext, selected);

        if (target == null || !target.IsAlive) return;

        if (cardCost > 0)
        {
            await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                .WithHitCount(cardCost)
                .FromCard(this, cardPlay)
                .Targeting(target)
                .WithHitFx("vfx/vfx_attack_blunt", null, "blunt_attack.mp3")
                .Execute(choiceContext);
        }

        if (isStatusOrCurse && target.IsAlive)
        {
            var debuff = DynamicVars["Debuff"].BaseValue;
            await PowerCmd.Apply<WeakPower>(choiceContext, target, debuff, Owner.Creature, this);
            if (target.IsAlive)
            {
                await PowerCmd.Apply<VulnerablePower>(choiceContext, target, debuff, Owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
