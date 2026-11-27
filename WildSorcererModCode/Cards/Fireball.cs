using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 火球术（稀有攻击）：3费 + 3环位，对所有敌人造成 6 点伤害 6 次（升级后 8 点伤害 6 次）。
/// </summary>
public sealed class Fireball() : WildSorcererCard(
    cost: 3,
    type: CardType.Attack,
    rarity: CardRarity.Rare,
    target: TargetType.AllEnemies,
    spellSlotCost: 3)
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new DynamicVar("Hits", 6m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CommonActions.CardAttack(
                this,
                cardPlay,
                hitCount: DynamicVars["Hits"].IntValue,
                vfx: "vfx/vfx_heavy_blunt")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
