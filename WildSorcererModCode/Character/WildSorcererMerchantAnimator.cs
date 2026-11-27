using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using WildSorcererMod.WildSorcererModCode.Extensions;

namespace WildSorcererMod.WildSorcererModCode.Character;

/// <summary>
/// 商店房间狂野术士立绘替换器：
/// 在 NMerchantRoom.AfterRoomIsLoaded() 生成各玩家角色模型后，将狂野术士的占位战士 Spine 模型
/// 替换为居脚底对齐的狂野术士立绘（支持普通商店、闪电商店与多人联机后排自动变暗）。
/// </summary>
[HarmonyPatch(typeof(NMerchantRoom), "AfterRoomIsLoaded")]
internal static class WildSorcererMerchantAnimator
{
    private const string SpriteNodeName = "WildSorcererMerchantSprite";

    // 与 WildSorcererAnimator 保持一致的靴底中心锚点，并按原版商店人物比例放大至 1.35 倍
    private const float MerchantScale = 1.35f;
    private static readonly Vector2 BaseFootPos = new(16.4f * MerchantScale, 0f);
    private static Texture2D? _merchantTex;

    private static Texture2D? MerchantTex =>
        _merchantTex ??= ResourceLoader.Load<Texture2D>("wild_sorcerer_model.png".CharacterUiPath());

    [HarmonyPostfix]
    private static void OnAfterRoomIsLoaded(
        List<Player> ____players,
        List<NMerchantCharacter> ____playerVisuals)
    {
        if (____players == null || ____playerVisuals == null) return;

        var tex = MerchantTex;
        if (tex == null) return;

        var count = Math.Min(____players.Count, ____playerVisuals.Count);
        for (var i = 0; i < count; i++)
        {
            if (____players[i]?.Character is not WildSorcerer) continue;

            var visual = ____playerVisuals[i];
            if (visual == null || !GodotObject.IsInstanceValid(visual)) continue;
            if (visual.GetNodeOrNull<Sprite2D>(SpriteNodeName) != null) continue;

            // 隐藏占位战士 SpineSprite（保留节点在树中以免 NMerchantCharacter._Ready/PlayAnimation 报错）
            foreach (var child in visual.GetChildren())
            {
                if (child is Node2D n2d
                    && n2d.Name != SpriteNodeName
                    && (n2d.GetClass() == "SpineSprite" || n2d is Sprite2D))
                {
                    n2d.Visible = false;
                }
            }

            var baseScale = new Vector2(MerchantScale, MerchantScale);
            var sprite = new Sprite2D
            {
                Name = SpriteNodeName,
                Texture = tex,
                Position = BaseFootPos,
                Offset = new Vector2(-16.4f, -tex.GetHeight() * 0.5f),
                Scale = baseScale
            };
            visual.AddChild(sprite);

            var breathTween = sprite.CreateTween().SetLoops();
            breathTween.TweenProperty(sprite, "scale", new Vector2(MerchantScale * 0.992f, MerchantScale * 1.018f), 1.15)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.InOut);
            breathTween.TweenProperty(sprite, "scale", baseScale, 1.15)
                .SetTrans(Tween.TransitionType.Sine)
                .SetEase(Tween.EaseType.InOut);

            MainFile.Logger.Info($"[WildSorcererMerchant] Replaced merchant visual for player index {i}");
        }
    }
}
