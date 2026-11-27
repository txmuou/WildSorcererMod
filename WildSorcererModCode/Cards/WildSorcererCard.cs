using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using WildSorcererMod.WildSorcererModCode.Character;
using WildSorcererMod.WildSorcererModCode.Extensions;
using WildSorcererMod.WildSorcererModCode.Powers;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Cards;

[Pool(typeof(WildSorcererCardPool))]
public abstract class WildSorcererCard : CustomCardModel
{
    protected WildSorcererCard(
        int cost,
        CardType type,
        CardRarity rarity,
        TargetType target,
        int spellSlotCost = -1,
        bool spellSlotCostsX = false)
        : base(cost, type, rarity, target)
    {
        if (spellSlotCostsX)
        {
            CustomResources<SpellSlotResource>.SetXCost(this);
        }
        else if (spellSlotCost >= 0)
        {
            CustomResources<SpellSlotResource>.SetCanonicalCost(this, spellSlotCost);
        }
    }

    public CustomResourceCost<SpellSlotResource>? SpellSlotCost =>
        CustomResources<SpellSlotResource>.Cost(this);

    /// <summary>
    /// 若为 true，则该卡牌造成的攻击伤害不会触发「受击减少 3 点魅惑」（用于所有附带魅惑效果的攻击牌）。
    /// </summary>
    public virtual bool ExemptFromCharmAttackLoss => false;

    /// <summary>
    /// 激活一个专注法术效果：
    /// 1. 移除角色身上已有的旧专注能力（自动返还其占用的环位上限并清除旧专注护盾）；
    /// 2. 施加新的专注能力（默认持续 3 回合），并按本次消耗的环位扣除对应环位上限；
    /// 3. 给予 1 层「专注护盾」。
    /// </summary>
    protected async Task<TPower?> ActivateConcentrationAsync<TPower>(
        PlayerChoiceContext choiceContext,
        CardPlay cardPlay,
        decimal duration = ConcentrationPower.DefaultDuration)
        where TPower : ConcentrationPower
    {
        var existingConcentrations = Owner.Creature.Powers
            .OfType<ConcentrationPower>()
            .ToList();

        foreach (var existing in existingConcentrations)
        {
            await PowerCmd.Remove(existing);
        }

        var spentSlots = CustomResources<SpellSlotResource>.AmountSpent(cardPlay);
        if (spentSlots <= 0 && SpellSlotCost != null)
        {
            spentSlots = SpellSlotCost.GetResolved();
        }

        var appliedPower = await PowerCmd.Apply<TPower>(
            choiceContext,
            Owner.Creature,
            duration,
            Owner.Creature,
            this);

        if (appliedPower != null)
        {
            appliedPower.ApplySpellSlotReservation(spentSlots);
            await PowerCmd.Apply<ConcentrationShieldPower>(
                choiceContext,
                Owner.Creature,
                1m,
                Owner.Creature,
                this);
        }

        return appliedPower;
    }

    public override string CustomPortraitPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigCardImagePath();
    public override string PortraitPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();
    public override string BetaPortraitPath => $"beta/{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();
}
