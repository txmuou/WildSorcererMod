using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 混乱箭（基础攻击）：1费 + 1环位。
/// 先判定目标意图：若为攻击给予 1(2) 层虚弱，否则给予 1(2) 层易伤；随后造成 8(9) 点伤害。
/// 欧洛巴斯的远古牙齿会将其蜕变为「灾厄洪流」。
/// </summary>
public sealed class ChaosRay() : WildSorcererCard(
    cost: 1,
    type: CardType.Attack,
    rarity: CardRarity.Basic,
    target: TargetType.AnyEnemy,
    spellSlotCost: 1), ITranscendenceCard
{
    public CardModel GetTranscendenceTransformedCard() => ModelDb.Card<CalamityTorrent>();

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new DynamicVar("Debuff", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target == null || !target.IsAlive) return;

        var isAttacking = target.Monster?.NextMove?.Intents.Any(i => i is AttackIntent) == true;
        var debuffAmount = DynamicVars["Debuff"].BaseValue;

        if (isAttacking)
        {
            await PowerCmd.Apply<WeakPower>(choiceContext, target, debuffAmount, Owner.Creature, this);
        }
        else
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, target, debuffAmount, Owner.Creature, this);
        }

        if (target.IsAlive)
        {
            await CommonActions.CardAttack(this, cardPlay, vfx: "vfx/vfx_attack_slash")
                .Execute(choiceContext);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Debuff"].UpgradeValueBy(1m);
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}
