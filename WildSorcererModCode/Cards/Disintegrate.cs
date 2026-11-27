using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 解离术（稀有攻击）：2费 + 5环位。
/// 移除目标所有格挡值，造成 45(56) 点伤害；斩杀时移除本场战斗的金币奖励。
/// </summary>
public sealed class Disintegrate() : WildSorcererCard(
    cost: 2,
    type: CardType.Attack,
    rarity: CardRarity.Rare,
    target: TargetType.AnyEnemy,
    spellSlotCost: 5)
{
    internal static CombatRoom? SuppressedGoldRoom { get; private set; }

    internal static void ClearSuppressedGoldRoom(AbstractRoom room)
    {
        if (ReferenceEquals(SuppressedGoldRoom, room))
        {
            SuppressedGoldRoom = null;
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(45m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.Static(StaticHoverTip.Fatal)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target == null || !target.IsAlive) return;

        if (target.Block > 0)
        {
            await CreatureCmd.LoseBlock(choiceContext, target, target.Block, Owner.Creature);
        }

        if (!target.IsAlive) return;

        var canTriggerFatal = target.Powers.All(p => p.ShouldOwnerDeathTriggerFatal());

        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (canTriggerFatal && attack.Results.SelectMany(x => x).Any(r => r.WasTargetKilled))
        {
            if (Owner.RunState.CurrentRoom is CombatRoom combatRoom)
            {
                SuppressedGoldRoom = combatRoom;
                Traverse.Create(combatRoom).Property("GoldProportion").SetValue(0f);
                MainFile.Logger.Info("[Disintegrate] Fatal triggered: suppressed combat gold reward.");
            }
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(11m);
    }
}

/// <summary>
/// 当本场战斗因「解离术」斩杀而被剥夺金币奖励时，在 RewardsSet.GenerateRewardsFor 中直接移除 GoldReward。
/// </summary>
[HarmonyPatch(typeof(RewardsSet), "GenerateRewardsFor")]
internal static class DisintegrateRemoveGoldRewardPatch
{
    [HarmonyPostfix]
    private static void StripGoldReward(AbstractRoom room, List<Reward> __result)
    {
        var suppressedRoom = Disintegrate.SuppressedGoldRoom;
        if (suppressedRoom == null || !ReferenceEquals(room, suppressedRoom)) return;

        var removed = __result.RemoveAll(r => r is GoldReward);
        Disintegrate.ClearSuppressedGoldRoom(room);
        MainFile.Logger.Info($"[Disintegrate] Removed {removed} GoldReward(s) from combat rewards.");
    }
}
