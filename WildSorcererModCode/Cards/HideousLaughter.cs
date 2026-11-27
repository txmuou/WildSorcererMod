using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using WildSorcererMod.WildSorcererModCode.Keywords;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 塔莎狂笑术（稀有技能 / 专注，消耗）：3(2)费 + 1环位，指向单个敌人。
/// 给予目标「狂笑」（与专注绑定，持续 3 回合）：
/// 目标无法行动（显示睡眠意图）；受到任何生命值损失或玩家失去专注时，立刻恢复进入狂笑前的意图（不眩晕）。
/// </summary>
public sealed class HideousLaughter() : WildSorcererCard(
    cost: 3,
    type: CardType.Skill,
    rarity: CardRarity.Rare,
    target: TargetType.AnyEnemy,
    spellSlotCost: 1)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        WildSorcererKeywords.Concentration,
        CardKeyword.Exhaust
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<HideousLaughterPower>(),
        HoverTipFactory.FromPower<HideousLaughterConcentrationPower>(),
        HoverTipFactory.FromPower<ConcentrationShieldPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target == null || !target.IsAlive) return;

        var concPower = await ActivateConcentrationAsync<HideousLaughterConcentrationPower>(
            choiceContext,
            cardPlay,
            ConcentrationPower.DefaultDuration);

        if (concPower == null) return;

        var laughPower = await PowerCmd.Apply<HideousLaughterPower>(
            choiceContext,
            target,
            ConcentrationPower.DefaultDuration,
            Owner.Creature,
            this);

        if (laughPower == null || laughPower.Owner != target || !target.Powers.Contains(laughPower))
        {
            // 若被人工制品等免疫抵消，立即释放专注与环位占用
            await PowerCmd.Remove(concPower);
            return;
        }

        concPower.BindTarget(target, laughPower);
        await laughPower.EnterLaughterAsync(concPower);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
