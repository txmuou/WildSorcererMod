using System.Reflection;
using BaseLib.Abstracts;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Powers;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Mechanics;

/// <summary>
/// 狂野魔法浪涌（Wild Magic Surge）核心触发器与加权随机效果表。
/// </summary>
public static partial class WildMagicSurge
{
    public sealed record SurgeEntry(
        string Id,
        string NameZhs,
        string NameEng,
        float Weight,
        Func<PlayerChoiceContext, ICombatState, Player, AbstractModel?, Task> Execute);

    internal static Creature? PickRandomEnemy(ICombatState combat, Player player)
    {
        var enemies = combat.HittableEnemies;
        if (enemies.Count == 0) return null;

        var index = player.RunState.Rng.CombatCardGeneration.NextInt(enemies.Count);
        return enemies[index];
    }

    private static bool IsCardAllowedForRunMode(CardModel card, Player player)
    {
        var isMultiplayer = player.RunState.Players.Count > 1;
        if (card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly && !isMultiplayer)
            return false;
        if (card.MultiplayerConstraint == CardMultiplayerConstraint.SingleplayerOnly && isMultiplayer)
            return false;
        if (!isMultiplayer && card.TargetType is TargetType.AnyAlly or TargetType.AllAllies)
            return false;

        return true;
    }

    internal static CardModel? PickRandomFromPool(CardPoolModel pool, Player player, Func<CardModel, bool>? filter = null)
    {
        var candidates = pool.AllCards
            .Where(card => IsCardAllowedForRunMode(card, player) && (filter == null || filter(card)))
            .ToList();
        if (candidates.Count == 0) return null;

        var index = player.RunState.Rng.CombatCardGeneration.NextInt(candidates.Count);
        return candidates[index];
    }

    internal static CardModel? PickRandomFromOtherCharacters(Player player, CardType? cardType = null, CardRarity? rarityFilter = null)
    {
        CardPoolModel[] otherPools =
        [
            ModelDb.CardPool<IroncladCardPool>(),
            ModelDb.CardPool<SilentCardPool>(),
            ModelDb.CardPool<DefectCardPool>(),
            ModelDb.CardPool<RegentCardPool>(),
            ModelDb.CardPool<NecrobinderCardPool>()
        ];

        var candidates = new List<CardModel>();
        foreach (var pool in otherPools)
        {
            foreach (var card in pool.AllCards)
            {
                if (!IsCardAllowedForRunMode(card, player)) continue;
                if (!card.CanBeGeneratedInCombat) continue;
                if (cardType.HasValue && card.Type != cardType.Value) continue;
                if (card.Type is CardType.Status or CardType.Curse or CardType.Quest) continue;

                if (rarityFilter.HasValue)
                {
                    if (card.Rarity != rarityFilter.Value) continue;
                }
                else if (card.Rarity is not (CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare))
                {
                    continue;
                }

                candidates.Add(card);
            }
        }

        if (candidates.Count == 0) return null;

        var index = player.RunState.Rng.CombatCardGeneration.NextInt(candidates.Count);
        return candidates[index];
    }

    /// <summary>
    /// 狂野魔法浪涌加权随机表（与设计表「狂野魔法浪涌表」完全同步，共 96 项：53 正面 / 20 负面 / 9 中立 / 14 整活）。
    /// </summary>
    private static IReadOnlyList<SurgeEntry>? _surgeTable;

    public static IReadOnlyList<SurgeEntry> SurgeTable => _surgeTable ??=
    [
        ..PositiveSurges,
        ..NegativeSurges,
        ..NeutralSurges,
        ..FunSurges
    ];

    /// <summary>
    /// 灾难加权随机表（「奇迹于你」激活后取代狂野魔法浪涌表，共 20 项，仅对敌方生效）。
    /// </summary>
    public static IReadOnlyList<SurgeEntry> CalamityTable { get; } =
    [
        new(
            "CALAMITY_WEAK",
            "虚脱：给予随机敌人 2 层虚弱",
            "Exhaustion: Apply 2 Weak to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<WeakPower>(ctx, target, 2m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_VULNERABLE",
            "破绽：给予随机敌人 2 层易伤",
            "Opening: Apply 2 Vulnerable to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<VulnerablePower>(ctx, target, 2m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_DOUBLE_DEBUFFS",
            "恶化：将随机敌人的负面效果翻倍",
            "Escalation: Double all debuffs on a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target == null || !target.IsAlive) return;

                var cardSource = source as CardModel;
                var debuffs = target.Powers
                    .Where(p => p.Type == PowerType.Debuff
                        && p.StackType == PowerStackType.Counter
                        && p.Amount != 0
                        && p is not (SlowPower or HideousLaughterPower))
                    .ToList();

                foreach (var p in debuffs)
                {
                    if (!target.IsAlive) break;
                    if (p is CharmPower charm && charm.Amount > 0)
                    {
                        await CharmPower.ApplyCharmAsync(ctx, target, charm.Amount, player.Creature, cardSource);
                    }
                    else if (target.Powers.Contains(p) && p.Amount != 0)
                    {
                        await PowerCmd.ModifyAmount(ctx, p, p.Amount, player.Creature, cardSource);
                    }
                }
            }),
        new(
            "CALAMITY_METEOR",
            "天谴：下回合开始时，所有敌人受到 30 点伤害",
            "Skyfall: At the start of your next turn, ALL enemies take 30 damage",
            1.0f,
            async (ctx, _, player, source) =>
            {
                await PowerCmd.Apply<CalamityMeteorPower>(ctx, player.Creature, 30m, player.Creature, source as CardModel);
            }),
        new(
            "CALAMITY_PAIN_LINK",
            "剧痛：随机选定 1 名敌人，本回合你每打出 1 张牌，其失去 5 点生命",
            "Agony: Mark a random enemy — whenever you play a card this turn, it loses 5 HP",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<PainSurgePower>(ctx, target, 5m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_SAP_STRENGTH",
            "脱力：所有敌人失去 2 点力量",
            "Enfeeblement: ALL enemies lose 2 Strength",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                foreach (var enemy in combat.HittableEnemies.Where(e => e.IsAlive).ToList())
                {
                    if (enemy.IsAlive)
                    {
                        await PowerCmd.Apply<StrengthPower>(ctx, enemy, -2m, player.Creature, source as CardModel);
                    }
                }
            }),
        new(
            "CALAMITY_POISON",
            "剧毒：给予随机敌人 10 层中毒",
            "Venom: Apply 10 Poison to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<PoisonPower>(ctx, target, 10m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_DOOM",
            "灾厄：给予随机敌人 30 点灾厄",
            "Impending Doom: Apply 30 Doom to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<DoomPower>(ctx, target, 30m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_STRIKE",
            "横祸：对随机敌人造成 15 点伤害",
            "Freak Accident: Deal 15 damage to a random enemy",
            1.0f,
            async (ctx, combat, player, _) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await CreatureCmd.Damage(ctx, target, 15m, ValueProp.Unpowered, player.Creature);
                }
            }),
        new(
            "CALAMITY_CHARM",
            "迷魂：给予随机敌人 20 点魅惑",
            "Infatuation: Apply 20 Charm to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await CharmPower.ApplyCharmAsync(ctx, target, 20m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_EXPOSED",
            "命门：本回合随机敌人受到的攻击牌伤害提高 50%",
            "Vital Exposed: A random enemy takes 50% more damage from Attacks this turn",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<CalamityExposedPower>(ctx, target, 50m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_SHATTER",
            "崩解：移除所有敌人的格挡与人工制品，并造成 10 点伤害",
            "Ward Shatter: Remove all Block and Artifact from ALL enemies, then deal 10 damage",
            1.0f,
            async (ctx, combat, player, _) =>
            {
                var enemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
                foreach (var enemy in enemies)
                {
                    if (!enemy.IsAlive) continue;
                    if (enemy.Block > 0)
                    {
                        await CreatureCmd.LoseBlock(ctx, enemy, enemy.Block, player.Creature);
                    }
                    if (enemy.IsAlive && enemy.HasPower<ArtifactPower>())
                    {
                        await PowerCmd.Remove<ArtifactPower>(enemy);
                    }
                }

                var aliveAfterStrip = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
                if (aliveAfterStrip.Count > 0)
                {
                    await CreatureCmd.Damage(ctx, aliveAfterStrip, 10m, ValueProp.Unpowered, player.Creature);
                }
            }),
        new(
            "CALAMITY_DEBILITATE",
            "摧残：给予随机敌人 2 层摧残",
            "Debilitate: Apply 2 Debilitate to a random enemy",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var target = PickRandomEnemy(combat, player);
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<DebilitatePower>(ctx, target, 2m, player.Creature, source as CardModel);
                }
            }),
        new(
            "CALAMITY_MIRE",
            "泥沼：给予所有敌人 1 层易伤与 1 层虚弱",
            "Quagmire: Apply 1 Vulnerable and 1 Weak to ALL enemies",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var cardSource = source as CardModel;
                foreach (var enemy in combat.HittableEnemies.Where(e => e.IsAlive).ToList())
                {
                    if (!enemy.IsAlive) continue;
                    await PowerCmd.Apply<VulnerablePower>(ctx, enemy, 1m, player.Creature, cardSource);
                    if (enemy.IsAlive)
                    {
                        await PowerCmd.Apply<WeakPower>(ctx, enemy, 1m, player.Creature, cardSource);
                    }
                }
            }),
        new(
            "CALAMITY_LIGHTNING",
            "落雷：对随机敌人造成 6 点伤害 4 次",
            "Chain Bolt: Deal 6 damage to a random enemy 4 times",
            1.0f,
            async (ctx, combat, player, _) =>
            {
                for (var i = 0; i < 4; i++)
                {
                    var target = PickRandomEnemy(combat, player);
                    if (target == null || !target.IsAlive) break;
                    await CreatureCmd.Damage(ctx, target, 6m, ValueProp.Unpowered, player.Creature);
                }
            }),
        new(
            "CALAMITY_SPELL_BANE",
            "蚀骨：本回合所有敌人受到的法术伤害提高 50%",
            "Arcane Rupture: ALL enemies take 50% more damage from Spells this turn",
            1.0f,
            async (ctx, combat, player, source) =>
            {
                var cardSource = source as CardModel;
                foreach (var enemy in combat.HittableEnemies.Where(e => e.IsAlive).ToList())
                {
                    if (enemy.IsAlive)
                    {
                        await PowerCmd.Apply<ElementalBanePower>(ctx, enemy, 50m, player.Creature, cardSource);
                    }
                }
            })
    ];

    private static bool _scrawlTriggeredThisTurn;

    private static bool CanRollEntry(SurgeEntry entry, Player player)
    {
        // 「潦草急就」与「疲惫（无法再抽牌）」双向互斥
        if (entry.Id == "SCRAWL" && player.Creature.HasPower<NoDrawPower>())
        {
            return false;
        }
        if (entry.Id == "FATIGUE" && _scrawlTriggeredThisTurn)
        {
            return false;
        }
        // 「混沌换牌」在无法抽牌时排除
        if (entry.Id == "CHAOS_EXCHANGE" && player.Creature.HasPower<NoDrawPower>())
        {
            return false;
        }

        return true;
    }

    private const string GagLaughAudioFileName = "奶龙捧腹大笑.wav";
    private static AudioStreamWav? _cachedGagLaughStream;
    private static AudioStreamPlayer? _activeOneShotLaughPlayer;
    private static readonly HashSet<CanvasItem> _combatTintedVisuals = [];

    internal static void ShowSpeechBubble(
        Creature? speaker,
        string textZhs,
        string textEng,
        VfxColor color = VfxColor.White,
        double duration = 3.6)
    {
        try
        {
            if (speaker == null) return;
            var container = NCombatRoom.Instance?.CombatVfxContainer;
            if (container == null || !GodotObject.IsInstanceValid(container)) return;

            var isZhs = LocManager.Instance.Language is "zhs" or "zht";
            var text = isZhs ? textZhs : textEng;
            var vfx = NSpeechBubbleVfx.Create(text, speaker, duration, color);
            if (vfx != null)
            {
                container.AddChild(vfx);
            }
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[WildMagicSurge] ShowSpeechBubble failed: {ex.Message}");
        }
    }

    internal static void ApplyCombatSkinTint(Creature? target, Color tintColor)
    {
        try
        {
            if (target == null) return;
            var node = NCombatRoom.Instance?.GetCreatureNode(target);
            if (node == null || !GodotObject.IsInstanceValid(node)) return;

            CanvasItem visual = (CanvasItem?)node.Visuals ?? node;
            if (!GodotObject.IsInstanceValid(visual)) return;

            _combatTintedVisuals.Add(visual);
            var tween = visual.CreateTween();
            tween.TweenProperty(visual, "modulate", tintColor, 0.25);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[WildMagicSurge] ApplyCombatSkinTint failed: {ex.Message}");
        }
    }

    internal static void PlayGagTint(Creature? target, Color tintColor, double holdSeconds = 3.2)
    {
        try
        {
            if (target == null) return;
            var node = NCombatRoom.Instance?.GetCreatureNode(target);
            if (node == null || !GodotObject.IsInstanceValid(node)) return;

            var tween = node.CreateTween();
            tween.TweenProperty(node, "modulate", tintColor, 0.25);
            tween.TweenInterval(holdSeconds);
            tween.TweenProperty(node, "modulate", Colors.White, 0.45);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[WildMagicSurge] PlayGagTint failed: {ex.Message}");
        }
    }

    internal static void PlayGagScale(Creature? target, float scaleFactor, double holdSeconds = 3.4)
    {
        try
        {
            if (target == null) return;
            var node = NCombatRoom.Instance?.GetCreatureNode(target);
            if (node == null || !GodotObject.IsInstanceValid(node)) return;

            Vector2 origScale;
            if (node.HasMeta("ws_orig_scale"))
            {
                origScale = node.GetMeta("ws_orig_scale").AsVector2();
            }
            else
            {
                origScale = node.Scale;
                node.SetMeta("ws_orig_scale", origScale);
            }

            var tween = node.CreateTween();
            tween.TweenProperty(node, "scale", origScale * scaleFactor, 0.28);
            tween.TweenInterval(holdSeconds);
            tween.TweenProperty(node, "scale", origScale, 0.4);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[WildMagicSurge] PlayGagScale failed: {ex.Message}");
        }
    }

    internal static void PlayGagSpin(Creature? target, float degrees = 360f, double duration = 1.6)
    {
        try
        {
            if (target == null) return;
            var node = NCombatRoom.Instance?.GetCreatureNode(target);
            if (node == null || !GodotObject.IsInstanceValid(node)) return;

            float origRot;
            if (node.HasMeta("ws_orig_rot"))
            {
                origRot = (float)node.GetMeta("ws_orig_rot").AsDouble();
            }
            else
            {
                origRot = node.RotationDegrees;
                node.SetMeta("ws_orig_rot", origRot);
            }

            var tween = node.CreateTween();
            tween.TweenProperty(node, "rotation_degrees", origRot + degrees, duration);
            tween.TweenProperty(node, "rotation_degrees", origRot, 0.0);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[WildMagicSurge] PlayGagSpin failed: {ex.Message}");
        }
    }

    internal static void PlayGagRainbow(IEnumerable<Creature> targets, double totalSeconds = 3.0)
    {
        try
        {
            Color[] colors = [Colors.Cyan, Colors.Magenta, Colors.Yellow, Colors.Lime, Colors.Orange];
            var stepDuration = Math.Max(0.05, totalSeconds / colors.Length);

            foreach (var target in targets)
            {
                var node = NCombatRoom.Instance?.GetCreatureNode(target);
                if (node == null || !GodotObject.IsInstanceValid(node)) continue;

                var tween = node.CreateTween();
                foreach (var color in colors)
                {
                    tween.TweenProperty(node, "modulate", color, stepDuration);
                }
                tween.TweenProperty(node, "modulate", Colors.White, 0.25);
            }
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[WildMagicSurge] PlayGagRainbow failed: {ex.Message}");
        }
    }

    internal static void PlayOneShotLaughSfx()
    {
        try
        {
            if (_activeOneShotLaughPlayer != null && GodotObject.IsInstanceValid(_activeOneShotLaughPlayer))
            {
                _activeOneShotLaughPlayer.Stop();
                _activeOneShotLaughPlayer.QueueFree();
                _activeOneShotLaughPlayer = null;
            }

            var stream = LoadOneShotLaughAudioStream();
            var parent = (Node?)NCombatRoom.Instance ?? (Engine.GetMainLoop() as SceneTree)?.Root;
            if (stream == null || parent == null || !GodotObject.IsInstanceValid(parent))
            {
                SfxCmd.Play("event:/sfx/enemy/enemy_attacks/cultists/cultists_buff_calcified");
                return;
            }

            var player = new AudioStreamPlayer
            {
                Stream = stream,
                Bus = AudioServer.GetBusIndex("SFX") >= 0 ? "SFX" : "Master",
                VolumeDb = -8f
            };
            _activeOneShotLaughPlayer = player;
            player.Finished += () =>
            {
                if (_activeOneShotLaughPlayer == player)
                {
                    _activeOneShotLaughPlayer = null;
                }
                if (GodotObject.IsInstanceValid(player))
                {
                    player.QueueFree();
                }
            };
            parent.AddChild(player);
            player.Play();

            var safetySeconds = Math.Max(15.0, stream.GetLength() + 2.0);
            var timer = player.GetTree()?.CreateTimer(safetySeconds);
            if (timer != null)
            {
                timer.Timeout += () =>
                {
                    if (_activeOneShotLaughPlayer == player)
                    {
                        _activeOneShotLaughPlayer = null;
                    }
                    if (GodotObject.IsInstanceValid(player))
                    {
                        player.QueueFree();
                    }
                };
            }
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"[WildMagicSurge] PlayOneShotLaughSfx failed: {ex.Message}");
            try
            {
                SfxCmd.Play("event:/sfx/enemy/enemy_attacks/cultists/cultists_buff_calcified");
            }
            catch
            {
                // 忽略回退音效失败
            }
        }
    }

    private static AudioStreamWav? LoadOneShotLaughAudioStream()
    {
        if (_cachedGagLaughStream != null) return _cachedGagLaughStream;

        var modDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty;
        string[] candidates =
        [
            Path.Combine(modDir, GagLaughAudioFileName),
            Path.Combine(AppContext.BaseDirectory, "mods", "WildSorcererMod", GagLaughAudioFileName),
            Path.Combine(@"E:\Antigravity\WildSorcererMod", GagLaughAudioFileName)
        ];

        var filePath = candidates.FirstOrDefault(File.Exists);
        if (filePath == null)
        {
            MainFile.Logger.Warn($"[WildMagicSurge] Audio file not found: {GagLaughAudioFileName}");
            return null;
        }

        var bytes = File.ReadAllBytes(filePath);
        var wav = AudioStreamWav.LoadFromBuffer(bytes);
        if (wav == null)
        {
            MainFile.Logger.Warn($"[WildMagicSurge] Failed to decode WAV: {filePath}");
            return null;
        }

        wav.LoopMode = AudioStreamWav.LoopModeEnum.Disabled;
        _cachedGagLaughStream = wav;
        return wav;
    }

    public static SurgeEntry RollRandomEntry(Player player)
    {
        return RollFromTable(SurgeTable, player, filterBySurgeRules: true);
    }

    public static SurgeEntry RollRandomPositiveEntry(Player player)
    {
        return RollFromTable(PositiveSurges, player, filterBySurgeRules: true);
    }

    public static SurgeEntry RollRandomCalamityEntry(Player player)
    {
        return RollFromTable(CalamityTable, player, filterBySurgeRules: false);
    }

    private static SurgeEntry RollFromTable(IReadOnlyList<SurgeEntry> table, Player player, bool filterBySurgeRules)
    {
        var totalWeight = 0f;
        foreach (var entry in table)
        {
            if (entry.Weight > 0f && (!filterBySurgeRules || CanRollEntry(entry, player)))
            {
                totalWeight += entry.Weight;
            }
        }

        if (totalWeight <= 0f)
        {
            return table[player.RunState.Rng.CombatCardGeneration.NextInt(table.Count)];
        }

        var roll = player.RunState.Rng.CombatCardGeneration.NextFloat(totalWeight);
        var acc = 0f;
        foreach (var entry in table)
        {
            if (entry.Weight <= 0f || (filterBySurgeRules && !CanRollEntry(entry, player))) continue;
            acc += entry.Weight;
            if (roll < acc) return entry;
        }

        return table[^1];
    }

    private sealed record PendingSurge(
        Player Player,
        int BonusRerolls,
        AbstractModel? Source,
        bool ForceCalamity = false,
        bool PositiveOnly = false);

    private static readonly Queue<PendingSurge> _pendingSurges = new();
    private static int _activeCardSeriesDepth;
    private static bool _isFlushing;

    /// <summary>
    /// 本回合已触发狂野魔法浪涌的次数（供「法术轰击」等卡牌判断）。
    /// </summary>
    public static int SurgesTriggeredThisTurn { get; private set; }

    /// <summary>
    /// 回合开始时重置本回合狂野触发计数，并自愈清理可能残留的异常卡死状态。
    /// </summary>
    public static void ResetTurnState()
    {
        SurgesTriggeredThisTurn = 0;
        _scrawlTriggeredThisTurn = false;
        _activeCardSeriesDepth = 0;
        _isFlushing = false;
    }

    internal static void RecoverFromFaultedCardPlay()
    {
        _activeCardSeriesDepth = 0;
    }

    /// <summary>
    /// 战斗结束或重置时清理延迟浪涌队列与出牌深度。
    /// </summary>
    public static void ResetCombatState()
    {
        _pendingSurges.Clear();
        _activeCardSeriesDepth = 0;
        _isFlushing = false;
        SurgesTriggeredThisTurn = 0;
        _scrawlTriggeredThisTurn = false;
        CombatTemporaryRelics.CleanupSyncFallback();

        foreach (var visual in _combatTintedVisuals)
        {
            if (GodotObject.IsInstanceValid(visual))
            {
                visual.Modulate = Colors.White;
            }
        }
        _combatTintedVisuals.Clear();

        if (_activeOneShotLaughPlayer != null)
        {
            if (GodotObject.IsInstanceValid(_activeOneShotLaughPlayer))
            {
                _activeOneShotLaughPlayer.Stop();
                _activeOneShotLaughPlayer.QueueFree();
            }
            _activeOneShotLaughPlayer = null;
        }
    }

    internal static void EnterCardSeries()
    {
        _activeCardSeriesDepth++;
    }

    internal static void ExitCardSeries()
    {
        _activeCardSeriesDepth = Math.Max(0, _activeCardSeriesDepth - 1);
    }

    /// <summary>
    /// 「狂野 X」词条统一入口：将 X 次狂野魔法浪涌加入待结算队列，
    /// 等待当前卡牌及其全部重放完全结算完毕后再依次弹窗结算。
    /// </summary>
    public static void QueueWild(
        Player player,
        int count = 1,
        int bonusRerolls = 0,
        AbstractModel? source = null,
        bool positiveOnly = false)
    {
        if (count <= 0) return;

        for (var i = 0; i < count; i++)
        {
            _pendingSurges.Enqueue(new PendingSurge(player, bonusRerolls, source, ForceCalamity: false, PositiveOnly: positiveOnly));
        }
    }

    /// <summary>
    /// 「灾难 X」词条统一入口：将 X 次灾难表效果加入待结算队列（必定从灾难表抽取，不受是否激活「奇迹于你」限制），
    /// 等待当前卡牌及其全部重放完全结算完毕后再依次弹窗结算。
    /// </summary>
    public static void QueueCalamity(
        Player player,
        int count = 1,
        int bonusRerolls = 0,
        AbstractModel? source = null)
    {
        if (count <= 0) return;

        for (var i = 0; i < count; i++)
        {
            _pendingSurges.Enqueue(new PendingSurge(player, bonusRerolls, source, ForceCalamity: true));
        }
    }

    /// <summary>
    /// 非卡牌来源触发浪涌时调用：若当前正处于出牌系列中则排队等待，否则立即结算。
    /// </summary>
    public static async Task TriggerOrQueueAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        int bonusRerolls = 0,
        AbstractModel? source = null,
        bool positiveOnly = false)
    {
        QueueWild(player, 1, bonusRerolls, source, positiveOnly);
        await FlushPendingIfReadyAsync(choiceContext);
    }

    private static bool IsCombatActiveForSurge(Player player, ICombatState? combatState)
    {
        return combatState != null
            && CombatManager.Instance.IsInProgress
            && !CombatManager.Instance.IsOverOrEnding
            && !CombatManager.Instance.IsEnding
            && !player.Creature.IsDead
            && combatState.HittableEnemies.Count > 0;
    }

    /// <summary>
    /// 若所有正在进行的卡牌（含重放）均已结算完毕，则依次弹出并结算队列中的所有狂野魔法浪涌。
    /// </summary>
    public static async Task FlushPendingIfReadyAsync(PlayerChoiceContext choiceContext)
    {
        if (_activeCardSeriesDepth > 0 || _isFlushing || _pendingSurges.Count == 0)
        {
            return;
        }

        _isFlushing = true;
        try
        {
            while (_pendingSurges.Count > 0)
            {
                var next = _pendingSurges.Dequeue();
                var combatState = next.Player.Creature.CombatState;
                if (!IsCombatActiveForSurge(next.Player, combatState))
                {
                    _pendingSurges.Clear();
                    break;
                }

                var hasWonder = next.Player.Creature.Powers.OfType<WonderOfUPower>().Any();
                var remainingWild = 0;
                var remainingCalamity = 0;
                foreach (var pending in _pendingSurges)
                {
                    if (pending.ForceCalamity || hasWonder)
                    {
                        remainingCalamity++;
                    }
                    else
                    {
                        remainingWild++;
                    }
                }

                await TriggerWithRerollAsync(
                    choiceContext,
                    next.Player,
                    next.BonusRerolls,
                    next.Source,
                    remainingInQueue: _pendingSurges.Count,
                    forceCalamity: next.ForceCalamity,
                    remainingWild: remainingWild,
                    remainingCalamity: remainingCalamity,
                    positiveOnly: next.PositiveOnly);
            }
        }
        finally
        {
            _isFlushing = false;
        }
    }

    public static Task<SurgeEntry?> TriggerAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        AbstractModel? source = null)
    {
        return TriggerWithRerollAsync(choiceContext, player, 0, source);
    }

    public static async Task<SurgeEntry?> TriggerWithRerollAsync(
        PlayerChoiceContext choiceContext,
        Player player,
        int rerolls,
        AbstractModel? source = null,
        int remainingInQueue = 0,
        bool forceCalamity = false,
        int remainingWild = 0,
        int remainingCalamity = 0,
        bool positiveOnly = false)
    {
        var combatState = player.Creature.CombatState;
        if (!IsCombatActiveForSurge(player, combatState)) return null;

        var wonderPower = player.Creature.Powers.OfType<WonderOfUPower>().FirstOrDefault();
        var isCalamity = forceCalamity || wonderPower != null;
        var triggeredByWonder = !forceCalamity && wonderPower != null;
        var activeTable = isCalamity ? CalamityTable : SurgeTable;
        if (activeTable.Count == 0) return null;

        var luckBonus = player.Creature.Powers.OfType<LuckPower>().FirstOrDefault()?.Amount ?? 0;
        var totalRerolls = Math.Max(0, rerolls) + Math.Max(0, luckBonus);

        var currentEntry = isCalamity
            ? RollRandomCalamityEntry(player)
            : (positiveOnly ? RollRandomPositiveEntry(player) : RollRandomEntry(player));
        currentEntry = await ShowSurgePopupAsync(
            player,
            currentEntry,
            totalRerolls,
            source,
            remainingInQueue,
            isCalamity,
            triggeredByWonder,
            remainingWild,
            remainingCalamity,
            positiveOnly && !isCalamity);

        // 等待弹窗期间若战斗已经结束或进入结束流程，立刻终止不再执行浪涌效果
        if (!IsCombatActiveForSurge(player, combatState)) return null;

        var safeContext = choiceContext is ThrowingPlayerChoiceContext
            ? new BlockingPlayerChoiceContext()
            : choiceContext;

        var modeTag = isCalamity ? "Calamity" : "WildMagicSurge";
        MainFile.Logger.Info($"[{modeTag}] Finalized [{currentEntry.Id}] ({currentEntry.NameZhs})");
        SurgesTriggeredThisTurn++;

        if (triggeredByWonder)
        {
            wonderPower?.TriggerFlash();
        }

        await currentEntry.Execute(safeContext, combatState!, player, source);

        // 天命二十：每次触发狂野魔法浪涌时，回复 1 点环位
        if (!forceCalamity && IsCombatActiveForSurge(player, combatState))
        {
            var naturalTwenty = player.Relics.OfType<Relics.NaturalTwenty>().FirstOrDefault();
            if (naturalTwenty != null
                && CustomResources<SpellSlotResource>.TryGet(player.PlayerCombatState, out var spellSlots))
            {
                var recovery = (int)naturalTwenty.DynamicVars["SlotRecovery"].BaseValue;
                if (recovery > 0 && spellSlots.Amount < spellSlots.EffectiveMaxSlots)
                {
                    naturalTwenty.Flash();
                    spellSlots.ModifyAmount(recovery);
                }
            }
        }

        // 混乱之潮：结算完狂野魔法浪涌后再抽牌
        var bloodline = player.Creature.Powers.OfType<ChaosBloodlinePower>().FirstOrDefault();
        if (bloodline != null
            && bloodline.Amount > 0
            && IsCombatActiveForSurge(player, combatState))
        {
            bloodline.TriggerFlash();
            await CardPileCmd.Draw(safeContext, bloodline.Amount, player);
        }

        // 术法爆裂：每次触发狂野时从弃牌堆返回手牌
        if (IsCombatActiveForSurge(player, combatState))
        {
            var discardBursts = player.PlayerCombatState?.DiscardPile.Cards
                .OfType<Cards.SorcerousBurst>()
                .ToList();
            if (discardBursts != null)
            {
                foreach (var burst in discardBursts)
                {
                    if (!IsCombatActiveForSurge(player, combatState)) break;
                    await CardPileCmd.Add(burst, PileType.Hand);
                }
            }
        }

        return currentEntry;
    }

    private static string? GetSourceDisplayName(AbstractModel? source)
    {
        return source switch
        {
            CardModel card => card.Title,
            RelicModel relic => relic.Title.GetFormattedText(),
            PowerModel power => power.Title.GetFormattedText(),
            _ => null
        };
    }

    private static async Task<SurgeEntry> ShowSurgePopupAsync(
        Player player,
        SurgeEntry initialEntry,
        int initialRerolls,
        AbstractModel? source = null,
        int remainingInQueue = 0,
        bool isCalamity = false,
        bool triggeredByWonder = false,
        int remainingWild = 0,
        int remainingCalamity = 0,
        bool positiveOnly = false)
    {
        var root = (Engine.GetMainLoop() as SceneTree)?.Root;
        if (root == null) return initialEntry;

        var isZhs = LocManager.Instance.Language is "zhs" or "zht";
        var canReroll = initialRerolls > 0;
        var currentEntry = initialEntry;
        var remainingRerolls = initialRerolls;
        var tcs = new TaskCompletionSource<SurgeEntry>();

        var layer = new CanvasLayer { Layer = 100 };

        var backdrop = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.62f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(backdrop);

        var center = new CenterContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(center);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(600f, 260f)
        };
        var panelStyle = new StyleBoxFlat
        {
            BgColor = isCalamity ? new Color("2a1018") : new Color("1b122b"),
            BorderColor = isCalamity
                ? new Color("ff5c77")
                : (positiveOnly ? new Color("ffd24d") : new Color("b84dff")),
            BorderWidthTop = 3,
            BorderWidthBottom = 3,
            BorderWidthLeft = 3,
            BorderWidthRight = 3,
            CornerRadiusTopLeft = 14,
            CornerRadiusTopRight = 14,
            CornerRadiusBottomLeft = 14,
            CornerRadiusBottomRight = 14,
            ContentMarginLeft = 28,
            ContentMarginRight = 28,
            ContentMarginTop = 24,
            ContentMarginBottom = 24
        };
        panel.AddThemeStyleboxOverride("panel", panelStyle);
        center.AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 18);
        panel.AddChild(vbox);

        var baseHeader = isCalamity
            ? (triggeredByWonder
                ? (isZhs ? "奇迹于你 · 灾难降临" : "Wonder of U · Calamity")
                : (isZhs ? "灾难降临" : "Calamity"))
            : (isZhs ? "狂野魔法浪涌" : "Wild Magic Surge");
        var titleLabel = new Label
        {
            Text = baseHeader,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        titleLabel.AddThemeFontSizeOverride("font_size", 28);
        titleLabel.AddThemeColorOverride("font_color", isCalamity
            ? new Color("ffb3c1")
            : (positiveOnly ? new Color("ffe88a") : new Color("e7b8ff")));
        vbox.AddChild(titleLabel);

        var sourceName = GetSourceDisplayName(source);
        var tableBadge = isCalamity
            ? (isZhs ? "灾难 · 仅对敌方生效" : "Calamity · Enemies Only")
            : (positiveOnly
                ? (isZhs ? "狂野魔法浪涌 · 必定正面" : "Wild Magic Surge · Positive Only")
                : (isZhs ? "狂野魔法浪涌" : "Wild Magic Surge"));
        var sourcePart = string.IsNullOrWhiteSpace(sourceName)
            ? tableBadge
            : (isZhs ? $"来源：{sourceName}（{tableBadge}）" : $"Source: {sourceName} ({tableBadge})");

        var pendingParts = new List<string>();
        if (remainingWild > 0)
        {
            pendingParts.Add(isZhs ? $"狂野 ×{remainingWild}" : $"Wild ×{remainingWild}");
        }
        if (remainingCalamity > 0)
        {
            pendingParts.Add(isZhs ? $"灾难 ×{remainingCalamity}" : $"Calamity ×{remainingCalamity}");
        }
        if (pendingParts.Count == 0 && remainingInQueue > 0)
        {
            pendingParts.Add(isZhs ? $"剩余 {remainingInQueue} 次" : $"{remainingInQueue} more");
        }

        var sourceText = pendingParts.Count > 0
            ? (isZhs
                ? $"{sourcePart}  |  待触发：{string.Join("、", pendingParts)}"
                : $"{sourcePart}  |  Pending: {string.Join(", ", pendingParts)}")
            : sourcePart;

        var sourceLabel = new Label
        {
            Text = sourceText,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        sourceLabel.AddThemeFontSizeOverride("font_size", 17);
        sourceLabel.AddThemeColorOverride("font_color", isCalamity ? new Color("ffd1da") : new Color("d6b8ff"));
        vbox.AddChild(sourceLabel);

        var effectBox = new PanelContainer
        {
            CustomMinimumSize = new Vector2(0f, 108f)
        };
        effectBox.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = isCalamity ? new Color("3b1622") : new Color("281b3f"),
            BorderColor = isCalamity ? new Color("a83c54") : new Color("6f3ca8"),
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            ContentMarginLeft = 18,
            ContentMarginRight = 18,
            ContentMarginTop = 14,
            ContentMarginBottom = 14
        });
        vbox.AddChild(effectBox);

        var effectLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        effectLabel.AddThemeFontSizeOverride("font_size", 22);
        effectLabel.AddThemeColorOverride("font_color", new Color("fff7e6"));
        effectBox.AddChild(effectLabel);

        var hintLabel = new Label
        {
            Text = canReroll
                ? (isZhs ? "选择直接触发当前效果，或消耗重掷次数重新抽取。" : "Confirm this effect or spend a reroll to roll again.")
                : (isCalamity
                    ? (isZhs ? "灾难已锁定敌方！点击确认降下灾难。" : "Calamity locked onto enemies! Click Confirm to unleash.")
                    : (isZhs ? "狂野魔法浪涌已触发！点击确认使效果生效。" : "Wild Magic Surge triggered! Click Confirm to apply the effect.")),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        hintLabel.AddThemeFontSizeOverride("font_size", 16);
        hintLabel.AddThemeColorOverride("font_color", isCalamity ? new Color("e0b5bf") : new Color("c2b5d6"));
        vbox.AddChild(hintLabel);

        var btnRow = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center
        };
        btnRow.AddThemeConstantOverride("separation", 24);
        vbox.AddChild(btnRow);

        Button? rerollBtn = null;
        if (canReroll)
        {
            rerollBtn = new Button
            {
                CustomMinimumSize = new Vector2(200f, 48f)
            };
            rerollBtn.AddThemeFontSizeOverride("font_size", 20);
            btnRow.AddChild(rerollBtn);
        }

        var confirmBtn = new Button
        {
            Text = isZhs ? "确认生效" : "Confirm",
            CustomMinimumSize = new Vector2(180f, 48f)
        };
        confirmBtn.AddThemeFontSizeOverride("font_size", 20);
        btnRow.AddChild(confirmBtn);

        void RefreshUi()
        {
            effectLabel.Text = (isZhs ? currentEntry.NameZhs : currentEntry.NameEng).Trim();

            if (rerollBtn != null)
            {
                rerollBtn.Text = isZhs
                    ? $"重掷（剩余 {remainingRerolls} 次）"
                    : $"Reroll ({remainingRerolls} left)";
                rerollBtn.Disabled = remainingRerolls <= 0;
            }
        }

        if (rerollBtn != null)
        {
            rerollBtn.Pressed += () =>
            {
                if (remainingRerolls <= 0) return;

                remainingRerolls--;
                currentEntry = isCalamity
                    ? RollRandomCalamityEntry(player)
                    : (positiveOnly ? RollRandomPositiveEntry(player) : RollRandomEntry(player));
                RefreshUi();
            };
        }

        confirmBtn.Pressed += () =>
        {
            tcs.TrySetResult(currentEntry);
        };

        RefreshUi();
        root.AddChild(layer);

        try
        {
            return await tcs.Task;
        }
        finally
        {
            if (GodotObject.IsInstanceValid(layer))
            {
                layer.QueueFree();
            }
        }
    }
}

/// <summary>
/// 战斗开始与结束时均清理狂野浪涌静态队列与出牌深度（兼容 QuickSL / 读档重进战斗）。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeCombatStart))]
internal static class WildMagicSurgeBeforeCombatStartPatch
{
    [HarmonyPrefix]
    private static void OnBeforeCombatStart()
    {
        WildMagicSurge.ResetCombatState();
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCombatEnd))]
internal static class WildMagicSurgeAfterCombatEndPatch
{
    [HarmonyPostfix]
    private static void OnAfterCombatEnd()
    {
        WildMagicSurge.ResetCombatState();
    }
}

/// <summary>
/// 玩家回合开始时重置本回合狂野魔法触发计数。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeSideTurnStart))]
internal static class WildMagicSurgeBeforeTurnStartPatch
{
    [HarmonyPrefix]
    private static void OnBeforeSideTurnStart(CombatSide side)
    {
        if (side == CombatSide.Player)
        {
            WildMagicSurge.ResetTurnState();
        }
    }
}

/// <summary>
/// 兜底守护：若卡牌结算过程中因任何异常中断而未走到 Hook.AfterCardPlayed，立即归零出牌深度并冲刷队列，防止后续狂野永久卡死。
/// </summary>
[HarmonyPatch(typeof(CardModel), "OnPlayWrapper")]
internal static class WildMagicSurgeOnPlayWrapperSafetyPatch
{
    [HarmonyPostfix]
    private static void GuardOnPlayWrapper(PlayerChoiceContext choiceContext, ref Task __result)
    {
        __result = ObservePlayWrapperAsync(__result, choiceContext);
    }

    private static async Task ObservePlayWrapperAsync(Task originalTask, PlayerChoiceContext choiceContext)
    {
        try
        {
            await originalTask;
        }
        catch
        {
            WildMagicSurge.RecoverFromFaultedCardPlay();
            await WildMagicSurge.FlushPendingIfReadyAsync(choiceContext);
            throw;
        }
    }
}

/// <summary>
/// 追踪完整出牌系列（包含所有重放与嵌套 AutoPlay）：
/// 确保任何由卡牌或命运之骰入队的狂野魔法浪涌，都在整张卡牌（含全部重放）彻底结算完毕后再依次弹窗结算。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeCardPlayed))]
internal static class WildMagicSurgeBeforeCardPlayPatch
{
    [HarmonyPrefix]
    private static void OnBeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.IsFirstInSeries)
        {
            WildMagicSurge.EnterCardSeries();
        }
    }
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCardPlayed))]
internal static class WildMagicSurgeAfterCardPlayPatch
{
    [HarmonyPostfix]
    private static void OnAfterCardPlayed(
        PlayerChoiceContext choiceContext,
        CardPlay cardPlay,
        ref Task __result)
    {
        if (!cardPlay.IsLastInSeries) return;

        __result = AwaitAndFlushAsync(__result, choiceContext);
    }

    private static async Task AwaitAndFlushAsync(Task originalTask, PlayerChoiceContext choiceContext)
    {
        try
        {
            await originalTask;
        }
        finally
        {
            WildMagicSurge.ExitCardSeries();
        }

        await WildMagicSurge.FlushPendingIfReadyAsync(choiceContext);
    }
}
