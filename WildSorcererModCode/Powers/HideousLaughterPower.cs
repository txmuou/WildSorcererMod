using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 狂笑（敌人端负面状态，与施法者的塔莎狂笑术专注绑定）：
/// - 处于狂笑期间无法行动（意图显示为睡眠图标）。
/// - 受到任何生命值损失时解除狂笑（不再豁免魅惑攻击牌）。
/// - 解除狂笑时不会眩晕，而是立即恢复进入狂笑前的意图。
/// </summary>
public sealed class HideousLaughterPower : WildSorcererPower
{
    internal const string LaughMoveId = "WILDSORCERER_HIDEOUS_LAUGHTER_MOVE";
    private const string SuggestionMovePrefix = "WILDSORCERER_SUGGESTION_";
    private const string LaughAudioFileName = "奶龙捧腹大笑.wav";

    private sealed class LaughterMoveState(
        string stateId,
        Func<IReadOnlyList<Creature>, Task> onPerform,
        params AbstractIntent[] intents) : MoveState(stateId, onPerform, intents)
    {
        public override bool ShouldAppearInLogs => false;
    }

    private static AudioStreamPlayer? _laughAudioPlayer;
    private static AudioStreamWav? _cachedLaughStream;

    private HideousLaughterConcentrationPower? _boundConcentration;
    private MoveState? _savedOriginalMove;
    private MoveState? _laughMove;
    private bool _performedLaughThisTurn;

    internal bool IsCleaningUp { get; private set; }

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    internal async Task EnterLaughterAsync(HideousLaughterConcentrationPower concentration)
    {
        _boundConcentration = concentration;

        var monster = Owner.Monster;
        var stateMachine = monster?.MoveStateMachine;
        var currentMove = monster?.NextMove;
        if (monster == null || stateMachine == null || currentMove == null || !Owner.IsAlive) return;

        // 若目标此前被「暗示术」临时改过招式，解包还原最原始的招式作为恢复目标
        if (currentMove.StateId.StartsWith(SuggestionMovePrefix, StringComparison.Ordinal)
            && currentMove.FollowUpState is MoveState unwrapped)
        {
            _savedOriginalMove = unwrapped;
        }
        else if (currentMove.StateId != LaughMoveId)
        {
            _savedOriginalMove = currentMove;
        }

        if (_savedOriginalMove == null || !stateMachine.States.ContainsKey(_savedOriginalMove.StateId))
        {
            _savedOriginalMove =
                stateMachine.StateLog.LastOrDefault(s =>
                    s is MoveState m && m.StateId != LaughMoveId && stateMachine.States.ContainsKey(m.StateId)) as MoveState
                ?? stateMachine.States.Values.OfType<MoveState>().FirstOrDefault(m => m.StateId != LaughMoveId);
        }

        _performedLaughThisTurn = false;
        var laughMove = new LaughterMoveState(
            LaughMoveId,
            _ =>
            {
                _performedLaughThisTurn = true;
                return Task.CompletedTask;
            },
            new SleepIntent())
        {
            FollowUpStateId = LaughMoveId
        };
        laughMove.FollowUpState = laughMove;
        stateMachine.States[LaughMoveId] = laughMove;
        _laughMove = laughMove;

        monster.SetMoveImmediate(laughMove, forceTransition: true);
        await RefreshEnemyIntentUiAsync(Owner);
        StartLaughAudioLoop();
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == CombatSide.Player)
        {
            _performedLaughThisTurn = false;
        }
        return Task.CompletedTask;
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (IsCleaningUp || target != Owner || !Owner.IsAlive)
        {
            return;
        }

        // 任何实际造成生命值损失（未被格挡的伤害 > 0）都会惊醒目标（不再豁免魅惑攻击牌）
        if (result.UnblockedDamage <= 0)
        {
            return;
        }

        IsCleaningUp = true;
        Flash();
        await PowerCmd.Remove(this);
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        IsCleaningUp = true;
        await base.AfterRemoved(oldOwner);

        var stateMachine = oldOwner.Monster?.MoveStateMachine;
        var restoreMove = (_savedOriginalMove != null && stateMachine != null && stateMachine.States.ContainsKey(_savedOriginalMove.StateId))
            ? _savedOriginalMove
            : stateMachine?.States.Values.OfType<MoveState>().FirstOrDefault(m => m.StateId != LaughMoveId);

        if (_laughMove != null && restoreMove != null)
        {
            _laughMove.FollowUpState = restoreMove;
        }

        if (oldOwner.IsAlive
            && oldOwner.CombatState != null
            && CombatManager.Instance.IsInProgress
            && restoreMove != null
            && oldOwner.Monster != null)
        {
            if (_performedLaughThisTurn
                && oldOwner.CombatState.CurrentSide == CombatSide.Enemy
                && _laughMove != null)
            {
                // 若敌方回合该敌人已跳过行动后玩家才被打断专注，让下回合开始的 RollMove 自然切回原招式
            }
            else
            {
                oldOwner.Monster.SetMoveImmediate(restoreMove, forceTransition: true);
                await RefreshEnemyIntentUiAsync(oldOwner);
            }
        }

        if (_boundConcentration != null
            && !_boundConcentration.IsCleaningUp
            && _boundConcentration.Owner is { IsAlive: true } playerOwner
            && playerOwner.Powers.Contains(_boundConcentration))
        {
            await PowerCmd.Remove(_boundConcentration);
        }

        if (!HasAnyOtherActiveLaughter(oldOwner.CombatState, this))
        {
            StopLaughAudioLoop();
        }
    }

    public override Task AfterDeath(
        PlayerChoiceContext choiceContext,
        Creature creature,
        CardModel? cardSource,
        bool wasRemovalPrevented,
        float deathAnimLength)
    {
        if (creature == Owner && !HasAnyOtherActiveLaughter(creature.CombatState, this))
        {
            StopLaughAudioLoop();
        }
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        StopLaughAudioLoop();
        return Task.CompletedTask;
    }

    private static bool HasAnyOtherActiveLaughter(ICombatState? combatState, HideousLaughterPower current)
    {
        if (combatState == null || !CombatManager.Instance.IsInProgress) return false;
        return combatState.Enemies.Any(e =>
            e.IsAlive && e.Powers.OfType<HideousLaughterPower>().Any(p => p != current && !p.IsCleaningUp));
    }

    private static void StartLaughAudioLoop()
    {
        try
        {
            if (_laughAudioPlayer != null && GodotObject.IsInstanceValid(_laughAudioPlayer))
            {
                if (!_laughAudioPlayer.Playing)
                {
                    _laughAudioPlayer.Play();
                }
                return;
            }

            var stream = LoadLaughAudioStream();
            if (stream == null) return;

            var parent = (Node?)NCombatRoom.Instance ?? (Engine.GetMainLoop() as SceneTree)?.Root;
            if (parent == null) return;

            var player = new AudioStreamPlayer
            {
                Stream = stream,
                Bus = AudioServer.GetBusIndex("SFX") >= 0 ? "SFX" : "Master"
            };
            parent.AddChild(player);
            player.Play();
            _laughAudioPlayer = player;
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[HideousLaughter] Failed to play {LaughAudioFileName}: {ex.Message}");
        }
    }

    internal static void StopLaughAudioLoop()
    {
        try
        {
            if (_laughAudioPlayer != null && GodotObject.IsInstanceValid(_laughAudioPlayer))
            {
                _laughAudioPlayer.Stop();
                _laughAudioPlayer.QueueFree();
            }
        }
        catch
        {
            // 忽略节点已销毁时的异常
        }
        finally
        {
            _laughAudioPlayer = null;
        }
    }

    private static AudioStreamWav? LoadLaughAudioStream()
    {
        if (_cachedLaughStream != null) return _cachedLaughStream;

        var modDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty;
        string[] candidates =
        [
            Path.Combine(modDir, LaughAudioFileName),
            Path.Combine(AppContext.BaseDirectory, "mods", "WildSorcererMod", LaughAudioFileName),
            Path.Combine(@"E:\Antigravity\WildSorcererMod", LaughAudioFileName)
        ];

        var filePath = candidates.FirstOrDefault(File.Exists);
        if (filePath == null)
        {
            MainFile.Logger.Warn($"[HideousLaughter] Audio file not found: {LaughAudioFileName}");
            return null;
        }

        var bytes = File.ReadAllBytes(filePath);
        var wav = AudioStreamWav.LoadFromBuffer(bytes);
        if (wav == null)
        {
            MainFile.Logger.Warn($"[HideousLaughter] Failed to decode WAV: {filePath}");
            return null;
        }

        wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        var bytesPerFrame = Math.Max(1, (wav.Stereo ? 2 : 1) * (wav.Format == AudioStreamWav.FormatEnum.Format16Bits ? 2 : 1));
        if (wav.Data is { Length: > 0 })
        {
            wav.LoopBegin = 0;
            wav.LoopEnd = wav.Data.Length / bytesPerFrame;
        }

        _cachedLaughStream = wav;
        return wav;
    }

    private static async Task RefreshEnemyIntentUiAsync(Creature enemy)
    {
        var combatState = enemy.CombatState;
        var creatureNode = NCombatRoom.Instance?.GetCreatureNode(enemy);
        if (creatureNode != null && combatState != null)
        {
            await creatureNode.UpdateIntent(combatState.Allies);
        }
    }
}
