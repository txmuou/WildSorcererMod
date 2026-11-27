using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 暗示术（罕见技能）：1费 + 1环位。
/// 给予 13(18) 点魅惑，并从目标怪物的安全常规招式中随机抽取一个替代当前意图（下回合恢复原定意图）。
/// 若目标没有可安全替换的其他意图，则不改变意图。
/// </summary>
public sealed class Suggestion() : WildSorcererCard(
    cost: 1,
    type: CardType.Skill,
    rarity: CardRarity.Uncommon,
    target: TargetType.AnyEnemy,
    spellSlotCost: 1)
{
    private const string TempMovePrefix = "WILDSORCERER_SUGGESTION_";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Charm", 13m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CharmPower>()
    ];

    private static bool IsSafeMove(MoveState move)
    {
        if (string.IsNullOrEmpty(move.StateId)) return false;
        if (move.StateId == MonsterModel.stunnedMoveId) return false;
        if (move.StateId == HideousLaughterPower.LaughMoveId) return false;
        if (move.StateId.StartsWith(TempMovePrefix, StringComparison.Ordinal)) return false;
        if (move.Intents == null || move.Intents.Count == 0) return false;

        foreach (var intent in move.Intents)
        {
            if (intent is EscapeIntent
                or SummonIntent
                or StunIntent
                or SleepIntent
                or HiddenIntent
                or DeathBlowIntent
                or UnknownIntent)
            {
                return false;
            }
        }

        return true;
    }

    internal static async Task<bool> TryRandomizeIntentAsync(Creature target, Player owner)
    {
        var monster = target.Monster;
        var stateMachine = monster?.MoveStateMachine;
        var currentMove = monster?.NextMove;
        if (monster == null || stateMachine == null || currentMove == null || !target.IsAlive) return false;

        // 若目标当前已被眩晕/即将逃跑/处于特殊意图，保持安全不强行篡改
        if (currentMove.Intents.Any(i => i is StunIntent or EscapeIntent or SleepIntent or DeathBlowIntent))
        {
            return false;
        }

        // 记录最原始的下一回合恢复目标（防止连续两次施放暗示术覆盖原定招式）
        var originalMove = currentMove.StateId.StartsWith(TempMovePrefix, StringComparison.Ordinal)
            ? currentMove.FollowUpState as MoveState ?? currentMove
            : currentMove;

        if (!stateMachine.States.ContainsKey(originalMove.StateId))
        {
            return false;
        }

        var currentUnderlyingId = currentMove.StateId.StartsWith(TempMovePrefix, StringComparison.Ordinal)
            ? currentMove.StateId[TempMovePrefix.Length..]
            : currentMove.StateId;

        // 优先从 RandomBranchState（常规循环随机池）里收集安全招式，避开一次性/特殊线性节点
        var candidates = new List<MoveState>();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var branch in stateMachine.States.Values.OfType<RandomBranchState>())
        {
            foreach (var sw in branch.States)
            {
                if (string.IsNullOrEmpty(sw.stateId)) continue;
                if (!stateMachine.States.TryGetValue(sw.stateId, out var state)) continue;
                if (state is not MoveState move) continue;
                if (move.StateId == currentUnderlyingId) continue;
                if (!IsSafeMove(move)) continue;

                if (seenIds.Add(move.StateId))
                {
                    candidates.Add(move);
                }
            }
        }

        // 若怪物没有 RandomBranchState（如固定循环怪），回退到全状态机中的安全招式
        if (candidates.Count == 0)
        {
            foreach (var move in stateMachine.States.Values.OfType<MoveState>())
            {
                if (move.StateId == currentUnderlyingId) continue;
                if (!IsSafeMove(move)) continue;

                if (seenIds.Add(move.StateId))
                {
                    candidates.Add(move);
                }
            }
        }

        // 没有可替换的安全意图时，不改变意图
        if (candidates.Count == 0) return false;

        var chosenMove = candidates[owner.RunState.Rng.CombatCardGeneration.NextInt(candidates.Count)];

        var tempMove = new MoveState(
            $"{TempMovePrefix}{chosenMove.StateId}",
            targets => chosenMove.PerformMove(targets),
            chosenMove.Intents.ToArray())
        {
            FollowUpState = originalMove,
            FollowUpStateId = originalMove.StateId
        };

        monster.SetMoveImmediate(tempMove, forceTransition: true);

        var combatState = target.CombatState;
        var creatureNode = NCombatRoom.Instance?.GetCreatureNode(target);
        if (creatureNode != null && combatState != null)
        {
            await creatureNode.UpdateIntent(combatState.Allies);
        }

        return true;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var target = cardPlay.Target;
        if (target == null || !target.IsAlive) return;

        await CharmPower.ApplyCharmAsync(
            choiceContext,
            target,
            DynamicVars["Charm"].BaseValue,
            Owner.Creature,
            this);

        if (target.IsAlive)
        {
            await TryRandomizeIntentAsync(target, Owner);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Charm"].UpgradeValueBy(5m);
    }
}
