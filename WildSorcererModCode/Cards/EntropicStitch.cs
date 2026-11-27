using System.Text;
using BaseLib.Abstracts;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Mechanics;
using WildSorcererMod.WildSorcererModCode.Powers;
using WildSorcererMod.WildSorcererModCode.Resources;
using ModExtraTurnPower = WildSorcererMod.WildSorcererModCode.Powers.ExtraTurnPower;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 熵变衍生牌（由「熵变形态」每回合动态拼接）：
/// 0费、0环位、虚无、消耗；由 1~2 个正面词条与 1~2 个负面词条按评分总和 ∈ [-1, 1] 平衡拼装（至多 3 个词条），
/// 并将所有词条的 2 字简称直接拼接为卡名。
/// </summary>
public sealed class EntropicStitch() : WildSorcererCard(
    cost: 0,
    type: CardType.Skill,
    rarity: CardRarity.Token,
    target: TargetType.Self)
{
    public enum PositiveEffect
    {
        VoidShatter,
        CataclysmVolley,
        AstralBarrage,
        CausalExecution,
        SoulOverdrive,
        FatalAllure,
        TimeRift,
        MetamagicFrenzy,
        WeaveCollapse,
        BloodAltar,
        DoomHerald,
        AegisSingularity,
        EntropicCloning,
        WildTempest,
        CharismaSurge,
        DoubleDamage,
        BurstNextSkill,
        EnergyFlood,
        MassUpgradeHand,
        HandReforge,
        MassDebuff,
        FullSlotRefill,
        CrossClassHeist,
        StatAscension,
        MassCharm,
        WildAftershock,
        HandResonance,
        ExecuteExtraTurn,
        ZeroCostBlessing,
        TimeDilation
    }

    public enum NegativeEffect
    {
        SelfWeak1,
        AddSlimed1,
        LoseHp3,
        SelfFrail2,
        LoseSlots1,
        SelfVuln1,
        LoseHp5,
        NextTurnDrawMinus1,
        NextCardCostPlus1,
        DiscardRandom2,
        TurnPlayPain1,
        ShuffleStatus2,
        LoseSlots2,
        LoseHp7,
        NoDrawThisTurn,
        SelfVuln2,
        BuffEnemiesStr1,
        NextTurnDrawMinus2,
        LoseHp9,
        HandCostPlus1Two
    }

    private readonly record struct PositiveMeta(int Score, string NameZhs, string NameEng, bool IsAttack, TargetType Target);
    private readonly record struct NegativeMeta(int Score, string NameZhs, string NameEng);

    private static readonly Dictionary<PositiveEffect, PositiveMeta> Positives = new()
    {
        [PositiveEffect.VoidShatter] = new(2, "碎盾", "Shatter", true, TargetType.AnyEnemy),
        [PositiveEffect.CataclysmVolley] = new(5, "齐射", "Volley", true, TargetType.RandomEnemy),
        [PositiveEffect.AstralBarrage] = new(6, "轰炸", "Barrage", true, TargetType.AllEnemies),
        [PositiveEffect.CausalExecution] = new(3, "斩杀", "Cull", true, TargetType.AnyEnemy),
        [PositiveEffect.SoulOverdrive] = new(3, "过载", "Surge", false, TargetType.Self),
        [PositiveEffect.FatalAllure] = new(5, "魅惑", "Allure", false, TargetType.AllEnemies),
        [PositiveEffect.TimeRift] = new(9, "灵体", "Phase", false, TargetType.Self),
        [PositiveEffect.MetamagicFrenzy] = new(6, "超魔", "Meta", false, TargetType.Self),
        [PositiveEffect.WeaveCollapse] = new(8, "魔网", "Weave", false, TargetType.Self),
        [PositiveEffect.BloodAltar] = new(10, "神速", "Haste", false, TargetType.Self),
        [PositiveEffect.DoomHerald] = new(3, "灾厄", "Doom", false, TargetType.AnyEnemy),
        [PositiveEffect.AegisSingularity] = new(7, "神盾", "Aegis", false, TargetType.Self),
        [PositiveEffect.EntropicCloning] = new(5, "镜像", "Mirror", false, TargetType.Self),
        [PositiveEffect.WildTempest] = new(3, "狂野", "Chaos", false, TargetType.Self),
        [PositiveEffect.CharismaSurge] = new(4, "魅力", "Charm", false, TargetType.Self),
        [PositiveEffect.DoubleDamage] = new(10, "毁灭", "Double", false, TargetType.Self),
        [PositiveEffect.BurstNextSkill] = new(5, "技巧", "Burst", false, TargetType.Self),
        [PositiveEffect.EnergyFlood] = new(6, "魔能", "Flux", false, TargetType.Self),
        [PositiveEffect.MassUpgradeHand] = new(7, "升华", "Forge", false, TargetType.Self),
        [PositiveEffect.HandReforge] = new(5, "重铸", "Recast", false, TargetType.Self),
        [PositiveEffect.MassDebuff] = new(7, "衰败", "Bane", false, TargetType.AllEnemies),
        [PositiveEffect.FullSlotRefill] = new(3, "满溢", "Refill", false, TargetType.Self),
        [PositiveEffect.CrossClassHeist] = new(5, "窃法", "Heist", false, TargetType.Self),
        [PositiveEffect.StatAscension] = new(3, "超凡", "Ascend", false, TargetType.Self),
        [PositiveEffect.MassCharm] = new(6, "倾城", "Beguile", false, TargetType.AllEnemies),
        [PositiveEffect.WildAftershock] = new(5, "余震", "Ripple", false, TargetType.Self),
        [PositiveEffect.HandResonance] = new(7, "共鸣", "Chime", false, TargetType.Self),
        [PositiveEffect.ExecuteExtraTurn] = new(8, "处决", "Reap", false, TargetType.Self),
        [PositiveEffect.ZeroCostBlessing] = new(8, "领悟", "Clarity", false, TargetType.Self),
        [PositiveEffect.TimeDilation] = new(10, "静止", "Still", false, TargetType.Self)
    };

    private static readonly Dictionary<NegativeEffect, NegativeMeta> Negatives = new()
    {
        [NegativeEffect.SelfWeak1] = new(-2, "失衡", "Weak"),
        [NegativeEffect.AddSlimed1] = new(-1, "淤塞", "Slime"),
        [NegativeEffect.LoseHp3] = new(-2, "割血", "Cut"),
        [NegativeEffect.SelfFrail2] = new(-4, "破防", "Frail"),
        [NegativeEffect.LoseSlots1] = new(-1, "漏魔", "Leak"),
        [NegativeEffect.SelfVuln1] = new(-6, "暴露", "Expose"),
        [NegativeEffect.LoseHp5] = new(-4, "失血", "Bleed"),
        [NegativeEffect.NextTurnDrawMinus1] = new(-3, "滞钝", "Dull"),
        [NegativeEffect.NextCardCostPlus1] = new(-5, "错乱", "Haze"),
        [NegativeEffect.DiscardRandom2] = new(-8, "弃牌", "Drop"),
        [NegativeEffect.TurnPlayPain1] = new(-6, "刺痛", "Pain"),
        [NegativeEffect.ShuffleStatus2] = new(-4, "污染", "Blight"),
        [NegativeEffect.LoseSlots2] = new(-2, "枯竭", "Drain"),
        [NegativeEffect.LoseHp7] = new(-8, "重创", "Gash"),
        [NegativeEffect.NoDrawThisTurn] = new(-6, "绝抽", "Halt"),
        [NegativeEffect.SelfVuln2] = new(-10, "弱点", "Flaw"),
        [NegativeEffect.BuffEnemiesStr1] = new(-5, "敌振", "Enrage"),
        [NegativeEffect.NextTurnDrawMinus2] = new(-7, "迟滞", "Sloth"),
        [NegativeEffect.LoseHp9] = new(-8, "蚀命", "Ruin"),
        [NegativeEffect.HandCostPlus1Two] = new(-10, "增耗", "Tax")
    };

    private static readonly PositiveEffect[] AllPositives = Enum.GetValues<PositiveEffect>();
    private static readonly NegativeEffect[] AllNegatives = Enum.GetValues<NegativeEffect>();

    internal static ICombatState? LastAnyEnemyDeathCombat { get; set; }
    internal static int LastAnyEnemyDeathRound { get; set; } = -1;

    private static bool HasAnyEnemyDiedThisTurn(ICombatState? combat) =>
        combat != null
        && ReferenceEquals(LastAnyEnemyDeathCombat, combat)
        && LastAnyEnemyDeathRound == combat.RoundNumber;

    private bool _hasRolled;

    private int _posCount;
    private PositiveEffect _pos1;
    private PositiveEffect _pos2;
    private int _pos1Val;
    private int _pos1Hits = 1;
    private bool _pos1Flag;
    private int _pos2Val;
    private int _pos2Hits = 1;
    private bool _pos2Flag;

    private int _negCount;
    private NegativeEffect _neg1;
    private NegativeEffect _neg2;

    private CardType _resolvedType = CardType.Skill;
    private TargetType _resolvedTarget = TargetType.Self;
    private bool _hasCharmModule;

    private string _titleZhs = string.Empty;
    private string _titleEng = string.Empty;

    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;

    public override CardType Type => _resolvedType;
    public override TargetType TargetType => _resolvedTarget;
    public override bool ExemptFromCharmAttackLoss => _hasCharmModule;

    protected override bool ShouldGlowGoldInternal =>
        _hasRolled
        && HasPositive(PositiveEffect.ExecuteExtraTurn)
        && HasAnyEnemyDiedThisTurn(CombatState);

    public override string Title
    {
        get
        {
            if (!_hasRolled || string.IsNullOrEmpty(_titleZhs))
            {
                return base.Title;
            }

            var isZhs = LocManager.Instance.Language is "zhs" or "zht";
            var baseTitle = isZhs ? _titleZhs : _titleEng;
            return IsUpgraded ? $"{baseTitle}+" : baseTitle;
        }
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Ethereal,
        CardKeyword.Exhaust
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(0m, ValueProp.Move),
        new BlockVar(0m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => BuildHoverTips();

    private bool HasPositive(PositiveEffect effect) =>
        (_posCount >= 1 && _pos1 == effect) || (_posCount >= 2 && _pos2 == effect);

    /// <summary>
    /// 按评分表规则动态拼装卡牌：
    /// 1~2 个正面词条 + 1~2 个负面词条，总词条数 ≤ 3，评分总和 ∈ [-1, 1]，严格遵守逻辑互斥。
    /// </summary>
    public void RollRadicalBuild(Player player)
    {
        var rng = player.RunState.Rng.CombatCardGeneration;
        var p1 = AllPositives[rng.NextInt(AllPositives.Length)];
        var s1 = Positives[p1].Score;

        // 形态 A：1 正 + 1 负
        var shapeA = new List<NegativeEffect>();
        foreach (var n1 in AllNegatives)
        {
            if (!IsPosNegCompatible(p1, n1)) continue;
            var sum = s1 + Negatives[n1].Score;
            if (sum is >= -1 and <= 1)
            {
                shapeA.Add(n1);
            }
        }

        // 形态 B：2 正 + 1 负
        var shapeB = new List<(PositiveEffect P2, NegativeEffect N1)>();
        foreach (var p2 in AllPositives)
        {
            if (!ArePositivesCompatible(p1, p2)) continue;
            var s2 = Positives[p2].Score;
            foreach (var n1 in AllNegatives)
            {
                if (!IsPosNegCompatible(p1, n1) || !IsPosNegCompatible(p2, n1)) continue;
                var sum = s1 + s2 + Negatives[n1].Score;
                if (sum is >= -1 and <= 1)
                {
                    shapeB.Add((p2, n1));
                }
            }
        }

        // 形态 C：1 正 + 2 负
        var shapeC = new List<(NegativeEffect N1, NegativeEffect N2)>();
        for (var i = 0; i < AllNegatives.Length; i++)
        {
            var n1 = AllNegatives[i];
            if (!IsPosNegCompatible(p1, n1)) continue;
            for (var j = i + 1; j < AllNegatives.Length; j++)
            {
                var n2 = AllNegatives[j];
                if (!AreNegativesCompatible(n1, n2) || !IsPosNegCompatible(p1, n2)) continue;
                var sum = s1 + Negatives[n1].Score + Negatives[n2].Score;
                if (sum is >= -1 and <= 1)
                {
                    shapeC.Add((n1, n2));
                }
            }
        }

        var availableShapes = new List<int>(3);
        if (shapeA.Count > 0) availableShapes.Add(0);
        if (shapeB.Count > 0) availableShapes.Add(1);
        if (shapeC.Count > 0) availableShapes.Add(2);

        _pos1 = p1;
        _posCount = 1;
        _negCount = 1;

        var chosenShape = availableShapes[rng.NextInt(availableShapes.Count)];
        switch (chosenShape)
        {
            case 0:
                _neg1 = shapeA[rng.NextInt(shapeA.Count)];
                break;

            case 1:
            {
                var pick = shapeB[rng.NextInt(shapeB.Count)];
                _posCount = 2;
                _pos2 = pick.P2;
                _neg1 = pick.N1;
                break;
            }

            case 2:
            {
                var pick = shapeC[rng.NextInt(shapeC.Count)];
                _negCount = 2;
                _neg1 = pick.N1;
                _neg2 = pick.N2;
                break;
            }
        }

        DynamicVars.Damage.BaseValue = 0m;
        DynamicVars.Block.BaseValue = 0m;

        (_pos1Val, _pos1Hits, _pos1Flag) = RollPositiveParams(_pos1, rng);
        if (_posCount == 2)
        {
            (_pos2Val, _pos2Hits, _pos2Flag) = RollPositiveParams(_pos2, rng);
        }

        _resolvedType = (Positives[_pos1].IsAttack || (_posCount == 2 && Positives[_pos2].IsAttack))
            ? CardType.Attack
            : CardType.Skill;

        _resolvedTarget = _posCount == 2
            ? PickHigherPriorityTarget(Positives[_pos1].Target, Positives[_pos2].Target)
            : Positives[_pos1].Target;

        _hasCharmModule = HasPositive(PositiveEffect.FatalAllure) || HasPositive(PositiveEffect.MassCharm);

        BuildStitchedTitles(rng);
        _hasRolled = true;
    }

    private (int Val, int Hits, bool Flag) RollPositiveParams(PositiveEffect effect, Rng rng)
    {
        switch (effect)
        {
            case PositiveEffect.VoidShatter:
            {
                var val = rng.NextInt(24, 33);
                DynamicVars.Damage.BaseValue = val;
                return (val, 1, false);
            }
            case PositiveEffect.CataclysmVolley:
            {
                var val = rng.NextInt(4, 7);
                var hits = rng.NextInt(4, 7);
                DynamicVars.Damage.BaseValue = val;
                return (val, hits, false);
            }
            case PositiveEffect.AstralBarrage:
            {
                var val = rng.NextInt(15, 23);
                DynamicVars.Damage.BaseValue = val;
                return (val, 1, false);
            }
            case PositiveEffect.CausalExecution:
            {
                var val = rng.NextInt(14, 19);
                DynamicVars.Damage.BaseValue = val;
                return (val, 1, false);
            }
            case PositiveEffect.SoulOverdrive:
                return (rng.NextInt(4, 7), 1, false);

            case PositiveEffect.FatalAllure:
                return (rng.NextInt(22, 31), 1, false);

            case PositiveEffect.TimeRift:
            {
                var flag = rng.NextInt(2) == 0; // true = Intangible 1, false = Buffer 2
                return (flag ? 1 : 2, 1, flag);
            }
            case PositiveEffect.BloodAltar:
                return (2, 1, false); // 神速：2能+2抽，升级 3能+3抽

            case PositiveEffect.DoomHerald:
                return (rng.NextInt(26, 37), 1, false);

            case PositiveEffect.AegisSingularity:
            {
                var val = rng.NextInt(12, 19);
                DynamicVars.Block.BaseValue = val;
                return (val, 1, false);
            }
            case PositiveEffect.CharismaSurge:
                return (rng.NextInt(7, 12), 1, false);

            case PositiveEffect.EnergyFlood:
                return (rng.NextInt(2, 4), 1, false);

            case PositiveEffect.MassDebuff:
                return (2, 1, false); // 衰败：全敌2虚弱2易伤，升级3

            case PositiveEffect.StatAscension:
                return (rng.NextInt(2, 4), 1, rng.NextInt(2) == 0); // true = Strength, false = Dexterity

            case PositiveEffect.MassCharm:
                return (rng.NextInt(14, 19), 1, false);

            default:
                return (1, 1, false);
        }
    }

    private static TargetType PickHigherPriorityTarget(TargetType a, TargetType b)
    {
        static int Rank(TargetType t) => t switch
        {
            TargetType.AnyEnemy => 3,
            TargetType.AllEnemies => 2,
            TargetType.RandomEnemy => 1,
            _ => 0
        };

        return Rank(a) >= Rank(b) ? a : b;
    }

    private static bool ArePositivesCompatible(PositiveEffect a, PositiveEffect b)
    {
        if (a == b) return false;

        // 至多只允许 1 个攻击词条（以免伤害 DynamicVar 冲突）
        if (Positives[a].IsAttack && Positives[b].IsAttack) return false;

        static bool Pair(PositiveEffect x, PositiveEffect y, PositiveEffect m1, PositiveEffect m2) =>
            (x == m1 && y == m2) || (x == m2 && y == m1);

        if (Pair(a, b, PositiveEffect.FullSlotRefill, PositiveEffect.SoulOverdrive)) return false;
        if (Pair(a, b, PositiveEffect.MassCharm, PositiveEffect.FatalAllure)) return false;
        if (Pair(a, b, PositiveEffect.EnergyFlood, PositiveEffect.BloodAltar)) return false;
        if (Pair(a, b, PositiveEffect.EnergyFlood, PositiveEffect.WeaveCollapse)) return false;
        if (Pair(a, b, PositiveEffect.MassDebuff, PositiveEffect.AstralBarrage)) return false;
        if (Pair(a, b, PositiveEffect.WildAftershock, PositiveEffect.WildTempest)) return false;
        if (Pair(a, b, PositiveEffect.ZeroCostBlessing, PositiveEffect.WeaveCollapse)) return false;
        if (Pair(a, b, PositiveEffect.TimeDilation, PositiveEffect.ExecuteExtraTurn)) return false;
        if (Pair(a, b, PositiveEffect.TimeDilation, PositiveEffect.TimeRift)) return false;
        if (Pair(a, b, PositiveEffect.HandReforge, PositiveEffect.EntropicCloning)) return false;

        return true;
    }

    private static int GetNegativeFamily(NegativeEffect n) => n switch
    {
        NegativeEffect.LoseHp3 or NegativeEffect.LoseHp5 or NegativeEffect.LoseHp7 or NegativeEffect.LoseHp9 => 1,
        NegativeEffect.SelfVuln1 or NegativeEffect.SelfVuln2 => 2,
        NegativeEffect.LoseSlots1 or NegativeEffect.LoseSlots2 => 3,
        NegativeEffect.NextTurnDrawMinus1 or NegativeEffect.NextTurnDrawMinus2 => 4,
        NegativeEffect.NextCardCostPlus1 or NegativeEffect.HandCostPlus1Two => 5,
        NegativeEffect.AddSlimed1 or NegativeEffect.ShuffleStatus2 => 6,
        _ => -(int)n - 10
    };

    private static bool AreNegativesCompatible(NegativeEffect a, NegativeEffect b)
    {
        if (a == b) return false;
        return GetNegativeFamily(a) != GetNegativeFamily(b);
    }

    private static bool IsPosNegCompatible(PositiveEffect p, NegativeEffect n)
    {
        switch (n)
        {
            case NegativeEffect.LoseSlots1:
            case NegativeEffect.LoseSlots2:
                if (p is PositiveEffect.SoulOverdrive or PositiveEffect.FullSlotRefill or PositiveEffect.HandResonance)
                    return false;
                break;

            case NegativeEffect.NextCardCostPlus1:
            case NegativeEffect.HandCostPlus1Two:
                if (p is PositiveEffect.WeaveCollapse or PositiveEffect.ZeroCostBlessing)
                    return false;
                break;

            case NegativeEffect.DiscardRandom2:
                if (p is PositiveEffect.HandReforge or PositiveEffect.EntropicCloning)
                    return false;
                break;

            case NegativeEffect.NoDrawThisTurn:
                if (p is PositiveEffect.BloodAltar or PositiveEffect.HandReforge or PositiveEffect.WildAftershock)
                    return false;
                break;
        }

        return true;
    }

    private const string GlitchSymbols = "!@#$%^&*";

    private static string MakeGlitchedTitle(string raw, int maxLen, int replaceCount, Rng rng)
    {
        var chars = raw.ToCharArray();
        for (var i = chars.Length - 1; i > 0; i--)
        {
            var j = rng.NextInt(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        if (maxLen > 0 && chars.Length > maxLen)
        {
            chars = chars[..maxLen];
        }

        var count = Math.Min(replaceCount, chars.Length);
        var slots = new List<int>(chars.Length);
        for (var i = 0; i < chars.Length; i++) slots.Add(i);

        for (var i = 0; i < count; i++)
        {
            var slotIdx = rng.NextInt(slots.Count);
            var charIdx = slots[slotIdx];
            slots.RemoveAt(slotIdx);
            chars[charIdx] = GlitchSymbols[rng.NextInt(GlitchSymbols.Length)];
        }

        return new string(chars);
    }

    private void BuildStitchedTitles(Rng rng)
    {
        var zhsParts = new List<string>(3) { Positives[_pos1].NameZhs };
        var engParts = new List<string>(3) { Positives[_pos1].NameEng };

        if (_posCount == 2)
        {
            zhsParts.Add(Positives[_pos2].NameZhs);
            engParts.Add(Positives[_pos2].NameEng);
        }

        zhsParts.Add(Negatives[_neg1].NameZhs);
        engParts.Add(Negatives[_neg1].NameEng);

        if (_negCount == 2)
        {
            zhsParts.Add(Negatives[_neg2].NameZhs);
            engParts.Add(Negatives[_neg2].NameEng);
        }

        var rawZhs = string.Concat(zhsParts);
        _titleZhs = MakeGlitchedTitle(rawZhs, 0, rawZhs.Length >= 6 ? 2 : 1, rng);

        var rawEng = string.Concat(engParts);
        var engLen = Math.Min(rawEng.Length, 8);
        _titleEng = MakeGlitchedTitle(rawEng, 8, engLen >= 7 ? 3 : 2, rng);
    }

    private IEnumerable<IHoverTip> BuildHoverTips()
    {
        if (!_hasRolled) yield break;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var tips = new List<IHoverTip>();

        void AddStatic(string id)
        {
            if (seen.Add(id))
            {
                tips.Add(new HoverTip(
                    new LocString("static_hover_tips", $"{id}.title"),
                    new LocString("static_hover_tips", $"{id}.description")));
            }
        }

        void AddPower<TPower>(string key) where TPower : PowerModel
        {
            if (seen.Add(key))
            {
                tips.Add(HoverTipFactory.FromPower<TPower>());
            }
        }

        void CollectPosTips(PositiveEffect p, bool flag)
        {
            switch (p)
            {
                case PositiveEffect.AstralBarrage:
                    AddPower<VulnerablePower>("Vulnerable");
                    break;
                case PositiveEffect.SoulOverdrive:
                    AddStatic(SpellSlotResource.ResourceId);
                    AddStatic("WILDSORCERERMOD-SPELL");
                    AddPower<ConsumeSoulPower>("ConsumeSoul");
                    break;
                case PositiveEffect.FatalAllure:
                case PositiveEffect.MassCharm:
                    AddPower<CharmPower>("Charm");
                    break;
                case PositiveEffect.TimeRift:
                    if (flag) AddPower<IntangiblePower>("Intangible");
                    else AddPower<BufferPower>("Buffer");
                    break;
                case PositiveEffect.MetamagicFrenzy:
                    AddStatic("WILDSORCERERMOD-SPELL");
                    AddPower<TwinnedMetamagicPower>("Twinned");
                    AddPower<QuickenedMetamagicPower>("Quickened");
                    AddPower<DistantMetamagicPower>("Distant");
                    break;
                case PositiveEffect.DoomHerald:
                    AddPower<DoomPower>("Doom");
                    AddPower<WeakPower>("Weak");
                    break;
                case PositiveEffect.AegisSingularity:
                    AddPower<BlurPower>("Blur");
                    break;
                case PositiveEffect.WildTempest:
                    AddPower<LuckPower>("Luck");
                    AddStatic("WILDSORCERERMOD-WILD");
                    break;
                case PositiveEffect.CharismaSurge:
                    AddPower<CharismaPower>("Charisma");
                    break;
                case PositiveEffect.DoubleDamage:
                    AddPower<DoubleDamagePower>("DoubleDamage");
                    break;
                case PositiveEffect.BurstNextSkill:
                    AddPower<BurstPower>("Burst");
                    break;
                case PositiveEffect.MassDebuff:
                    AddPower<WeakPower>("Weak");
                    AddPower<VulnerablePower>("Vulnerable");
                    break;
                case PositiveEffect.FullSlotRefill:
                case PositiveEffect.HandResonance:
                    AddStatic(SpellSlotResource.ResourceId);
                    break;
                case PositiveEffect.StatAscension:
                    if (flag) AddPower<StrengthPower>("Strength");
                    else AddPower<DexterityPower>("Dexterity");
                    break;
                case PositiveEffect.WildAftershock:
                    AddStatic("WILDSORCERERMOD-WILD");
                    break;
                case PositiveEffect.ExecuteExtraTurn:
                    AddPower<ExecuteExtraTurnPower>("ExecuteExtraTurn");
                    AddPower<ModExtraTurnPower>("ExtraTurn");
                    break;
                case PositiveEffect.TimeDilation:
                    AddPower<ModExtraTurnPower>("ExtraTurn");
                    break;
            }
        }

        void CollectNegTips(NegativeEffect n)
        {
            switch (n)
            {
                case NegativeEffect.SelfWeak1:
                    AddPower<WeakPower>("Weak");
                    break;
                case NegativeEffect.AddSlimed1:
                    if (seen.Add("Slimed")) tips.Add(HoverTipFactory.FromCard<Slimed>());
                    break;
                case NegativeEffect.SelfFrail2:
                    AddPower<FrailPower>("Frail");
                    break;
                case NegativeEffect.LoseSlots1:
                case NegativeEffect.LoseSlots2:
                    AddStatic(SpellSlotResource.ResourceId);
                    break;
                case NegativeEffect.SelfVuln1:
                case NegativeEffect.SelfVuln2:
                    AddPower<VulnerablePower>("Vulnerable");
                    break;
                case NegativeEffect.NextTurnDrawMinus1:
                case NegativeEffect.NextTurnDrawMinus2:
                    AddPower<ClumsySurgePower>("Clumsy");
                    break;
                case NegativeEffect.NextCardCostPlus1:
                    AddPower<HallucinationPower>("Hallucination");
                    break;
                case NegativeEffect.TurnPlayPain1:
                    AddPower<PainSurgePower>("Pain");
                    break;
                case NegativeEffect.NoDrawThisTurn:
                    AddPower<NoDrawPower>("NoDraw");
                    break;
                case NegativeEffect.BuffEnemiesStr1:
                    AddPower<StrengthPower>("Strength");
                    break;
                case NegativeEffect.LoseHp9:
                    AddPower<LifeErosionPower>("LifeErosion");
                    break;
            }
        }

        CollectPosTips(_pos1, _pos1Flag);
        if (_posCount == 2) CollectPosTips(_pos2, _pos2Flag);
        CollectNegTips(_neg1);
        if (_negCount == 2) CollectNegTips(_neg2);

        foreach (var tip in tips)
        {
            yield return tip;
        }
    }

    private string FormatLiveVar(DynamicVar varModel)
    {
        var baseVal = varModel.IntValue;
        var previewVal = IsMutable
            ? (int)Math.Round(varModel.PreviewValue, MidpointRounding.AwayFromZero)
            : baseVal;

        if (previewVal > baseVal) return $"[green]{previewVal}[/green]";
        if (previewVal < baseVal) return $"[red]{previewVal}[/red]";
        return previewVal.ToString();
    }

    protected override void AddExtraArgsToDescription(LocString description)
    {
        var isZhs = LocManager.Instance.Language is "zhs" or "zht";
        if (!_hasRolled)
        {
            description.Add("Body", isZhs
                ? "按评分平衡规则，随机拼接 1~2 个正面词条与 1~2 个负面词条。"
                : "Stitched dynamically from balanced positive and negative effects.");
            return;
        }

        var dmgText = FormatLiveVar(DynamicVars.Damage);
        var blkText = FormatLiveVar(DynamicVars.Block);
        var sb = new StringBuilder();

        sb.Append(isZhs
            ? FormatPositiveZhs(_pos1, _pos1Val, _pos1Hits, _pos1Flag, dmgText, blkText)
            : FormatPositiveEng(_pos1, _pos1Val, _pos1Hits, _pos1Flag, dmgText, blkText));

        if (_posCount == 2)
        {
            sb.Append('\n');
            sb.Append(isZhs
                ? FormatPositiveZhs(_pos2, _pos2Val, _pos2Hits, _pos2Flag, dmgText, blkText)
                : FormatPositiveEng(_pos2, _pos2Val, _pos2Hits, _pos2Flag, dmgText, blkText));
        }

        sb.Append('\n');
        sb.Append(isZhs ? FormatNegativeZhs(_neg1) : FormatNegativeEng(_neg1));

        if (_negCount == 2)
        {
            sb.Append('\n');
            sb.Append(isZhs ? FormatNegativeZhs(_neg2) : FormatNegativeEng(_neg2));
        }

        description.Add("Body", sb.ToString());
    }

    private static string FormatPositiveZhs(
        PositiveEffect p,
        int val,
        int hits,
        bool flag,
        string dmg,
        string blk) => p switch
    {
        PositiveEffect.VoidShatter => $"移除目标全部[gold]格挡[/gold]，造成 {dmg} 点伤害。",
        PositiveEffect.CataclysmVolley => $"对随机敌人造成 {dmg} 点伤害 {hits} 次。",
        PositiveEffect.AstralBarrage => $"对所有敌人造成 {dmg} 点伤害，给予 2 层[gold]易伤[/gold]。",
        PositiveEffect.CausalExecution => $"造成 {dmg} 点伤害；若目标生命 ≤ 50%，额外造成 2 次等量伤害。",
        PositiveEffect.SoulOverdrive => $"回复 {val} 点[gold]环位[/gold]，下一张[gold]法术[/gold]环位消耗变为 0。",
        PositiveEffect.FatalAllure => $"给予所有敌人 {val} 点[gold]魅惑[/gold]，并随机改变 1 名敌人的意图。",
        PositiveEffect.TimeRift => flag ? "获得 1 层[gold]无实体[/gold]。" : "获得 2 层[gold]缓冲[/gold]。",
        PositiveEffect.MetamagicFrenzy => "同时获得孪生、瞬发、远程[gold]超魔法[/gold]各 1 层。",
        PositiveEffect.WeaveCollapse => "本回合手牌中所有牌能量消耗变为 0。",
        PositiveEffect.BloodAltar => $"获得 {val} 点能量，抽 {val} 张牌。",
        PositiveEffect.DoomHerald => $"给予目标 {val} 点[gold]灾厄[/gold]和 2 层[gold]虚弱[/gold]。",
        PositiveEffect.AegisSingularity => $"获得 {blk} 点[gold]格挡[/gold]和 1 层[gold]残影[/gold]。",
        PositiveEffect.EntropicCloning => "随机复制手牌中 1 张其他牌 2 张（本回合 0 费）。",
        PositiveEffect.WildTempest => "获得 2 点[gold]幸运[/gold]，[gold]狂野[/gold] 2。",
        PositiveEffect.CharismaSurge => $"获得 {val} 点[gold]魅力[/gold]。",
        PositiveEffect.DoubleDamage => "本回合你的攻击造成双倍伤害。",
        PositiveEffect.BurstNextSkill => "本回合下一张技能牌额外打出 1 次。",
        PositiveEffect.EnergyFlood => $"获得 {val} 点能量。",
        PositiveEffect.MassUpgradeHand => "[gold]升级[/gold]你手牌中的所有牌。",
        PositiveEffect.HandReforge => "丢弃其他手牌，抽等量 +2 张牌。",
        PositiveEffect.MassDebuff => $"给予所有敌人 {val} 层[gold]虚弱[/gold]和 {val} 层[gold]易伤[/gold]。",
        PositiveEffect.FullSlotRefill => "将[gold]环位[/gold]补满至当前上限。",
        PositiveEffect.CrossClassHeist => "将 2 张其他职业随机稀有牌加入手牌（本回合 0 费）。",
        PositiveEffect.StatAscension => flag ? $"获得 {val} 点[gold]力量[/gold]。" : $"获得 {val} 点[gold]敏捷[/gold]。",
        PositiveEffect.MassCharm => $"给予所有敌人 {val} 点[gold]魅惑[/gold]。",
        PositiveEffect.WildAftershock => "抽 2 张牌，[gold]狂野[/gold] 1。",
        PositiveEffect.HandResonance => "每有 1 张其他手牌，回复 1 [gold]环位[/gold]并获 3 [gold]格挡[/gold]。",
        PositiveEffect.ExecuteExtraTurn => "若本回合有敌人死亡，获得 1 个[gold]额外回合[/gold]。",
        PositiveEffect.ZeroCostBlessing => "本场战斗使至多 2 张其他手牌耗能变为 0。",
        PositiveEffect.TimeDilation => "本回合结束后获得 1 个[gold]额外回合[/gold]。",
        _ => string.Empty
    };

    private static string FormatPositiveEng(
        PositiveEffect p,
        int val,
        int hits,
        bool flag,
        string dmg,
        string blk) => p switch
    {
        PositiveEffect.VoidShatter => $"Strip all [gold]Block[/gold], deal {dmg} damage.",
        PositiveEffect.CataclysmVolley => $"Deal {dmg} dmg to random enemies {hits} times.",
        PositiveEffect.AstralBarrage => $"Deal {dmg} dmg and apply 2 [gold]Vulnerable[/gold] to ALL.",
        PositiveEffect.CausalExecution => $"Deal {dmg} dmg; hit twice more if HP ≤ 50%.",
        PositiveEffect.SoulOverdrive => $"Recover {val} [gold]Slots[/gold]. Next [gold]Spell[/gold] costs 0 [gold]Slots[/gold].",
        PositiveEffect.FatalAllure => $"Apply {val} [gold]Charm[/gold] to ALL. Swap 1 intent.",
        PositiveEffect.TimeRift => flag ? "Gain 1 [gold]Intangible[/gold]." : "Gain 2 [gold]Buffer[/gold].",
        PositiveEffect.MetamagicFrenzy => "Gain 1 Twinned, Quickened, Distant [gold]Metamagic[/gold].",
        PositiveEffect.WeaveCollapse => "Set hand cards' Energy cost to 0 this turn.",
        PositiveEffect.BloodAltar => $"Gain {val} Energy and draw {val} cards.",
        PositiveEffect.DoomHerald => $"Apply {val} [gold]Doom[/gold] and 2 [gold]Weak[/gold].",
        PositiveEffect.AegisSingularity => $"Gain {blk} [gold]Block[/gold] and 1 [gold]Blur[/gold].",
        PositiveEffect.EntropicCloning => "Copy a random other hand card ×2 (0 this turn).",
        PositiveEffect.WildTempest => "Gain 2 [gold]Luck[/gold]. [gold]Wild[/gold] 2.",
        PositiveEffect.CharismaSurge => $"Gain {val} [gold]Charisma[/gold].",
        PositiveEffect.DoubleDamage => "Attacks deal double damage this turn.",
        PositiveEffect.BurstNextSkill => "Your next Skill plays twice this turn.",
        PositiveEffect.EnergyFlood => $"Gain {val} Energy.",
        PositiveEffect.MassUpgradeHand => "[gold]Upgrade[/gold] ALL cards in hand.",
        PositiveEffect.HandReforge => "Discard other hand cards; draw that many +2.",
        PositiveEffect.MassDebuff => $"Apply {val} [gold]Weak[/gold] and {val} [gold]Vulnerable[/gold] to ALL.",
        PositiveEffect.FullSlotRefill => "Refill [gold]Spell Slots[/gold] to max.",
        PositiveEffect.CrossClassHeist => "Add 2 Rare cards from other classes (0 this turn).",
        PositiveEffect.StatAscension => flag ? $"Gain {val} [gold]Strength[/gold]." : $"Gain {val} [gold]Dexterity[/gold].",
        PositiveEffect.MassCharm => $"Apply {val} [gold]Charm[/gold] to ALL enemies.",
        PositiveEffect.WildAftershock => "Draw 2 cards. [gold]Wild[/gold] 1.",
        PositiveEffect.HandResonance => "+1 [gold]Slot[/gold] and +3 [gold]Block[/gold] per other hand card.",
        PositiveEffect.ExecuteExtraTurn => "If an enemy dies this turn, take an [gold]extra turn[/gold].",
        PositiveEffect.ZeroCostBlessing => "Make up to 2 other hand cards cost 0 this combat.",
        PositiveEffect.TimeDilation => "Take an [gold]extra turn[/gold] after this turn.",
        _ => string.Empty
    };

    private static string FormatNegativeZhs(NegativeEffect n) => n switch
    {
        NegativeEffect.SelfWeak1 => "[red]负面[/red]：获得 1 层[gold]虚弱[/gold]。",
        NegativeEffect.AddSlimed1 => "[red]负面[/red]：向弃牌堆加入 1 张粘液。",
        NegativeEffect.LoseHp3 => "[red]负面[/red]：失去 3 点生命。",
        NegativeEffect.SelfFrail2 => "[red]负面[/red]：获得 2 层[gold]脆弱[/gold]。",
        NegativeEffect.LoseSlots1 => "[red]负面[/red]：失去 1 点[gold]环位[/gold]。",
        NegativeEffect.SelfVuln1 => "[red]负面[/red]：获得 1 层[gold]易伤[/gold]。",
        NegativeEffect.LoseHp5 => "[red]负面[/red]：失去 5 点生命。",
        NegativeEffect.NextTurnDrawMinus1 => "[red]负面[/red]：下回合少抽 1 张牌。",
        NegativeEffect.NextCardCostPlus1 => "[red]负面[/red]：下一张牌耗能 +1。",
        NegativeEffect.DiscardRandom2 => "[red]负面[/red]：随机丢弃 2 张其他手牌。",
        NegativeEffect.TurnPlayPain1 => "[red]负面[/red]：本回合每打出一张牌，失去 1 点生命。",
        NegativeEffect.ShuffleStatus2 => "[red]负面[/red]：向弃牌堆加入 2 张随机状态牌。",
        NegativeEffect.LoseSlots2 => "[red]负面[/red]：失去 2 点[gold]环位[/gold]。",
        NegativeEffect.LoseHp7 => "[red]负面[/red]：失去 6 点生命。",
        NegativeEffect.NoDrawThisTurn => "[red]负面[/red]：本回合无法再抽牌。",
        NegativeEffect.SelfVuln2 => "[red]负面[/red]：获得 2 层[gold]易伤[/gold]。",
        NegativeEffect.BuffEnemiesStr1 => "[red]负面[/red]：所有敌人获得 1 点[gold]力量[/gold]。",
        NegativeEffect.NextTurnDrawMinus2 => "[red]负面[/red]：下回合少抽 2 张牌。",
        NegativeEffect.LoseHp9 => "[red]负面[/red]：下回合开始时，失去 9 点生命。",
        NegativeEffect.HandCostPlus1Two => "[red]负面[/red]：随机使 2 张其他手牌本回合耗能 +1。",
        _ => string.Empty
    };

    private static string FormatNegativeEng(NegativeEffect n) => n switch
    {
        NegativeEffect.SelfWeak1 => "[red]Drawback[/red]: Gain 1 [gold]Weak[/gold].",
        NegativeEffect.AddSlimed1 => "[red]Drawback[/red]: Add 1 Slimed to discard.",
        NegativeEffect.LoseHp3 => "[red]Drawback[/red]: Lose 3 HP.",
        NegativeEffect.SelfFrail2 => "[red]Drawback[/red]: Gain 2 [gold]Frail[/gold].",
        NegativeEffect.LoseSlots1 => "[red]Drawback[/red]: Lose 1 [gold]Spell Slot[/gold].",
        NegativeEffect.SelfVuln1 => "[red]Drawback[/red]: Gain 1 [gold]Vulnerable[/gold].",
        NegativeEffect.LoseHp5 => "[red]Drawback[/red]: Lose 5 HP.",
        NegativeEffect.NextTurnDrawMinus1 => "[red]Drawback[/red]: Draw 1 fewer next turn.",
        NegativeEffect.NextCardCostPlus1 => "[red]Drawback[/red]: Next card costs +1.",
        NegativeEffect.DiscardRandom2 => "[red]Drawback[/red]: Discard 2 random other cards.",
        NegativeEffect.TurnPlayPain1 => "[red]Drawback[/red]: Lose 1 HP per card played this turn.",
        NegativeEffect.ShuffleStatus2 => "[red]Drawback[/red]: Add 2 random Status cards to discard.",
        NegativeEffect.LoseSlots2 => "[red]Drawback[/red]: Lose 2 [gold]Spell Slots[/gold].",
        NegativeEffect.LoseHp7 => "[red]Drawback[/red]: Lose 6 HP.",
        NegativeEffect.NoDrawThisTurn => "[red]Drawback[/red]: Cannot draw more this turn.",
        NegativeEffect.SelfVuln2 => "[red]Drawback[/red]: Gain 2 [gold]Vulnerable[/gold].",
        NegativeEffect.BuffEnemiesStr1 => "[red]Drawback[/red]: ALL enemies gain 1 [gold]Strength[/gold].",
        NegativeEffect.NextTurnDrawMinus2 => "[red]Drawback[/red]: Draw 2 fewer next turn.",
        NegativeEffect.LoseHp9 => "[red]Drawback[/red]: At the start of next turn, lose 9 HP.",
        NegativeEffect.HandCostPlus1Two => "[red]Drawback[/red]: 2 random hand cards cost +1 this turn.",
        _ => string.Empty
    };

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not CombatState combat) return;

        await ExecutePositiveAsync(choiceContext, cardPlay, combat, _pos1, _pos1Val, _pos1Hits, _pos1Flag);
        if (Owner.Creature.IsDead || CombatManager.Instance.IsOverOrEnding) return;

        if (_posCount == 2)
        {
            await ExecutePositiveAsync(choiceContext, cardPlay, combat, _pos2, _pos2Val, _pos2Hits, _pos2Flag);
            if (Owner.Creature.IsDead || CombatManager.Instance.IsOverOrEnding) return;
        }

        await ExecuteNegativeAsync(choiceContext, combat, _neg1);
        if (Owner.Creature.IsDead || CombatManager.Instance.IsOverOrEnding) return;

        if (_negCount == 2)
        {
            await ExecuteNegativeAsync(choiceContext, combat, _neg2);
        }
    }

    private async Task ExecutePositiveAsync(
        PlayerChoiceContext choiceContext,
        CardPlay cardPlay,
        CombatState combat,
        PositiveEffect effect,
        int val,
        int hits,
        bool flag)
    {
        var target = cardPlay.Target;

        switch (effect)
        {
            case PositiveEffect.VoidShatter:
                if (target != null && target.IsAlive)
                {
                    if (target.Block > 0)
                    {
                        await CreatureCmd.LoseBlock(choiceContext, target, target.Block, Owner.Creature);
                    }
                    if (target.IsAlive)
                    {
                        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                            .FromCard(this, cardPlay)
                            .Targeting(target)
                            .WithHitFx("vfx/vfx_attack_slash")
                            .Execute(choiceContext);
                    }
                }
                break;

            case PositiveEffect.CataclysmVolley:
                if (combat.HittableEnemies.Count > 0)
                {
                    await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                        .WithHitCount(hits)
                        .FromCard(this, cardPlay)
                        .TargetingRandomOpponents(combat, allowDuplicates: true)
                        .WithHitFx("vfx/vfx_attack_slash")
                        .Execute(choiceContext);
                }
                break;

            case PositiveEffect.AstralBarrage:
                if (combat.HittableEnemies.Count > 0)
                {
                    await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                        .FromCard(this, cardPlay)
                        .TargetingAllOpponents(combat)
                        .WithHitFx("vfx/vfx_attack_slash")
                        .Execute(choiceContext);

                    foreach (var enemy in combat.HittableEnemies.ToList())
                    {
                        if (enemy.IsAlive)
                        {
                            await PowerCmd.Apply<VulnerablePower>(choiceContext, enemy, 2m, Owner.Creature, this);
                        }
                    }
                }
                break;

            case PositiveEffect.CausalExecution:
                if (target != null && target.IsAlive)
                {
                    var totalHits = target.MaxHp > 0 && target.CurrentHp * 2 <= target.MaxHp ? 3 : 1;
                    await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
                        .WithHitCount(totalHits)
                        .FromCard(this, cardPlay)
                        .Targeting(target)
                        .WithHitFx("vfx/vfx_attack_slash")
                        .Execute(choiceContext);
                }
                break;

            case PositiveEffect.SoulOverdrive:
                if (CustomResources<SpellSlotResource>.TryGet(Owner.PlayerCombatState, out var slots))
                {
                    slots.ModifyAmount(val);
                }
                await PowerCmd.Apply<ConsumeSoulPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                break;

            case PositiveEffect.FatalAllure:
                foreach (var enemy in combat.HittableEnemies.ToList())
                {
                    if (enemy.IsAlive)
                    {
                        await CharmPower.ApplyCharmAsync(choiceContext, enemy, val, Owner.Creature, this);
                    }
                }

                var aliveEnemies = combat.HittableEnemies.Where(e => e.IsAlive).ToList();
                if (aliveEnemies.Count > 0)
                {
                    var picked = aliveEnemies[Owner.RunState.Rng.CombatCardGeneration.NextInt(aliveEnemies.Count)];
                    await Suggestion.TryRandomizeIntentAsync(picked, Owner);
                }
                break;

            case PositiveEffect.TimeRift:
                if (flag)
                {
                    await PowerCmd.Apply<IntangiblePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                }
                else
                {
                    await PowerCmd.Apply<BufferPower>(choiceContext, Owner.Creature, 2m, Owner.Creature, this);
                }
                break;

            case PositiveEffect.MetamagicFrenzy:
                await PowerCmd.Apply<TwinnedMetamagicPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                await PowerCmd.Apply<QuickenedMetamagicPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                await PowerCmd.Apply<DistantMetamagicPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                break;

            case PositiveEffect.WeaveCollapse:
                foreach (var c in Owner.PlayerCombatState?.Hand.Cards ?? [])
                {
                    if (c != this && !c.EnergyCost.CostsX)
                    {
                        c.SetToFreeThisTurn();
                    }
                }
                break;

            case PositiveEffect.BloodAltar:
                await PlayerCmd.GainEnergy(val, Owner);
                await CardPileCmd.Draw(choiceContext, val, Owner);
                break;

            case PositiveEffect.DoomHerald:
                if (target != null && target.IsAlive)
                {
                    await PowerCmd.Apply<DoomPower>(choiceContext, target, val, Owner.Creature, this);
                    if (target.IsAlive)
                    {
                        await PowerCmd.Apply<WeakPower>(choiceContext, target, 2m, Owner.Creature, this);
                    }
                }
                break;

            case PositiveEffect.AegisSingularity:
                await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
                await PowerCmd.Apply<BlurPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                break;

            case PositiveEffect.EntropicCloning:
            {
                var candidates = Owner.PlayerCombatState?.Hand.Cards
                    .Where(c => c != this)
                    .ToList();
                if (candidates != null && candidates.Count > 0)
                {
                    var picked = candidates[Owner.RunState.Rng.CombatCardGeneration.NextInt(candidates.Count)];
                    for (var c = 0; c < 2; c++)
                    {
                        var clone = combat.CloneCard(picked);
                        clone.SetToFreeThisTurn();
                        await CardPileCmd.AddGeneratedCardToCombat(clone, PileType.Hand, Owner);
                    }
                }
                break;
            }

            case PositiveEffect.WildTempest:
                await PowerCmd.Apply<LuckPower>(choiceContext, Owner.Creature, 2m, Owner.Creature, this);
                WildMagicSurge.QueueWild(Owner, 2, 0, this);
                break;

            case PositiveEffect.CharismaSurge:
                await PowerCmd.Apply<CharismaPower>(choiceContext, Owner.Creature, val, Owner.Creature, this);
                break;

            case PositiveEffect.DoubleDamage:
                await PowerCmd.Apply<DoubleDamagePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                break;

            case PositiveEffect.BurstNextSkill:
                await PowerCmd.Apply<BurstPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                break;

            case PositiveEffect.EnergyFlood:
                await PlayerCmd.GainEnergy(val, Owner);
                break;

            case PositiveEffect.MassUpgradeHand:
                foreach (var c in Owner.PlayerCombatState?.Hand.Cards.Where(c => c != this && c.IsUpgradable).ToList() ?? [])
                {
                    if (c.Pile?.Type == PileType.Hand && c.IsUpgradable)
                    {
                        CardCmd.Upgrade(c);
                    }
                }
                break;

            case PositiveEffect.HandReforge:
            {
                var toDiscard = Owner.PlayerCombatState?.Hand.Cards.Where(c => c != this).ToList();
                var discarded = 0;
                if (toDiscard != null)
                {
                    foreach (var c in toDiscard)
                    {
                        if (c.Pile?.Type == PileType.Hand)
                        {
                            await CardCmd.Discard(choiceContext, c);
                            discarded++;
                        }
                    }
                }
                await CardPileCmd.Draw(choiceContext, discarded + 2, Owner);
                break;
            }

            case PositiveEffect.MassDebuff:
                foreach (var enemy in combat.HittableEnemies.ToList())
                {
                    if (!enemy.IsAlive) continue;
                    await PowerCmd.Apply<WeakPower>(choiceContext, enemy, val, Owner.Creature, this);
                    if (enemy.IsAlive)
                    {
                        await PowerCmd.Apply<VulnerablePower>(choiceContext, enemy, val, Owner.Creature, this);
                    }
                }
                break;

            case PositiveEffect.FullSlotRefill:
                if (CustomResources<SpellSlotResource>.TryGet(Owner.PlayerCombatState, out var fullSlots)
                    && fullSlots.Amount < fullSlots.EffectiveMaxSlots)
                {
                    fullSlots.ModifyAmount(fullSlots.EffectiveMaxSlots - fullSlots.Amount);
                }
                break;

            case PositiveEffect.CrossClassHeist:
                for (var i = 0; i < 2; i++)
                {
                    var canonical = WildMagicSurge.PickRandomFromOtherCharacters(Owner, null, CardRarity.Rare);
                    if (canonical == null) break;

                    var created = combat.CreateCard(canonical, Owner);
                    created.SetToFreeThisTurn();
                    await CardPileCmd.AddGeneratedCardToCombat(created, PileType.Hand, Owner);
                }
                break;

            case PositiveEffect.StatAscension:
                if (flag)
                {
                    await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, val, Owner.Creature, this);
                }
                else
                {
                    await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, val, Owner.Creature, this);
                }
                break;

            case PositiveEffect.MassCharm:
                foreach (var enemy in combat.HittableEnemies.ToList())
                {
                    if (enemy.IsAlive)
                    {
                        await CharmPower.ApplyCharmAsync(choiceContext, enemy, val, Owner.Creature, this);
                    }
                }
                break;

            case PositiveEffect.WildAftershock:
                await CardPileCmd.Draw(choiceContext, 2m, Owner);
                WildMagicSurge.QueueWild(Owner, 1, 0, this);
                break;

            case PositiveEffect.HandResonance:
            {
                var otherCount = Owner.PlayerCombatState?.Hand.Cards.Count(c => c != this) ?? 0;
                if (otherCount > 0)
                {
                    if (CustomResources<SpellSlotResource>.TryGet(Owner.PlayerCombatState, out var handSlots))
                    {
                        handSlots.ModifyAmount(otherCount);
                    }
                    await CreatureCmd.GainBlock(Owner.Creature, otherCount * 3m, ValueProp.Unpowered, null);
                }
                break;
            }

            case PositiveEffect.ExecuteExtraTurn:
                if (HasAnyEnemyDiedThisTurn(combat))
                {
                    await PowerCmd.Apply<ModExtraTurnPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                }
                else
                {
                    await PowerCmd.Apply<ExecuteExtraTurnPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                }
                break;

            case PositiveEffect.ZeroCostBlessing:
            {
                var candidates = Owner.PlayerCombatState?.Hand.Cards
                    .Where(c => c != this && !c.EnergyCost.CostsX && c.EnergyCost.GetResolved() > 0)
                    .ToList();
                if (candidates != null && candidates.Count > 0)
                {
                    var rng = Owner.RunState.Rng.CombatCardGeneration;
                    var count = Math.Min(2, candidates.Count);
                    for (var i = 0; i < count; i++)
                    {
                        var idx = rng.NextInt(candidates.Count);
                        candidates[idx].SetToFreeThisCombat();
                        candidates.RemoveAt(idx);
                    }
                }
                break;
            }

            case PositiveEffect.TimeDilation:
                await PowerCmd.Apply<ModExtraTurnPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                break;
        }
    }

    private async Task ExecuteNegativeAsync(
        PlayerChoiceContext choiceContext,
        CombatState combat,
        NegativeEffect effect)
    {
        switch (effect)
        {
            case NegativeEffect.SelfWeak1:
                await PowerCmd.Apply<WeakPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                break;

            case NegativeEffect.AddSlimed1:
            {
                var slimed = combat.CreateCard<Slimed>(Owner);
                await CardPileCmd.AddGeneratedCardToCombat(slimed, PileType.Discard, Owner);
                break;
            }

            case NegativeEffect.LoseHp3:
                await CreatureCmd.Damage(choiceContext, Owner.Creature, 3m, ValueProp.Unblockable | ValueProp.Unpowered, Owner.Creature);
                break;

            case NegativeEffect.SelfFrail2:
                await PowerCmd.Apply<FrailPower>(choiceContext, Owner.Creature, 2m, Owner.Creature, this);
                break;

            case NegativeEffect.LoseSlots1:
                if (CustomResources<SpellSlotResource>.TryGet(Owner.PlayerCombatState, out var s1))
                {
                    s1.LoseSlotsWithoutSpendTracking(1);
                }
                break;

            case NegativeEffect.SelfVuln1:
                await PowerCmd.Apply<VulnerablePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                break;

            case NegativeEffect.LoseHp5:
                await CreatureCmd.Damage(choiceContext, Owner.Creature, 5m, ValueProp.Unblockable | ValueProp.Unpowered, Owner.Creature);
                break;

            case NegativeEffect.NextTurnDrawMinus1:
                await PowerCmd.Apply<ClumsySurgePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                break;

            case NegativeEffect.NextCardCostPlus1:
                await PowerCmd.Apply<HallucinationPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                break;

            case NegativeEffect.DiscardRandom2:
            {
                var hand = Owner.PlayerCombatState?.Hand.Cards.Where(c => c != this).ToList();
                if (hand != null && hand.Count > 0)
                {
                    var rng = Owner.RunState.Rng.CombatCardGeneration;
                    var count = Math.Min(2, hand.Count);
                    for (var i = 0; i < count; i++)
                    {
                        var idx = rng.NextInt(hand.Count);
                        var picked = hand[idx];
                        hand.RemoveAt(idx);
                        if (picked.Pile?.Type == PileType.Hand)
                        {
                            await CardCmd.Discard(choiceContext, picked);
                        }
                    }
                }
                break;
            }

            case NegativeEffect.TurnPlayPain1:
                await PowerCmd.Apply<PainSurgePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                break;

            case NegativeEffect.ShuffleStatus2:
            {
                var statusPool = ModelDb.CardPool<StatusCardPool>();
                for (var i = 0; i < 2; i++)
                {
                    var canonical = WildMagicSurge.PickRandomFromPool(statusPool, Owner);
                    if (canonical == null) break;

                    var status = combat.CreateCard(canonical, Owner);
                    await CardPileCmd.AddGeneratedCardToCombat(status, PileType.Discard, Owner);
                }
                break;
            }

            case NegativeEffect.LoseSlots2:
                if (CustomResources<SpellSlotResource>.TryGet(Owner.PlayerCombatState, out var s2))
                {
                    s2.LoseSlotsWithoutSpendTracking(2);
                }
                break;

            case NegativeEffect.LoseHp7:
                await CreatureCmd.Damage(choiceContext, Owner.Creature, 6m, ValueProp.Unblockable | ValueProp.Unpowered, Owner.Creature);
                break;

            case NegativeEffect.NoDrawThisTurn:
                await PowerCmd.Apply<NoDrawPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                break;

            case NegativeEffect.SelfVuln2:
                await PowerCmd.Apply<VulnerablePower>(choiceContext, Owner.Creature, 2m, Owner.Creature, this);
                break;

            case NegativeEffect.BuffEnemiesStr1:
                foreach (var enemy in combat.HittableEnemies.ToList())
                {
                    if (enemy.IsAlive)
                    {
                        await PowerCmd.Apply<StrengthPower>(choiceContext, enemy, 1m, Owner.Creature, this);
                    }
                }
                break;

            case NegativeEffect.NextTurnDrawMinus2:
                await PowerCmd.Apply<ClumsySurgePower>(choiceContext, Owner.Creature, 2m, Owner.Creature, this);
                break;

            case NegativeEffect.LoseHp9:
                await PowerCmd.Apply<LifeErosionPower>(choiceContext, Owner.Creature, 9m, Owner.Creature, this);
                break;

            case NegativeEffect.HandCostPlus1Two:
            {
                var candidates = Owner.PlayerCombatState?.Hand.Cards
                    .Where(c => c != this && !c.EnergyCost.CostsX)
                    .ToList();
                if (candidates != null && candidates.Count > 0)
                {
                    var rng = Owner.RunState.Rng.CombatCardGeneration;
                    var count = Math.Min(2, candidates.Count);
                    for (var i = 0; i < count; i++)
                    {
                        var idx = rng.NextInt(candidates.Count);
                        candidates[idx].EnergyCost.AddThisTurn(1, false);
                        candidates.RemoveAt(idx);
                    }
                }
                break;
            }
        }
    }

    private void UpgradeSinglePositive(PositiveEffect effect, ref int val)
    {
        switch (effect)
        {
            case PositiveEffect.VoidShatter:
            case PositiveEffect.AstralBarrage:
            case PositiveEffect.FatalAllure:
            case PositiveEffect.DoomHerald:
            case PositiveEffect.AegisSingularity:
                val += 6;
                break;
            case PositiveEffect.CausalExecution:
            case PositiveEffect.CharismaSurge:
            case PositiveEffect.MassCharm:
                val += 4;
                break;
            case PositiveEffect.CataclysmVolley:
            case PositiveEffect.SoulOverdrive:
                val += 2;
                break;
            case PositiveEffect.BloodAltar:
            case PositiveEffect.EnergyFlood:
            case PositiveEffect.MassDebuff:
            case PositiveEffect.StatAscension:
                val += 1;
                break;
        }

        if (Positives[effect].IsAttack && val > 0)
        {
            DynamicVars.Damage.BaseValue = val;
        }
        if (effect == PositiveEffect.AegisSingularity && val > 0)
        {
            DynamicVars.Block.BaseValue = val;
        }
    }

    protected override void OnUpgrade()
    {
        if (!_hasRolled) return;

        UpgradeSinglePositive(_pos1, ref _pos1Val);
        if (_posCount == 2)
        {
            UpgradeSinglePositive(_pos2, ref _pos2Val);
        }
    }
}

/// <summary>
/// 记录本回合是否有任意敌人死亡，以支持先击杀敌人再打出「处决」的场景。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterDeath))]
internal static class EntropicStitchEnemyDeathTrackerPatch
{
    [HarmonyPostfix]
    private static void Postfix(ICombatState combatState, Creature creature, bool wasRemovalPrevented)
    {
        if (wasRemovalPrevented || creature.Side != CombatSide.Enemy) return;

        EntropicStitch.LastAnyEnemyDeathCombat = combatState;
        EntropicStitch.LastAnyEnemyDeathRound = combatState.RoundNumber;
    }
}
