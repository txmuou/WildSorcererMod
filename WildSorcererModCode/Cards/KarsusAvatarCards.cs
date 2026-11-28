using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using WildSorcererMod.WildSorcererModCode.Character;
using WildSorcererMod.WildSorcererModCode.Extensions;
using WildSorcererMod.WildSorcererModCode.Powers;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 禁忌材料（事件卡）：0费0环，消耗。
/// 在抽牌堆中放入一张「泰拉斯奎砂囊」；升级后获得「固有」。
/// </summary>
[Pool(typeof(EventCardPool))]
public sealed class ForbiddenReagents() : CustomCardModel(
    baseCost: 0,
    type: CardType.Skill,
    rarity: CardRarity.Event,
    target: TargetType.Self)
{
    public override CardPoolModel VisualCardPool => ModelDb.CardPool<WildSorcererCardPool>();
    public override bool CanBeGeneratedInCombat => false;

    public override string CustomPortraitPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigCardImagePath();
    public override string PortraitPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();
    public override string BetaPortraitPath => $"beta/{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<TarrasqueGizzard>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null) return;

        var nextCard = CombatState.CreateCard<TarrasqueGizzard>(Owner);
        var result = await CardPileCmd.AddGeneratedCardToCombat(nextCard, PileType.Draw, Owner, CardPilePosition.Random);
        CardCmd.PreviewCardPileAdd(result);
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}

/// <summary>
/// 卡尔萨斯登神术传奇施法材料共享基类（0环，消耗）：
/// 本场战斗环位上限 +1 并回复 1 点环位（升级后回复 2 点环位），随后生成下一阶段卡牌。
/// </summary>
[Pool(typeof(TokenCardPool))]
public abstract class KarsusReagentCard(int baseCost) : CustomCardModel(
    baseCost: baseCost,
    type: CardType.Skill,
    rarity: CardRarity.Token,
    target: TargetType.Self)
{
    public override CardPoolModel VisualCardPool => ModelDb.CardPool<WildSorcererCardPool>();
    public override bool CanBeGeneratedInCombat => false;

    public override string CustomPortraitPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigCardImagePath();
    public override string PortraitPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();
    public override string BetaPortraitPath => $"beta/{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("MaxSlots", 1m),
        new DynamicVar("Slots", 1m)
    ];

    protected static IHoverTip SpellSlotHoverTip =>
        new HoverTip(
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.title"),
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.description"));

    protected void GrantSlotExpansionAndRecover()
    {
        if (CustomResources<SpellSlotResource>.TryGet(Owner.PlayerCombatState, out var slots))
        {
            slots.AddBonusMaxSlots((int)DynamicVars["MaxSlots"].BaseValue);
            var recover = (int)DynamicVars["Slots"].BaseValue;
            if (recover > 0 && slots.Amount < slots.EffectiveMaxSlots)
            {
                slots.ModifyAmount(recover);
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Slots"].UpgradeValueBy(1m);
    }
}

/// <summary>
/// 泰拉斯奎砂囊（衍生牌）：1费0环，消耗。
/// 本场战斗环位上限 +1 并回复 1 点环位（升级 +1 环位回复），在抽牌堆中放入一张「金龙脑垂体」。
/// </summary>
public sealed class TarrasqueGizzard() : KarsusReagentCard(baseCost: 1)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SpellSlotHoverTip,
        HoverTipFactory.FromCard<GoldDragonPituitary>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        GrantSlotExpansionAndRecover();
        if (CombatState == null) return;

        var nextCard = CombatState.CreateCard<GoldDragonPituitary>(Owner);
        var result = await CardPileCmd.AddGeneratedCardToCombat(nextCard, PileType.Draw, Owner, CardPilePosition.Random);
        CardCmd.PreviewCardPileAdd(result);
    }
}

/// <summary>
/// 金龙脑垂体（衍生牌）：2费0环，消耗。
/// 本场战斗环位上限 +1 并回复 1 点环位（升级 +1 环位回复），在抽牌堆中放入一张「巫妖之血」。
/// </summary>
public sealed class GoldDragonPituitary() : KarsusReagentCard(baseCost: 2)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SpellSlotHoverTip,
        HoverTipFactory.FromCard<LichBlood>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        GrantSlotExpansionAndRecover();
        if (CombatState == null) return;

        var nextCard = CombatState.CreateCard<LichBlood>(Owner);
        var result = await CardPileCmd.AddGeneratedCardToCombat(nextCard, PileType.Draw, Owner, CardPilePosition.Random);
        CardCmd.PreviewCardPileAdd(result);
    }
}

/// <summary>
/// 巫妖之血（衍生牌）：3费0环，消耗。
/// 本场战斗环位上限 +1 并回复 1 点环位（升级 +1 环位回复），将一张「卡尔萨斯登神术」加入手牌。
/// </summary>
public sealed class LichBlood() : KarsusReagentCard(baseCost: 3)
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        SpellSlotHoverTip,
        HoverTipFactory.FromCard<KarsussAvatar>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        GrantSlotExpansionAndRecover();
        if (CombatState == null) return;

        var nextCard = CombatState.CreateCard<KarsussAvatar>(Owner);
        var result = await CardPileCmd.AddGeneratedCardToCombat(nextCard, PileType.Hand, Owner, CardPilePosition.Bottom);
        CardCmd.PreviewCardPileAdd(result);
    }
}

/// <summary>
/// 卡尔萨斯登神术（终极衍生牌）：0费12环，保留、消耗。
/// 回复 6 点能量，环位回满，抽牌直到手牌上限，本回合攻击牌造成 3 倍伤害；回合结束时承受 9999 点不可格挡伤害。
/// </summary>
[Pool(typeof(TokenCardPool))]
public sealed class KarsussAvatar : CustomCardModel
{
    public KarsussAvatar()
        : base(baseCost: 0, type: CardType.Skill, rarity: CardRarity.Token, target: TargetType.Self)
    {
        CustomResources<SpellSlotResource>.SetCanonicalCost(this, 12);
    }

    public override CardPoolModel VisualCardPool => ModelDb.CardPool<WildSorcererCardPool>();
    public override bool CanBeGeneratedInCombat => false;

    public override string CustomPortraitPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigCardImagePath();
    public override string PortraitPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();
    public override string BetaPortraitPath => $"beta/{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Retain,
        CardKeyword.Exhaust
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Energy", 6m),
        new DynamicVar("Upgraded", 0m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.title"),
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.description")),
        HoverTipFactory.FromPower<KarsusDivinityPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PlayerCmd.GainEnergy(DynamicVars["Energy"].BaseValue, Owner);

        if (CustomResources<SpellSlotResource>.TryGet(Owner.PlayerCombatState, out var slots))
        {
            var missing = slots.EffectiveMaxSlots - slots.Amount;
            if (missing > 0)
            {
                slots.ModifyAmount(missing);
            }
        }

        if (IsUpgraded && Owner.PlayerCombatState != null)
        {
            foreach (var card in Owner.PlayerCombatState.AllCards.ToList())
            {
                if (card != this && card.IsUpgradable)
                {
                    CardCmd.Upgrade(card, CardPreviewStyle.None);
                }
            }
        }

        var hand = Owner.PlayerCombatState?.Hand;
        if (hand != null)
        {
            var toDraw = CardPile.MaxCardsInHand - hand.Cards.Count;
            if (toDraw > 0)
            {
                await CardPileCmd.Draw(choiceContext, toDraw, Owner);
            }
        }

        await PowerCmd.Apply<KarsusDivinityPower>(
            choiceContext,
            Owner.Creature,
            1m,
            Owner.Creature,
            this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Upgraded"].UpgradeValueBy(1m);
    }
}
