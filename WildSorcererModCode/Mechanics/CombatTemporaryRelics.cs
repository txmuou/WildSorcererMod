using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace WildSorcererMod.WildSorcererModCode.Mechanics;

/// <summary>
/// 狂野魔法浪涌「挖掘」：管理仅在本场战斗生效、战斗结束自动移除的临时遗物。
/// 通过 AddRelicInternal / RemoveRelicInternal 直接挂载与卸载，不消耗本局 RelicGrabBag 遗物池。
/// </summary>
public static class CombatTemporaryRelics
{
    private static readonly List<(Player Player, RelicModel Relic)> ActiveTempRelics = [];

    /// <summary>
    /// 经逐项审计的原版共享战斗遗物白名单（共 42 项）：
    /// 已排除：
    /// 1. 生命上限/回血/复活相关遗物（梨、芒果、华夫饼、血瓶、带骨肉、蜥蜴尾巴等）
    /// 2. 战斗开始/第 1 回合一次性遗物（锚、准备背包、赤牛、弹珠袋、金刚杵、古茶具、赌博筹码等）
    /// 3. 固定第 X 回合触发遗物（船夹板、船舵、闪亮口红、烛台、吊灯、历石等）
    /// 4. 拾起时生效遗物（战纹涂料、磨刀石、老硬币、多利之镜、药水腰带等）
    /// 5. 战斗外生效遗物（小邮箱、壶铃、铲子、会员卡、祈祷轮、白兽雕像等）
    /// 6. 其他角色专属遗物池遗物
    /// 7. 获得卡牌触发遗物（招财异鱼、三色蛋、五轮书等）
    /// 8. 涅奥及先古之民遗物
    /// 9. 所有事件遗物
    /// </summary>
    private static IReadOnlyList<RelicModel> GetAllowedCombatRelics() =>
    [
        ModelDb.Relic<ArtOfWar>(),
        ModelDb.Relic<BeatingRemnant>(),
        ModelDb.Relic<BeltBuckle>(),
        ModelDb.Relic<BurningSticks>(),
        ModelDb.Relic<CentennialPuzzle>(),
        ModelDb.Relic<ChemicalX>(),
        ModelDb.Relic<CloakClasp>(),
        ModelDb.Relic<GamePiece>(),
        ModelDb.Relic<GremlinHorn>(),
        ModelDb.Relic<HappyFlower>(),
        ModelDb.Relic<IceCream>(),
        ModelDb.Relic<IntimidatingHelmet>(),
        ModelDb.Relic<JossPaper>(),
        ModelDb.Relic<Kunai>(),
        ModelDb.Relic<Kusarigama>(),
        ModelDb.Relic<LetterOpener>(),
        ModelDb.Relic<MercuryHourglass>(),
        ModelDb.Relic<MiniatureCannon>(),
        ModelDb.Relic<MummifiedHand>(),
        ModelDb.Relic<MysticLighter>(),
        ModelDb.Relic<Nunchaku>(),
        ModelDb.Relic<Orichalcum>(),
        ModelDb.Relic<OrnamentalFan>(),
        ModelDb.Relic<ParryingShield>(),
        ModelDb.Relic<PenNib>(),
        ModelDb.Relic<Pendulum>(),
        ModelDb.Relic<Permafrost>(),
        ModelDb.Relic<Pocketwatch>(),
        ModelDb.Relic<RainbowRing>(),
        ModelDb.Relic<RazorTooth>(),
        ModelDb.Relic<ReptileTrinket>(),
        ModelDb.Relic<RippleBasin>(),
        ModelDb.Relic<ScreamingFlagon>(),
        ModelDb.Relic<Shuriken>(),
        ModelDb.Relic<StrikeDummy>(),
        ModelDb.Relic<SturdyClamp>(),
        ModelDb.Relic<TheAbacus>(),
        ModelDb.Relic<TungstenRod>(),
        ModelDb.Relic<TuningFork>(),
        ModelDb.Relic<UnceasingTop>(),
        ModelDb.Relic<UnsettlingLamp>(),
        ModelDb.Relic<Vambrace>()
    ];

    public static async Task<RelicModel?> ExcavateAsync(Player player)
    {
        var candidates = GetAllowedCombatRelics()
            .Where(r => player.GetRelicById(r.Id) == null)
            .ToList();

        if (candidates.Count == 0)
        {
            return null;
        }

        var rng = player.RunState.Rng.CombatCardGeneration;
        var canonical = candidates[rng.NextInt(candidates.Count)];
        var mutableRelic = canonical.ToMutable();

        player.AddRelicInternal(mutableRelic);
        ActiveTempRelics.Add((player, mutableRelic));

        if (LocalContext.IsMe(player))
        {
            NRun.Instance?.GlobalUi?.RelicInventory?.AnimateRelic(mutableRelic);
        }

        mutableRelic.Flash();
        await mutableRelic.AfterObtained();

        MainFile.Logger.Info($"[WildMagicSurge:Excavate] Granted temporary combat relic: {mutableRelic.Id}");
        return mutableRelic;
    }

    public static async Task CleanupAllAsync()
    {
        if (ActiveTempRelics.Count == 0) return;

        var snapshot = ActiveTempRelics.ToList();
        ActiveTempRelics.Clear();

        foreach (var (player, relic) in snapshot)
        {
            try
            {
                if (player.Relics.Contains(relic))
                {
                    player.RemoveRelicInternal(relic);
                    await relic.AfterRemoved();
                    MainFile.Logger.Info($"[WildMagicSurge:Excavate] Removed temporary combat relic: {relic.Id}");
                }
            }
            catch (Exception ex)
            {
                MainFile.Logger.Error($"[WildMagicSurge:Excavate] Error removing temp relic {relic.Id}: {ex}");
            }
        }
    }

    public static void CleanupSyncFallback()
    {
        if (ActiveTempRelics.Count == 0) return;

        var snapshot = ActiveTempRelics.ToList();
        ActiveTempRelics.Clear();

        foreach (var (player, relic) in snapshot)
        {
            try
            {
                if (player.Relics.Contains(relic))
                {
                    player.RemoveRelicInternal(relic);
                    _ = relic.AfterRemoved();
                }
            }
            catch (Exception ex)
            {
                MainFile.Logger.Error($"[WildMagicSurge:Excavate] Fallback error removing temp relic {relic.Id}: {ex}");
            }
        }
    }
}

/// <summary>
/// 战斗结束时卸载所有通过「挖掘」获得的临时遗物。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCombatEnd))]
internal static class CombatTemporaryRelicsAfterCombatEndPatch
{
    [HarmonyPostfix]
    private static void Postfix(ref Task __result)
    {
        __result = AwaitAndCleanupAsync(__result);
    }

    private static async Task AwaitAndCleanupAsync(Task original)
    {
        try
        {
            await original;
        }
        finally
        {
            await CombatTemporaryRelics.CleanupAllAsync();
        }
    }
}

/// <summary>
/// 进入任意新房间前兜底清理（防止非正常退出战斗时残留临时遗物）。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeRoomEntered))]
internal static class CombatTemporaryRelicsBeforeRoomEnteredPatch
{
    [HarmonyPostfix]
    private static void Postfix(IRunState runState, AbstractRoom room, ref Task __result)
    {
        __result = AwaitAndCleanupAsync(__result);
    }

    private static async Task AwaitAndCleanupAsync(Task original)
    {
        await CombatTemporaryRelics.CleanupAllAsync();
        await original;
    }
}
