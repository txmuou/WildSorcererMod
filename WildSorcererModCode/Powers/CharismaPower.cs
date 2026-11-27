using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 魅力（Charisma）：
/// 类似一次性力量/敏捷，作用于下一张具有伤害或格挡效果且消耗环位的法术。
/// - 若该法术同时具有伤害与格挡（如雷鸣波），两者均获得加成；
/// - 若该法术具有多段伤害（如火球术、魔法飞弹），每一段均获得加成；
/// - 该法术结算完毕后消耗全部魅力。
/// </summary>
public sealed class CharismaPower : WildSorcererPower
{
    private readonly HashSet<CardModel> _consumedCards = [];

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>
    /// 判断卡牌是否为「法术」（所有消耗环位的卡牌，含 X 环位及被减费至 0 环位的法术）。
    /// </summary>
    public static bool IsSpellSlotCard(CardModel? card)
    {
        if (card == null) return false;
        var cost = CustomResources<SpellSlotResource>.Cost(card);
        return cost != null && (cost.CostsX || cost.Canonical > 0 || cost.Base > 0);
    }

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (Amount > 0
            && dealer == Owner
            && !props.HasFlag(ValueProp.Unpowered)
            && IsSpellSlotCard(cardSource))
        {
            return Amount;
        }

        return 0m;
    }

    public override decimal ModifyBlockAdditive(
        Creature target,
        decimal block,
        ValueProp props,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (Amount > 0
            && target == Owner
            && !props.HasFlag(ValueProp.Unpowered)
            && IsSpellSlotCard(cardSource))
        {
            return Amount;
        }

        return 0m;
    }

    public override Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (Amount > 0
            && dealer == Owner
            && !props.HasFlag(ValueProp.Unpowered)
            && cardSource != null
            && IsSpellSlotCard(cardSource))
        {
            _consumedCards.Add(cardSource);
        }

        return Task.CompletedTask;
    }

    public override Task AfterBlockGained(
        Creature creature,
        decimal amount,
        ValueProp props,
        CardModel? cardSource)
    {
        if (Amount > 0
            && creature == Owner
            && !props.HasFlag(ValueProp.Unpowered)
            && cardSource != null
            && IsSpellSlotCard(cardSource))
        {
            _consumedCards.Add(cardSource);
        }

        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_consumedCards.Remove(cardPlay.Card) && Amount > 0)
        {
            Flash();
            await PowerCmd.Remove(this);
        }
    }
}
