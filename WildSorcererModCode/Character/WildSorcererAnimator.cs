using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using WildSorcererMod.WildSorcererModCode.Extensions;

namespace WildSorcererMod.WildSorcererModCode.Character;

/// <summary>
/// 狂野术士战斗立绘与多阶段平滑动作控制器：
/// - 脚底锚点（Y = 0）驱动呼吸、蓄力下蹲、前倾突进与受击后仰，确保双脚贴地不悬空；
/// - 双 Sprite2D 跨帧透明叠化（Cross-Dissolve），消除硬切突兀感；
/// - 攻击牌：后仰蓄力 -> 叠化切换投掷体态并向前突进 -> 发射真实飞向目标敌人的火球弹道 -> 缓冲回位；
/// - 技能 / 能力牌：聚魔微蹲 -> 法杖紫芒渐显并轻盈上浮 -> 缓落收魔叠化回待机；
/// - 死亡：HP 归零立即切换战败倒地立绘。
/// </summary>
internal static class WildSorcererAnimator
{
    // 各立绘脚部中心对齐偏移（基于像素级靴底重心测算，使切换时身体重心 0 位移跳变）
    private static readonly Vector2 BaseFootPos = new(16.4f, 0f);
    private static readonly Vector2 IdleOffset = new(-16.4f, -153f);
    private static readonly Vector2 AttackBodyOffset = new(9.6f, -148f);
    private static readonly Vector2 CastOffset = new(-28.4f, -153f);

    private sealed class AnimState
    {
        public required Sprite2D MainSprite;
        public required Sprite2D OverlaySprite;
        public Tween? ActionTween;
        public Tween? BreathTween;
        public Creature? PendingTarget;
        public ulong LastTickMs;
        public string LastTrigger = string.Empty;
        public bool IsDead;
    }

    private static readonly Dictionary<ulong, AnimState> States = [];

    private static Texture2D? _idleTex;
    private static Texture2D? _attackBodyTex;
    private static Texture2D? _fireballVfxTex;
    private static Texture2D? _castTex;
    private static Texture2D? _deadTex;

    private static Texture2D? IdleTex =>
        _idleTex ??= ResourceLoader.Load<Texture2D>("wild_sorcerer_model.png".CharacterUiPath());

    private static Texture2D? AttackBodyTex =>
        _attackBodyTex ??= ResourceLoader.Load<Texture2D>("wild_sorcerer_attack_body.png".CharacterUiPath());

    private static Texture2D? FireballVfxTex =>
        _fireballVfxTex ??= ResourceLoader.Load<Texture2D>("wild_sorcerer_fireball_vfx.png".CharacterUiPath());

    private static Texture2D? CastTex =>
        _castTex ??= ResourceLoader.Load<Texture2D>("wild_sorcerer_cast.png".CharacterUiPath());

    private static Texture2D? DeadTex =>
        _deadTex ??= ResourceLoader.Load<Texture2D>("wild_sorcerer_dead.png".CharacterUiPath());

    internal static void SetPendingTarget(NCreature creatureNode, Creature? target)
    {
        var state = EnsureRig(creatureNode);
        if (state != null)
        {
            state.PendingTarget = target;
        }
    }

    internal static void EnsureInitialized(NCreature creatureNode)
    {
        EnsureRig(creatureNode);
    }

    private static AnimState? EnsureRig(NCreature creatureNode)
    {
        var sprite = creatureNode.Visuals?.GetNodeOrNull<Sprite2D>("Visuals");
        if (sprite == null || !GodotObject.IsInstanceValid(sprite)) return null;

        var id = sprite.GetInstanceId();
        if (States.TryGetValue(id, out var existing) && GodotObject.IsInstanceValid(existing.OverlaySprite))
        {
            return existing;
        }

        // 将主立绘原点移至靴底地面 (14.2, 0)，通过 Offset 保持画面位置完全一致
        sprite.Position = BaseFootPos;
        sprite.Offset = IdleOffset;
        sprite.RotationDegrees = 0f;
        sprite.Scale = Vector2.One;

        var overlay = sprite.GetNodeOrNull<Sprite2D>("ActionOverlay");
        if (overlay == null)
        {
            overlay = new Sprite2D
            {
                Name = "ActionOverlay",
                Position = Vector2.Zero,
                Offset = IdleOffset,
                Modulate = new Color(1f, 1f, 1f, 0f),
                Visible = false
            };
            sprite.AddChild(overlay);
        }

        var state = new AnimState
        {
            MainSprite = sprite,
            OverlaySprite = overlay
        };
        States[id] = state;
        StartIdleBreathing(state);
        return state;
    }

    private static void StopTweens(AnimState state)
    {
        if (state.ActionTween != null && GodotObject.IsInstanceValid(state.ActionTween))
        {
            state.ActionTween.Kill();
            state.ActionTween = null;
        }

        if (state.BreathTween != null && GodotObject.IsInstanceValid(state.BreathTween))
        {
            state.BreathTween.Kill();
            state.BreathTween = null;
        }
    }

    private static void StartIdleBreathing(AnimState state)
    {
        if (state.IsDead || !GodotObject.IsInstanceValid(state.MainSprite)) return;

        if (state.BreathTween != null && GodotObject.IsInstanceValid(state.BreathTween))
        {
            state.BreathTween.Kill();
        }

        var sprite = state.MainSprite;
        var tween = sprite.CreateTween().SetLoops();
        state.BreathTween = tween;

        tween.TweenProperty(sprite, "scale", new Vector2(0.992f, 1.018f), 1.15)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        tween.TweenProperty(sprite, "scale", Vector2.One, 1.15)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
    }

    private static void ResetToCleanIdle(AnimState state)
    {
        var sprite = state.MainSprite;
        var overlay = state.OverlaySprite;
        if (!GodotObject.IsInstanceValid(sprite)) return;

        if (IdleTex != null)
        {
            sprite.Texture = IdleTex;
        }

        sprite.Position = BaseFootPos;
        sprite.Offset = IdleOffset;
        sprite.RotationDegrees = 0f;
        sprite.Scale = Vector2.One;
        sprite.Modulate = Colors.White;
        sprite.SelfModulate = Colors.White;

        if (GodotObject.IsInstanceValid(overlay))
        {
            overlay.Modulate = new Color(1f, 1f, 1f, 0f);
            overlay.Visible = false;
        }

        StartIdleBreathing(state);
    }

    internal static void PlayTrigger(NCreature creatureNode, string trigger)
    {
        var state = EnsureRig(creatureNode);
        if (state == null) return;

        var sprite = state.MainSprite;
        var overlay = state.OverlaySprite;

        var now = Time.GetTicksMsec();
        if (trigger is "Attack" or "Cast" && state.LastTrigger == trigger && now - state.LastTickMs < 160)
        {
            return;
        }

        state.LastTrigger = trigger;
        state.LastTickMs = now;

        StopTweens(state);

        if (trigger == "Dead")
        {
            state.IsDead = true;
            overlay.Visible = false;
            overlay.Modulate = new Color(1f, 1f, 1f, 0f);

            var dead = DeadTex;
            if (dead != null)
            {
                sprite.Texture = dead;
                sprite.Offset = new Vector2(0f, -dead.GetHeight() * 0.5f);
            }
            sprite.Position = BaseFootPos;
            sprite.RotationDegrees = 0f;
            sprite.Scale = Vector2.One;
            sprite.Modulate = Colors.White;
            sprite.SelfModulate = Colors.White;
            return;
        }

        if (trigger == "Revive")
        {
            state.IsDead = false;
            ResetToCleanIdle(state);
            return;
        }

        if (state.IsDead) return;

        // 若上一次动作中途被打断，先将主层与叠化层状态规整到安全起点，保留当前姿态做自然衔接
        if (IdleTex != null)
        {
            sprite.Texture = IdleTex;
            sprite.Offset = IdleOffset;
        }
        sprite.Modulate = Colors.White;
        sprite.SelfModulate = Colors.White;
        overlay.Modulate = new Color(1f, 1f, 1f, 0f);
        overlay.Visible = false;

        switch (trigger)
        {
            case "Attack":
                PlaySmoothAttack(creatureNode, state);
                break;
            case "Cast":
                PlaySmoothCast(state);
                break;
            case "Hit":
                PlayHitReaction(state);
                break;
            default:
                ResetToCleanIdle(state);
                break;
        }
    }

    private static void PlaySmoothAttack(NCreature creatureNode, AnimState state)
    {
        var sprite = state.MainSprite;
        var overlay = state.OverlaySprite;
        var atkTex = AttackBodyTex;
        var targetCreature = ResolveAttackTarget(creatureNode, state.PendingTarget);
        state.PendingTarget = null;

        if (atkTex != null)
        {
            overlay.Texture = atkTex;
            overlay.Offset = AttackBodyOffset;
            overlay.Modulate = new Color(1f, 1f, 1f, 0f);
            overlay.Visible = true;
        }

        var tween = sprite.CreateTween();
        state.ActionTween = tween;

        // 阶段 1（前摇蓄力 0.11s）：重心后撤微蹲、后仰蓄势
        tween.TweenProperty(sprite, "position", BaseFootPos + new Vector2(-18f, 0f), 0.11)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(sprite, "rotation_degrees", -6.0f, 0.11)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(sprite, "scale", new Vector2(1.06f, 0.93f), 0.11)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.Out);

        // 阶段 2（跨帧叠化挥臂突进 0.10s + 发射火球弹道）：平滑过渡至投掷体态并向前冲出
        tween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(sprite))
            {
                SpawnFireballProjectile(creatureNode, sprite, targetCreature);
            }
        }));

        tween.TweenProperty(sprite, "position", BaseFootPos + new Vector2(36f, 0f), 0.10)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(sprite, "rotation_degrees", 4.5f, 0.10)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(sprite, "scale", new Vector2(1.07f, 0.97f), 0.10)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        if (atkTex != null)
        {
            tween.Parallel().TweenProperty(overlay, "modulate:a", 1.0f, 0.09)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.InOut);
            tween.Parallel().TweenProperty(sprite, "self_modulate:a", 0.0f, 0.09)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.InOut);
        }

        // 阶段 3（投掷卸力缓冲 0.13s）：从最远点自然微收稳住重心
        tween.TweenProperty(sprite, "position", BaseFootPos + new Vector2(24f, 0f), 0.13)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(sprite, "rotation_degrees", 2.0f, 0.13)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(sprite, "scale", Vector2.One, 0.13)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.Out);

        // 阶段 4（平滑收势叠化回待机 0.20s）：柔顺滑回原位并渐隐回待机立绘
        tween.TweenProperty(sprite, "position", BaseFootPos, 0.20)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(sprite, "rotation_degrees", 0f, 0.20)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(sprite, "scale", new Vector2(1.02f, 0.985f), 0.12)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.Out);
        if (atkTex != null)
        {
            tween.Parallel().TweenProperty(sprite, "self_modulate:a", 1.0f, 0.18)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.InOut);
            tween.Parallel().TweenProperty(overlay, "modulate:a", 0.0f, 0.18)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.InOut);
        }

        tween.TweenProperty(sprite, "scale", Vector2.One, 0.08)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);

        tween.TweenCallback(Callable.From(() => ResetToCleanIdle(state)));
    }

    private static void PlaySmoothCast(AnimState state)
    {
        var sprite = state.MainSprite;
        var overlay = state.OverlaySprite;
        var castTex = CastTex;

        if (castTex != null)
        {
            overlay.Texture = castTex;
            overlay.Offset = CastOffset;
            overlay.Modulate = new Color(1f, 1f, 1f, 0f);
            overlay.Visible = true;
        }

        var tween = sprite.CreateTween();
        state.ActionTween = tween;

        // 阶段 1（聚魔前摇 + 法杖紫芒渐显 0.13s）：微蹲蓄魔，左手火焰平滑敛入法杖奥术光环
        tween.TweenProperty(sprite, "scale", new Vector2(1.045f, 0.945f), 0.13)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(sprite, "rotation_degrees", 1.8f, 0.13)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.Out);
        if (castTex != null)
        {
            tween.Parallel().TweenProperty(overlay, "modulate:a", 1.0f, 0.13)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.InOut);
            tween.Parallel().TweenProperty(sprite, "self_modulate:a", 0.0f, 0.13)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.InOut);
        }

        // 阶段 2（扬杖轻盈浮空 0.22s）：奥术气流托举上浮，伴随柔和魔力微光
        tween.TweenProperty(sprite, "position", BaseFootPos + new Vector2(0f, -15f), 0.22)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(sprite, "rotation_degrees", -3.0f, 0.22)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(sprite, "scale", new Vector2(0.97f, 1.04f), 0.22)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        if (castTex != null)
        {
            tween.Parallel().TweenProperty(overlay, "modulate", new Color(1.12f, 1.04f, 1.18f, 1f), 0.22)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.Out);
        }

        // 阶段 3（缓落收杖叠化回待机 0.22s）：轻盈落回地面并渐隐收起施法光环
        tween.TweenProperty(sprite, "position", BaseFootPos, 0.22)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(sprite, "rotation_degrees", 0f, 0.22)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(sprite, "scale", new Vector2(1.025f, 0.98f), 0.14)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.Out);
        if (castTex != null)
        {
            tween.Parallel().TweenProperty(sprite, "self_modulate:a", 1.0f, 0.20)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.InOut);
            tween.Parallel().TweenProperty(overlay, "modulate", new Color(1f, 1f, 1f, 0f), 0.20)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.InOut);
        }

        tween.TweenProperty(sprite, "scale", Vector2.One, 0.08)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);

        tween.TweenCallback(Callable.From(() => ResetToCleanIdle(state)));
    }

    private static void PlayHitReaction(AnimState state)
    {
        var sprite = state.MainSprite;
        var tween = sprite.CreateTween();
        state.ActionTween = tween;

        sprite.Modulate = new Color(1.38f, 0.72f, 0.72f, 1f);
        tween.TweenProperty(sprite, "position", BaseFootPos + new Vector2(-18f, 0f), 0.07)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(sprite, "rotation_degrees", -5.5f, 0.07)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(sprite, "scale", new Vector2(1.06f, 0.94f), 0.07)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);

        tween.TweenProperty(sprite, "position", BaseFootPos, 0.16)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(sprite, "rotation_degrees", 0f, 0.16)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(sprite, "scale", Vector2.One, 0.16)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(sprite, "modulate", Colors.White, 0.16);

        tween.TweenCallback(Callable.From(() => ResetToCleanIdle(state)));
    }

    private static Creature? ResolveAttackTarget(NCreature attackerNode, Creature? explicitTarget)
    {
        if (explicitTarget is { IsAlive: true }) return explicitTarget;
        var combatState = attackerNode.Entity?.CombatState;
        return combatState?.HittableEnemies.FirstOrDefault(e => e.IsAlive);
    }

    private static void SpawnFireballProjectile(NCreature attackerNode, Sprite2D mainSprite, Creature? targetCreature)
    {
        var tex = FireballVfxTex;
        var room = NCombatRoom.Instance;
        if (tex == null || room == null || !GodotObject.IsInstanceValid(room)) return;

        var container = (Node?)room.CombatVfxContainer ?? room;
        var startGlobal = mainSprite.GlobalPosition + new Vector2(142f, -172f);

        Vector2 endGlobal;
        var targetNode = targetCreature != null ? room.GetCreatureNode(targetCreature) : null;
        if (targetNode?.Visuals != null && GodotObject.IsInstanceValid(targetNode.Visuals))
        {
            endGlobal = targetNode.Visuals.GlobalPosition + new Vector2(0f, -130f);
        }
        else
        {
            endGlobal = startGlobal + new Vector2(680f, -10f);
        }

        var dir = endGlobal - startGlobal;
        var angle = dir.LengthSquared() > 1f ? dir.Angle() : 0f;

        var fireball = new Sprite2D
        {
            Texture = tex,
            GlobalPosition = startGlobal,
            Rotation = angle,
            Scale = new Vector2(0.42f, 0.42f),
            Modulate = new Color(1.1f, 1.05f, 1f, 0.95f),
            ZIndex = 20
        };
        container.AddChild(fireball);

        var vfxTween = fireball.CreateTween();
        vfxTween.TweenProperty(fireball, "global_position", endGlobal, 0.21)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.In);
        vfxTween.Parallel().TweenProperty(fireball, "scale", new Vector2(1.02f, 1.02f), 0.21)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);

        // 命中瞬间膨胀消散缓冲，绝不生硬消失
        vfxTween.TweenProperty(fireball, "scale", new Vector2(1.42f, 1.42f), 0.09)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.Out);
        vfxTween.Parallel().TweenProperty(fireball, "modulate", new Color(1.4f, 1.15f, 0.85f, 0f), 0.09)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.Out);

        vfxTween.TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(fireball))
            {
                fireball.QueueFree();
            }
        }));
    }
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature._Ready))]
internal static class WildSorcererCreatureReadyPatch
{
    [HarmonyPostfix]
    private static void OnCreatureReady(NCreature __instance)
    {
        if (__instance.Entity?.Player?.Character is not WildSorcerer) return;
        WildSorcererAnimator.EnsureInitialized(__instance);
    }
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature.SetAnimationTrigger))]
internal static class WildSorcererCreatureAnimTriggerPatch
{
    [HarmonyPostfix]
    private static void OnSetAnimationTrigger(NCreature __instance, string trigger)
    {
        if (__instance.Entity?.Player?.Character is not WildSorcerer) return;
        WildSorcererAnimator.PlayTrigger(__instance, trigger);
    }
}

[HarmonyPatch(typeof(CardModel), nameof(CardModel.OnEnqueuePlayVfx))]
internal static class WildSorcererCardPlayAnimPatch
{
    [HarmonyPostfix]
    private static void OnEnqueuePlayVfx(CardModel __instance, Creature? target)
    {
        if (__instance.Owner?.Character is not WildSorcerer) return;
        var creatureNode = NCombatRoom.Instance?.GetCreatureNode(__instance.Owner.Creature);
        if (creatureNode == null) return;

        if (__instance.Type == CardType.Attack)
        {
            WildSorcererAnimator.SetPendingTarget(creatureNode, target);
            creatureNode.SetAnimationTrigger("Attack");
        }
        else
        {
            creatureNode.SetAnimationTrigger("Cast");
        }
    }
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature.StartDeathAnim))]
internal static class WildSorcererDeathAnimPatch
{
    [HarmonyPostfix]
    private static void OnStartDeathAnim(NCreature __instance)
    {
        if (__instance.Entity?.Player?.Character is not WildSorcerer) return;
        WildSorcererAnimator.PlayTrigger(__instance, "Dead");
    }
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature.StartReviveAnim))]
internal static class WildSorcererReviveAnimPatch
{
    [HarmonyPostfix]
    private static void OnStartReviveAnim(NCreature __instance)
    {
        if (__instance.Entity?.Player?.Character is not WildSorcerer) return;
        WildSorcererAnimator.PlayTrigger(__instance, "Revive");
    }
}

[HarmonyPatch(typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen.SelectCharacter))]
internal static class WildSorcererCharSelectBgPatch
{
    private static Texture2D? _selectBgTex;

    [HarmonyPostfix]
    private static void OnSelectCharacter(
        NCharacterSelectButton charSelectButton,
        Control? ____bgContainer)
    {
        if (charSelectButton.IsRandom || charSelectButton.IsLocked) return;
        if (charSelectButton.Character is not WildSorcerer || ____bgContainer == null) return;

        _selectBgTex ??= ResourceLoader.Load<Texture2D>(
            WildSorcerer.CharacterSelectBgAsset.CharacterUiPath());
        if (_selectBgTex == null) return;

        foreach (var child in ____bgContainer.GetChildren())
        {
            ____bgContainer.RemoveChild(child);
            child.QueueFree();
        }

        var bgRect = new TextureRect
        {
            Name = "WILDSORCERER_bg",
            Texture = _selectBgTex,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        bgRect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        ____bgContainer.AddChild(bgRect);
    }
}
