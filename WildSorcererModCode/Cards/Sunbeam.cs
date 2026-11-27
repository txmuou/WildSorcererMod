using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 阳炎射线（稀有攻击）：0费 + 2环位。
/// 对所有敌人造成 8(11) 点伤害，给予 1 层虚弱。
/// 在你的下个回合开始时将此卡返回你的手牌（等同于原版流星锤 Bolas）。
/// </summary>
public sealed class Sunbeam() : WildSorcererCard(
    cost: 0,
    type: CardType.Attack,
    rarity: CardRarity.Rare,
    target: TargetType.AllEnemies,
    spellSlotCost: 2)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new DynamicVar("Weak", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null) return;

        if (CombatState.HittableEnemies.Count > 0)
        {
            await CommonActions.CardAttack(this, cardPlay, vfx: "vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }

        var weak = DynamicVars["Weak"].BaseValue;
        foreach (var enemy in CombatState.HittableEnemies.Where(e => e.IsAlive).ToList())
        {
            if (!enemy.IsAlive) continue;
            await PowerCmd.Apply<WeakPower>(choiceContext, enemy, weak, Owner.Creature, this);
        }
    }

    public override async Task BeforeHandDraw(
        Player player,
        PlayerChoiceContext choiceContext,
        ICombatState combatState)
    {
        if (player != Owner) return;

        var playedLastTurn = CombatManager.Instance.History.CardPlaysFinished.Any(
            e => e.HappenedLastPlayerTurn(Owner) && e.CardPlay.Card == this);
        if (playedLastTurn && Pile?.Type != PileType.Hand)
        {
            await CardPileCmd.Add(this, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
