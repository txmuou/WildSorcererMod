using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using WildSorcererMod.WildSorcererModCode.Extensions;

namespace WildSorcererMod.WildSorcererModCode.Character;

/// <summary>
/// 狂野术士篝火休息处待机立绘与命运之骰（D20）动态把玩控制器：
/// - 替换占位的战士 Spine 模型，使狂野术士端坐在篝火树干上（默认朝右下，适配左上角 1 号位及 1~4 号多人席位）；
/// - 在掌心上方悬浮并每隔数秒轻抛旋转初始遗物「命运之骰（D20）」，随机切换 1~20 点数；
/// - 掷出 20（大成功）时紫金微光轻闪一下，掷出 1（大失败）时泛起微弱红光并轻微一颤；
/// - 完整兼容原版多人座位镜像 FlipX()（自动保持 D20 数字正向不反写）、受击抖动 Shake()、气泡与熄火变暗 HideFlameGlow()。
/// </summary>
internal static class WildSorcererRestSiteAnimator
{
    private const string RootNodeName = "WildSorcererRestRoot";
    private const string BodyNodeName = "BodySprite";
    private const string DiceRigNodeName = "DiceRig";
    private const string DiceAuraNodeName = "DiceAura";
    private const string DiceVisualNodeName = "DiceVisual";
    private const string DiceFaceNodeName = "DiceFace";
    private const string DiceNumberNodeName = "DiceNumber";

    // 基于 wild_sorcerer_rest.png (约 583x680) 底部中心锚点测算的掌心上方悬浮坐标
    private static readonly Vector2 PalmDiceOffset = new(228f, -387f);
    private const float TargetDiceWidth = 100f;

    private static readonly Color NormalAuraColor = new(0.85f, 0.45f, 1f, 0.24f);
    private static readonly Color NormalNumberColor = new("f7e38c");
    private static readonly Color CritSuccessNumberColor = new("ffe970");
    private static readonly Color CritFailNumberColor = new("ff8080");

    private static Texture2D? _restTex;
    private static Texture2D? _diceBlankTex;

    private static Texture2D? RestTex =>
        _restTex ??= ResourceLoader.Load<Texture2D>("wild_sorcerer_rest.png".CharacterUiPath());

    private static Texture2D? DiceBlankTex =>
        _diceBlankTex ??= ResourceLoader.Load<Texture2D>("dice_of_fate_blank.png".CharacterUiPath())
                          ?? ResourceLoader.Load<Texture2D>("dice_of_fate.png".BigRelicImagePath());

    internal static void SetupRestCharacter(NRestSiteCharacter node)
    {
        if (node.Player?.Character is not WildSorcerer) return;

        var restTex = RestTex;
        if (restTex == null) return;

        // 隐藏占位战士 SpineSprite 与其他直接 Sprite2D 子节点，保留 ControlRoot / Hitbox / 气泡等原生节点
        foreach (var child in node.GetChildren())
        {
            if (child is Node2D n2d
                && n2d.Name != RootNodeName
                && (n2d.GetClass() == "SpineSprite" || n2d is Sprite2D))
            {
                n2d.Visible = false;
            }
        }

        if (node.GetNodeOrNull<Sprite2D>(RootNodeName) != null) return;

        var controlRoot = node.GetNodeOrNull<Control>("ControlRoot");
        var rootOffset = controlRoot?.Position ?? Vector2.Zero;
        var hitbox = node.Hitbox;
        var centerX = hitbox != null ? rootOffset.X + hitbox.Position.X + hitbox.Size.X * 0.5f : 0f;
        var bottomY = hitbox != null ? rootOffset.Y + hitbox.Position.Y + hitbox.Size.Y : 0f;
        var targetHeight = hitbox != null && hitbox.Size.Y > 80f ? hitbox.Size.Y : 683f;
        var baseScale = Mathf.Clamp((targetHeight * 1.05f) / restTex.GetHeight(), 0.50f, 3.00f);

        // 作为 NRestSiteCharacter 的直接 Sprite2D 子节点，原版 FlipX() 会自动镜像其 Position.X 与 Scale.X
        var restRoot = new Sprite2D
        {
            Name = RootNodeName,
            Position = new Vector2(centerX - 18f, bottomY - 40f),
            Scale = new Vector2(baseScale, baseScale)
        };
        node.AddChild(restRoot);

        var body = new Sprite2D
        {
            Name = BodyNodeName,
            Texture = restTex,
            Position = Vector2.Zero,
            Offset = new Vector2(0f, -restTex.GetHeight() * 0.5f)
        };
        restRoot.AddChild(body);

        var breathTween = body.CreateTween().SetLoops();
        breathTween.TweenProperty(body, "scale", new Vector2(0.993f, 1.015f), 1.35)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);
        breathTween.TweenProperty(body, "scale", Vector2.One, 1.35)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.InOut);

        var diceTex = DiceBlankTex;
        if (diceTex != null)
        {
            var diceScale = TargetDiceWidth / Math.Max(1, diceTex.GetWidth());

            var diceRig = new Node2D
            {
                Name = DiceRigNodeName,
                Position = PalmDiceOffset
            };
            restRoot.AddChild(diceRig);

            var aura = new Sprite2D
            {
                Name = DiceAuraNodeName,
                Texture = diceTex,
                Position = Vector2.Zero,
                Scale = new Vector2(diceScale * 1.24f, diceScale * 1.24f),
                Modulate = NormalAuraColor
            };
            diceRig.AddChild(aura);

            var diceVisual = new Node2D
            {
                Name = DiceVisualNodeName,
                Position = Vector2.Zero
            };
            diceRig.AddChild(diceVisual);

            var diceFace = new Sprite2D
            {
                Name = DiceFaceNodeName,
                Texture = diceTex,
                Scale = new Vector2(diceScale, diceScale)
            };
            diceVisual.AddChild(diceFace);

            var diceNumber = new Label
            {
                Name = DiceNumberNodeName,
                Text = "20",
                Position = new Vector2(-50f, -32f),
                Size = new Vector2(100f, 80f),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            diceNumber.AddThemeFontSizeOverride("font_size", 32);
            diceNumber.AddThemeColorOverride("font_color", NormalNumberColor);
            diceNumber.AddThemeColorOverride("font_outline_color", new Color(0.16f, 0.05f, 0.28f, 0.92f));
            diceNumber.AddThemeConstantOverride("outline_size", 5);
            diceVisual.AddChild(diceNumber);

            ScheduleNextDiceCycle(diceRig, aura, diceVisual, diceNumber, diceScale, currentRoll: 20);
        }

        var seatIdx = Traverse.Create(node).Field("_characterIndex").GetValue<int>();
        MainFile.Logger.Info($"[WildSorcererRestSite] Initialized seat={seatIdx}, hitbox={hitbox?.Position}/{hitbox?.Size}, scale={baseScale:F2}");
    }

    private static void ScheduleNextDiceCycle(
        Node2D diceRig,
        Sprite2D aura,
        Node2D diceVisual,
        Label diceNumber,
        float diceScale,
        int currentRoll)
    {
        if (!GodotObject.IsInstanceValid(diceRig)
            || !GodotObject.IsInstanceValid(aura)
            || !GodotObject.IsInstanceValid(diceVisual)
            || !GodotObject.IsInstanceValid(diceNumber))
        {
            return;
        }

        var normalAuraScale = new Vector2(diceScale * 1.24f, diceScale * 1.24f);
        var tween = diceRig.CreateTween();

        // 阶段 1：轻柔悬浮摆动（约 2.6 ~ 3.4 秒）
        var halfFloat = 0.65 + Random.Shared.NextDouble() * 0.20;
        tween.TweenProperty(diceVisual, "position:y", -12f, halfFloat)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(diceVisual, "rotation_degrees", 8f, halfFloat)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(aura, "position:y", -12f, halfFloat)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(aura, "modulate:a", 0.34f, halfFloat)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);

        tween.TweenProperty(diceVisual, "position:y", 5f, halfFloat)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(diceVisual, "rotation_degrees", -8f, halfFloat)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(aura, "position:y", 5f, halfFloat)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(aura, "modulate:a", 0.22f, halfFloat)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);

        tween.TweenProperty(diceVisual, "position:y", -10f, halfFloat)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(diceVisual, "rotation_degrees", 6f, halfFloat)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(aura, "position:y", -10f, halfFloat)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(aura, "modulate:a", 0.32f, halfFloat)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);

        // 阶段 2：轻抛蓄力与上抛翻滚换数
        tween.TweenProperty(diceVisual, "position:y", 7f, 0.09)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(diceVisual, "rotation_degrees", 0f, 0.09)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(aura, "position:y", 7f, 0.09)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);

        tween.TweenProperty(diceVisual, "position:y", -37f, 0.21)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(diceVisual, "rotation_degrees", 360f, 0.26)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(diceVisual, "scale", new Vector2(1.06f, 1.06f), 0.14)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.Parallel().TweenProperty(aura, "position:y", -37f, 0.21)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);

        var nextRoll = Random.Shared.Next(1, 21);
        if (nextRoll == currentRoll)
        {
            nextRoll = (currentRoll % 20) + 1;
        }

        tween.TweenCallback(Callable.From(() =>
        {
            if (!GodotObject.IsInstanceValid(diceVisual)
                || !GodotObject.IsInstanceValid(diceNumber)
                || !GodotObject.IsInstanceValid(aura))
            {
                return;
            }

            diceVisual.RotationDegrees = 0f;
            diceNumber.Text = nextRoll.ToString();

            if (nextRoll == 20)
            {
                // 大成功彩蛋：数字亮金 + 紫金光晕微微轻闪一下
                diceNumber.AddThemeColorOverride("font_color", CritSuccessNumberColor);
                var flash = aura.CreateTween();
                flash.TweenProperty(aura, "modulate", new Color(1.0f, 0.86f, 0.42f, 0.54f), 0.14)
                    .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
                flash.Parallel().TweenProperty(aura, "scale", normalAuraScale * 1.16f, 0.14)
                    .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
                flash.TweenProperty(aura, "modulate", NormalAuraColor, 0.34)
                    .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
                flash.Parallel().TweenProperty(aura, "scale", normalAuraScale, 0.34)
                    .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            }
            else if (nextRoll == 1)
            {
                // 大失败彩蛋：数字淡红 + 极轻微闪红一颤
                diceNumber.AddThemeColorOverride("font_color", CritFailNumberColor);
                var flash = aura.CreateTween();
                flash.TweenProperty(aura, "modulate", new Color(0.95f, 0.36f, 0.42f, 0.44f), 0.12)
                    .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
                flash.TweenProperty(aura, "modulate", NormalAuraColor, 0.30)
                    .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);

                var wobble = diceVisual.CreateTween();
                wobble.TweenProperty(diceVisual, "position:x", 6f, 0.06);
                wobble.TweenProperty(diceVisual, "position:x", -6f, 0.06);
                wobble.TweenProperty(diceVisual, "position:x", 0f, 0.06);
            }
            else
            {
                diceNumber.AddThemeColorOverride("font_color", NormalNumberColor);
            }
        }));

        // 缓落回掌心上方
        tween.TweenProperty(diceVisual, "position:y", 0f, 0.24)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(diceVisual, "scale", Vector2.One, 0.24)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        tween.Parallel().TweenProperty(aura, "position:y", 0f, 0.24)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);

        tween.TweenCallback(Callable.From(() =>
            ScheduleNextDiceCycle(diceRig, aura, diceVisual, diceNumber, diceScale, nextRoll)));
    }

    internal static void OnFlipX(NRestSiteCharacter node)
    {
        if (node.Player?.Character is not WildSorcerer) return;

        var diceRig = node.GetNodeOrNull<Node2D>($"{RootNodeName}/{DiceRigNodeName}");
        if (diceRig != null && GodotObject.IsInstanceValid(diceRig))
        {
            // 抵消父节点 FlipX 的水平镜像，确保 D20 骰面上的数字（1~20）在右侧树干座位上始终正向可读
            diceRig.Scale = new Vector2(-diceRig.Scale.X, diceRig.Scale.Y);
        }
    }

    internal static void OnHideFlameGlow(NRestSiteCharacter node)
    {
        if (node.Player?.Character is not WildSorcerer) return;

        var restRoot = node.GetNodeOrNull<Sprite2D>(RootNodeName);
        if (restRoot == null || !GodotObject.IsInstanceValid(restRoot)) return;

        var dimTween = restRoot.CreateTween();
        dimTween.TweenProperty(restRoot, "modulate", new Color(0.76f, 0.78f, 0.88f, 1f), 0.45)
            .SetTrans(Tween.TransitionType.Sine)
            .SetEase(Tween.EaseType.Out);
    }
}

[HarmonyPatch(typeof(NRestSiteCharacter), nameof(NRestSiteCharacter._Ready))]
internal static class WildSorcererRestSiteReadyPatch
{
    [HarmonyPostfix]
    private static void OnReady(NRestSiteCharacter __instance)
    {
        WildSorcererRestSiteAnimator.SetupRestCharacter(__instance);
    }
}

[HarmonyPatch(typeof(NRestSiteCharacter), nameof(NRestSiteCharacter.FlipX))]
internal static class WildSorcererRestSiteFlipPatch
{
    [HarmonyPostfix]
    private static void OnFlipX(NRestSiteCharacter __instance)
    {
        WildSorcererRestSiteAnimator.OnFlipX(__instance);
    }
}

[HarmonyPatch(typeof(NRestSiteCharacter), nameof(NRestSiteCharacter.HideFlameGlow))]
internal static class WildSorcererRestSiteHideGlowPatch
{
    [HarmonyPostfix]
    private static void OnHideFlameGlow(NRestSiteCharacter __instance)
    {
        WildSorcererRestSiteAnimator.OnHideFlameGlow(__instance);
    }
}
