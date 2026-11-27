using System.Runtime.CompilerServices;
using BaseLib.Hooks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Cards;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 魅惑（Charm）：好感度进度机制。
/// - 前 60% 最大生命中，每达到 10% 最大生命的魅惑值，该敌人每回合对你造成的第一次攻击伤害 -1（10% 减 1、20% 减 2……至多 60% 减 6）。
/// - 动摇（魅惑 ≥ 30% 最大生命）：阶段阈值不变（此时首击伤害 -3，并触发卡牌动摇联动）。
/// - 倾心（魅惑 ≥ 60% 最大生命）：阶段阈值不变（此时首击伤害 -6，同时仍视为动摇）。
/// - 感化（魅惑 ≥ 当前生命值）：使该敌人离场（通过 CreatureCmd.Kill(force: false) 结算，正确兼容异蛙寄生虫、多阶段 Boss 等亡语/转阶段机制，并保留正常战后奖励）。
/// - 每受到一张非魅惑攻击牌的攻击时，最多减少 3 点魅惑值（附带魅惑效果的攻击牌豁免）。
/// </summary>
public sealed class CharmPower : WildSorcererPower
{
    public const string ReductionVarName = "Reduction";
    public const int WaveringReduction = 3;
    public const int SmittenReduction = 6;
    public const int MaxFirstHitReduction = 6;
    public const int AttackCharmLoss = 3;

    internal static bool SuppressFirstHitReductionForPreview;

    private readonly Dictionary<Creature, int> _contributions = [];
    private readonly HashSet<(Creature Dealer, CardModel Card)> _penalizedAttackCards = [];
    private readonly HashSet<Creature> _usedFirstHitReductionTargetsThisTurn = [];
    private bool _sparedTriggered;

    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(ReductionVarName, 0m)
    ];

    public const int BaseThresholdHpCap = 300;

    public static int GetCharmAmount(Creature? creature)
    {
        if (creature == null) return 0;
        return creature.GetPowerAmount<CharmPower>();
    }

    public static int GetCharmAmount(Creature? target, Creature? source)
    {
        if (target == null || source == null) return 0;
        return target.GetPower<CharmPower>()?.GetContribution(source) ?? 0;
    }

    internal void AddContribution(Creature? applier, int amount)
    {
        if (applier == null || amount <= 0) return;
        _contributions[applier] = _contributions.GetValueOrDefault(applier) + amount;
    }

    internal void DeductContribution(Creature? dealer, int loss)
    {
        if (dealer == null || loss <= 0) return;
        if (!_contributions.TryGetValue(dealer, out var current)) return;

        var next = current - loss;
        if (next <= 0)
        {
            _contributions.Remove(dealer);
        }
        else
        {
            _contributions[dealer] = next;
        }
    }

    public int GetContribution(Creature? source)
    {
        if (source == null || Amount <= 0) return 0;
        if (_contributions.TryGetValue(source, out var share))
        {
            return Math.Clamp(share, 0, Amount);
        }

        if (_contributions.Count == 0 && Owner?.CombatState?.Players.Count == 1 && source.IsPlayer)
        {
            return Amount;
        }

        return 0;
    }

    internal IReadOnlyList<(Creature Source, int Share)> GetSortedContributors()
    {
        if (Amount <= 0 || Owner == null) return [];

        var list = _contributions
            .Where(kv => kv.Value > 0)
            .Select(kv => (Source: kv.Key, Share: Math.Clamp(kv.Value, 0, Amount)))
            .ToList();

        if (list.Count == 0)
        {
            var fallback = LocalContext.GetMe(Owner.CombatState)?.Creature
                ?? Owner.CombatState?.Players.FirstOrDefault()?.Creature;
            if (fallback != null)
            {
                list.Add((fallback, Amount));
            }
        }

        var players = Owner.CombatState?.Players;
        list.Sort((a, b) =>
        {
            var aIsMe = LocalContext.IsMe(a.Source);
            var bIsMe = LocalContext.IsMe(b.Source);
            if (aIsMe != bIsMe) return aIsMe ? -1 : 1;

            if (players != null)
            {
                var idxA = -1;
                var idxB = -1;
                for (var i = 0; i < players.Count; i++)
                {
                    if (players[i].Creature == a.Source) idxA = i;
                    if (players[i].Creature == b.Source) idxB = i;
                }
                if (idxA != idxB) return idxA.CompareTo(idxB);
            }

            return string.CompareOrdinal(a.Source.Name, b.Source.Name);
        });

        return list;
    }

    /// <summary>
    /// 计算魅惑阶段阈值所采用的有效最大生命值：不超过 300 × 玩家数量。
    /// </summary>
    public static int GetEffectiveThresholdHp(Creature? creature)
    {
        if (creature == null || creature.MaxHp <= 0) return 0;
        var playerCount = Math.Max(1, creature.CombatState?.Players.Count ?? 1);
        var cap = BaseThresholdHpCap * playerCount;
        return Math.Min(creature.MaxHp, cap);
    }

    /// <summary>
    /// 判断给定魅惑值是否达到目标的「动摇」阈值（有效最大生命的 30%，单人至多 90）。
    /// </summary>
    public static bool WouldBeWavering(Creature? creature, int charmAmount)
    {
        var thresholdHp = GetEffectiveThresholdHp(creature);
        return thresholdHp > 0 && charmAmount * 10 >= thresholdHp * 3;
    }

    /// <summary>
    /// 动摇：魅惑 ≥ 30% 有效最大生命（倾心阶段也视为动摇；单人至多 90）。
    /// </summary>
    public static bool IsWavering(Creature? creature)
    {
        return WouldBeWavering(creature, GetCharmAmount(creature));
    }

    public static bool IsWavering(Creature? target, Creature? source)
    {
        return WouldBeWavering(target, GetCharmAmount(target, source));
    }

    /// <summary>
    /// 倾心：魅惑 ≥ 60% 有效最大生命（单人至多 180）。
    /// </summary>
    public static bool IsSmitten(Creature? creature)
    {
        var thresholdHp = GetEffectiveThresholdHp(creature);
        return thresholdHp > 0 && GetCharmAmount(creature) * 10 >= thresholdHp * 6;
    }

    public static bool IsSmitten(Creature? target, Creature? source)
    {
        var thresholdHp = GetEffectiveThresholdHp(target);
        return thresholdHp > 0 && GetCharmAmount(target, source) * 10 >= thresholdHp * 6;
    }

    /// <summary>
    /// 计算每回合首次攻击减伤：有效最大生命值前 60% 中，每满 10% 减 1 点伤害（至多减 6）。
    /// </summary>
    public static int GetFirstHitReduction(Creature? creature)
    {
        var thresholdHp = GetEffectiveThresholdHp(creature);
        if (thresholdHp <= 0) return 0;
        var charm = GetCharmAmount(creature);
        if (charm <= 0) return 0;

        var tiers = (charm * 10) / thresholdHp;
        return Math.Clamp(tiers, 0, MaxFirstHitReduction);
    }

    public static int GetFirstHitReduction(Creature? target, Creature? source)
    {
        var thresholdHp = GetEffectiveThresholdHp(target);
        if (thresholdHp <= 0) return 0;
        var charm = GetCharmAmount(target, source);
        if (charm <= 0) return 0;

        var tiers = (charm * 10) / thresholdHp;
        return Math.Clamp(tiers, 0, MaxFirstHitReduction);
    }

    public int CurrentFirstHitReduction
    {
        get
        {
            var localCreature = Owner?.CombatState != null
                ? LocalContext.GetMe(Owner.CombatState)?.Creature
                : null;
            return localCreature != null
                ? GetFirstHitReduction(Owner, localCreature)
                : GetFirstHitReduction(Owner);
        }
    }

    private void SyncReductionVar()
    {
        DynamicVars[ReductionVarName].BaseValue = CurrentFirstHitReduction;
    }

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        SyncReductionVar();
        RefreshCreatureCharmBar(Owner);
        return Task.CompletedTask;
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (power == this)
        {
            SyncReductionVar();
            RefreshCreatureCharmBar(Owner);
        }
        return Task.CompletedTask;
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        _contributions.Clear();
        _usedFirstHitReductionTargetsThisTurn.Clear();
        _penalizedAttackCards.Clear();
        await base.AfterRemoved(oldOwner);
        RefreshCreatureCharmBar(oldOwner);
    }

    /// <summary>
    /// 统一施加魅惑的入口：叠加 CharmPower，记录各自贡献份额，刷新魅惑条，
    /// 并在达到或超过当前生命值时触发感化离场。
    /// </summary>
    public static async Task ApplyCharmAsync(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        Creature applier,
        CardModel? cardSource)
    {
        if (amount <= 0m || target == null || !target.IsAlive) return;

        var beforeAmount = GetCharmAmount(target);

        await PowerCmd.Apply<CharmPower>(
            choiceContext,
            target,
            amount,
            applier,
            cardSource);

        var appliedPower = target.GetPower<CharmPower>();
        if (appliedPower == null || appliedPower.Owner != target)
        {
            RefreshCreatureCharmBar(target);
            return;
        }

        var actualGain = GetCharmAmount(target) - beforeAmount;
        if (actualGain > 0)
        {
            appliedPower.AddContribution(applier, actualGain);
            appliedPower.SyncReductionVar();
        }

        RefreshCreatureCharmBar(target);

        await CaptivatingPresencePower.NotifyCharmAppliedAsync(applier);
        await appliedPower.CheckAndTriggerSpareAsync();
    }

    public async Task CheckAndTriggerSpareAsync()
    {
        if (_sparedTriggered || Owner == null || !Owner.IsAlive || Owner.CurrentHp <= 0) return;
        if (Amount < Owner.CurrentHp) return;

        _sparedTriggered = true;
        Flash();
        MainFile.Logger.Info($"[CharmPower] {Owner.Name} charmed to threshold ({Amount}/{Owner.CurrentHp}); resolving via CreatureCmd.Kill(force: false).");

        // 使用 CreatureCmd.Kill(force: false) 确保多阶段 Boss、异蛙寄生虫等亡语/转阶段机制及原版战后金币奖励完全正常结算
        await CreatureCmd.Kill(Owner, force: false);

        // 若目标拥有重生/二阶段机制（Kill 后依然存活），清空上一阶段残留的魅惑以便下一阶段重新累计
        if (Owner.IsAlive)
        {
            await PowerCmd.Remove(this);
            RefreshCreatureCharmBar(Owner);
        }
    }

    /// <summary>
    /// 判断卡牌是否豁免“攻击减少魅惑”：
    /// 显式标记 ExemptFromCharmAttackLoss，或自身包含 "Charm" 动态变量的魅惑系卡牌均自动豁免。
    /// </summary>
    public static bool IsCharmExemptCard(CardModel? card)
    {
        if (card == null) return false;
        if (card is WildSorcererCard ws && ws.ExemptFromCharmAttackLoss) return true;
        return card.DynamicVars.ContainsKey("Charm");
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (target != Owner || _sparedTriggered || !Owner.IsAlive) return;

        // 每受到一张非魅惑攻击牌的攻击时，仅扣除攻击者自己贡献的那份魅惑（至多 3 点；未贡献魅惑的队友或自身份额已清零时不扣减；拥有「安抚」或带魅惑的攻击牌豁免）
        var hasCalmEmotions = dealer?.HasPower<CalmEmotionsPower>() == true;
        if (props.HasFlag(ValueProp.Move) && Amount > 0 && dealer != null && !hasCalmEmotions && !IsCharmExemptCard(cardSource))
        {
            var dealerShare = GetContribution(dealer);
            if (dealerShare > 0)
            {
                var shouldPenalize = cardSource == null || _penalizedAttackCards.Add((dealer, cardSource));
                if (shouldPenalize)
                {
                    var loss = Math.Min(Math.Min(dealerShare, AttackCharmLoss), Amount);
                    if (loss > 0)
                    {
                        DeductContribution(dealer, loss);
                        if (loss >= Amount)
                        {
                            await PowerCmd.Remove(this);
                            RefreshCreatureCharmBar(Owner);
                            return;
                        }

                        await PowerCmd.ModifyAmount(choiceContext, this, -loss, dealer, cardSource);
                        SyncReductionVar();
                        RefreshCreatureCharmBar(Owner);
                    }
                }
            }
        }

        // 受击掉血（并扣除攻击导致的魅惑衰减）后，若魅惑值仍达到或超过当前血量，立即感化离场
        if (Owner.IsAlive && Amount >= Owner.CurrentHp)
        {
            await CheckAndTriggerSpareAsync();
        }
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        _penalizedAttackCards.RemoveWhere(pair => pair.Card == cardPlay.Card);
        return Task.CompletedTask;
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IReadOnlyList<Creature> participants,
        ICombatState combatState)
    {
        if (side == Owner.Side)
        {
            _usedFirstHitReductionTargetsThisTurn.Clear();
        }
        else
        {
            _penalizedAttackCards.Clear();
        }

        return Task.CompletedTask;
    }

    public override decimal ModifyDamageAdditive(
        Creature? target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource,
        CardPlay? cardPlay)
    {
        if (dealer == Owner
            && target != null
            && target.Side != Owner.Side
            && !props.HasFlag(ValueProp.Unblockable)
            && !SuppressFirstHitReductionForPreview
            && !_usedFirstHitReductionTargetsThisTurn.Contains(target))
        {
            var reduction = GetFirstHitReduction(Owner, target);
            if (reduction > 0)
            {
                return -reduction;
            }
        }

        return 0m;
    }

    public override Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (dealer == Owner
            && target.Side != Owner.Side
            && !props.HasFlag(ValueProp.Unblockable)
            && !_usedFirstHitReductionTargetsThisTurn.Contains(target)
            && GetFirstHitReduction(Owner, target) > 0)
        {
            _usedFirstHitReductionTargetsThisTurn.Add(target);
            Flash();
        }

        return Task.CompletedTask;
    }

    private static bool _isRefreshingCharmUi;

    public static void RefreshCreatureCharmBar(Creature creature)
    {
        if (_isRefreshingCharmUi || creature == null) return;

        _isRefreshingCharmUi = true;
        try
        {
            var creatureNode = NCombatRoom.Instance?.GetCreatureNode(creature);
            var healthBar = creatureNode?.GetNodeOrNull<NHealthBar>("HealthBar");
            if (healthBar != null && GodotObject.IsInstanceValid(healthBar))
            {
                healthBar.RefreshValues();
            }

            CharmVerticalBarManager.UpdateForCreature(creature);
        }
        catch
        {
            // UI 尚未挂载时安全忽略，后续 RefreshForeground 会自动同步
        }
        finally
        {
            _isRefreshingCharmUi = false;
        }
    }
}

/// <summary>
/// 在怪物血条上直接渲染高对比度樱粉色的魅惑预估条（与红色血条、深紫灾厄、翠绿中毒清晰区分）。
/// </summary>
internal sealed class CharmHealthBarForecastSource : IHealthBarForecastSource
{
    public IEnumerable<HealthBarForecastSegment> GetHealthBarForecastSegments(HealthBarForecastContext context)
    {
        var creature = context.Creature;
        if (creature == null || creature.IsDead || creature.MaxHp <= 0)
        {
            yield break;
        }

        var charm = CharmPower.GetCharmAmount(creature);
        if (charm <= 0)
        {
            yield break;
        }

        yield return new HealthBarForecastSegment(
            Amount: charm,
            Color: new Color("ff8ef2"),
            Direction: HealthBarForecastDirection.FromLeft,
            Order: 10,
            OverlayMaterial: null,
            OverlaySelfModulate: null,
            LeftOriginLayout: HealthBarForecastLeftOriginLayout.OverlapFromOrigin,
            LeftExclusiveZGroup: 0,
            AffectsHpLabel: true);
    }
}

/// <summary>
/// 每次血条前景刷新（受击掉血、治疗、魅惑变化）时，同步刷新怪物右侧竖向魅惑进度条。
/// </summary>
[HarmonyPatch(typeof(NHealthBar), "RefreshForeground")]
internal static class CharmHealthBarPatch
{
    [HarmonyPostfix]
    private static void Postfix(NHealthBar __instance)
    {
        var creature = Traverse.Create(__instance).Field("_creature").GetValue<Creature>();
        if (creature != null)
        {
            CharmVerticalBarManager.UpdateForCreature(creature);
        }
    }
}

/// <summary>
/// 在怪物右侧渲染竖向魅惑进度条（自下而上填充；多人多术士时按各自份额并排独立显示），
/// 并支持鼠标悬停显示各自百分比、阶段、减伤、距离下一阶段及全队感化所需魅惑值。
/// </summary>
internal static class CharmVerticalBarManager
{
    private const string ContainerNodeName = "WildSorcererCharmVerticalBars";
    private const string LegacyBarNodeName = "WildSorcererCharmVerticalBar";
    private const string HoverMetaKey = "hovered";

    private sealed record BarTooltipContext(
        Creature Enemy,
        Creature Source,
        int Share,
        int TotalCharm,
        bool ShowOwnerHeader);

    private static readonly ConditionalWeakTable<Control, BarTooltipContext> BarContexts = new();

    internal static void UpdateForCreature(Creature? creature)
    {
        try
        {
            if (creature == null) return;

            var creatureNode = NCombatRoom.Instance?.GetCreatureNode(creature);
            if (creatureNode == null || !GodotObject.IsInstanceValid(creatureNode)) return;

            var legacyBar = creatureNode.GetNodeOrNull<Control>(LegacyBarNodeName);
            if (legacyBar != null && GodotObject.IsInstanceValid(legacyBar))
            {
                legacyBar.Visible = false;
                NHoverTipSet.Remove(legacyBar);
            }

            var container = creatureNode.GetNodeOrNull<Control>(ContainerNodeName);
            var charmPower = creature.GetPower<CharmPower>();
            var totalCharm = charmPower?.Amount ?? 0;
            var contributors = charmPower?.GetSortedContributors() ?? [];

            if (!creature.IsAlive || creature.MaxHp <= 0 || totalCharm <= 0 || contributors.Count == 0)
            {
                if (container != null && GodotObject.IsInstanceValid(container))
                {
                    container.Visible = false;
                    foreach (var child in container.GetChildren().OfType<Control>())
                    {
                        child.Visible = false;
                        child.SetMeta(HoverMetaKey, false);
                        NHoverTipSet.Remove(child);
                    }
                }
                return;
            }

            var bounds = creatureNode.Hitbox ?? creatureNode.Visuals?.Bounds;
            if (bounds == null || bounds.Size.X <= 1f || bounds.Size.Y <= 1f) return;

            if (container == null || !GodotObject.IsInstanceValid(container))
            {
                container = new Control
                {
                    Name = ContainerNodeName,
                    MouseFilter = Control.MouseFilterEnum.Ignore,
                    ZIndex = 0
                };
                creatureNode.AddChild(container);
            }

            var isMultiBar = contributors.Count > 1;
            var hitWidth = isMultiBar ? 22f : 28f;
            var trackWidth = isMultiBar ? 14f : 18f;
            var pad = isMultiBar ? 2f : 3f;
            var barSpacing = trackWidth + 8f;
            var barHeight = Mathf.Clamp(bounds.Size.Y * 0.80f, 112f, 178f);
            var innerW = trackWidth - pad * 2f;
            var innerH = barHeight - pad * 2f;
            var thresholdHp = CharmPower.GetEffectiveThresholdHp(creature);
            if (thresholdHp <= 0) thresholdHp = creature.MaxHp;
            var showOwnerHeader = (creature.CombatState?.Players.Count ?? 1) > 1;

            container.Visible = true;
            container.Position = new Vector2(
                bounds.Position.X + bounds.Size.X + 10f,
                bounds.Position.Y + (bounds.Size.Y - barHeight) * 0.55f);
            container.Size = new Vector2((contributors.Count - 1) * barSpacing + hitWidth, barHeight);

            var teammateSlot = 0;
            for (var i = 0; i < contributors.Count; i++)
            {
                var (source, share) = contributors[i];
                var barName = $"CharmBar_{i}";
                var bar = container.GetNodeOrNull<Control>(barName);
                if (bar == null || !GodotObject.IsInstanceValid(bar))
                {
                    bar = CreateVerticalBarNode(barName);
                    container.AddChild(bar);
                }

                var isMe = LocalContext.IsMe(source);
                var paletteSlot = !isMultiBar || isMe ? 0 : ++teammateSlot;

                bar.Visible = true;
                bar.Position = new Vector2(i * barSpacing, 0f);
                bar.Size = new Vector2(hitWidth, barHeight);

                var ctx = new BarTooltipContext(creature, source, share, totalCharm, showOwnerHeader);
                BarContexts.Remove(bar);
                BarContexts.Add(bar, ctx);

                var track = bar.GetNodeOrNull<Panel>("Track");
                if (track != null)
                {
                    track.Position = new Vector2((hitWidth - trackWidth) * 0.5f, 0f);
                    track.Size = new Vector2(trackWidth, barHeight);

                    if (track.GetThemeStylebox("panel") is StyleBoxFlat style)
                    {
                        style.BorderColor = paletteSlot switch
                        {
                            0 => new Color(1.0f, 0.60f, 0.94f, 0.88f),
                            1 => new Color(0.55f, 0.91f, 1.0f, 0.90f),
                            _ => new Color(1.0f, 0.85f, 0.47f, 0.90f)
                        };
                    }

                    var ratio = Mathf.Clamp((float)share / thresholdHp, 0f, 1f);
                    var fill = track.GetNodeOrNull<ColorRect>("Fill");
                    if (fill != null)
                    {
                        var fillHeight = innerH * ratio;
                        fill.Position = new Vector2(pad, pad + innerH - fillHeight);
                        fill.Size = new Vector2(innerW, fillHeight);
                        fill.Color = GetStageColor(ratio, paletteSlot);
                    }

                    for (var step = 1; step <= 5; step++)
                    {
                        if (step == 3) continue;
                        var minorTick = track.GetNodeOrNull<ColorRect>($"Tick{step * 10}");
                        if (minorTick != null)
                        {
                            var y = pad + innerH * (1f - step * 0.10f) - 0.75f;
                            minorTick.Position = new Vector2(pad + 1f, y);
                            minorTick.Size = new Vector2(innerW - 2f, 1.5f);
                        }
                    }

                    var tick30 = track.GetNodeOrNull<ColorRect>("Tick30");
                    if (tick30 != null)
                    {
                        tick30.Position = new Vector2(2f, pad + innerH * 0.70f - 1f);
                        tick30.Size = new Vector2(trackWidth - 4f, 2f);
                    }

                    var tick60 = track.GetNodeOrNull<ColorRect>("Tick60");
                    if (tick60 != null)
                    {
                        tick60.Position = new Vector2(2f, pad + innerH * 0.40f - 1f);
                        tick60.Size = new Vector2(trackWidth - 4f, 2f);
                    }

                    var hpMarker = track.GetNodeOrNull<ColorRect>("HpMarker");
                    if (hpMarker != null)
                    {
                        hpMarker.Visible = creature.CurrentHp <= thresholdHp;
                        if (hpMarker.Visible)
                        {
                            var hpRatio = Mathf.Clamp((float)creature.CurrentHp / thresholdHp, 0f, 1f);
                            hpMarker.Position = new Vector2(-2f, pad + innerH * (1f - hpRatio) - 1.5f);
                            hpMarker.Size = new Vector2(trackWidth + 4f, 3f);
                        }
                    }
                }

                if (bar.HasMeta(HoverMetaKey) && bar.GetMeta(HoverMetaKey).AsBool())
                {
                    ShowHoverTip(bar, ctx);
                }
            }

            // 隐藏并清理多余的旧条
            foreach (var child in container.GetChildren().OfType<Control>())
            {
                var nameStr = child.Name.ToString();
                if (nameStr.StartsWith("CharmBar_", StringComparison.Ordinal)
                    && int.TryParse(nameStr["CharmBar_".Length..], out var idx)
                    && idx >= contributors.Count)
                {
                    child.Visible = false;
                    child.SetMeta(HoverMetaKey, false);
                    NHoverTipSet.Remove(child);
                }
            }
        }
        catch
        {
            // UI 尚未挂载或退出战斗时安全忽略
        }
    }

    private static Color GetStageColor(float ratio, int paletteSlot)
    {
        return paletteSlot switch
        {
            0 => ratio >= 0.60f
                ? new Color("ff30b0")
                : ratio >= 0.30f
                    ? new Color("ff5ad2")
                    : new Color("ff8ef2"),
            1 => ratio >= 0.60f
                ? new Color("ff4088")
                : ratio >= 0.30f
                    ? new Color("ff6ea8")
                    : new Color("ff9ec4"),
            _ => ratio >= 0.60f
                ? new Color("a638ff")
                : ratio >= 0.30f
                    ? new Color("c066ff")
                    : new Color("d896ff")
        };
    }

    private static Control CreateVerticalBarNode(string nodeName)
    {
        var root = new Control
        {
            Name = nodeName,
            MouseFilter = Control.MouseFilterEnum.Pass,
            ZIndex = 0
        };
        root.SetMeta(HoverMetaKey, false);

        var track = new Panel
        {
            Name = "Track",
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        track.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.14f, 0.06f, 0.16f, 0.90f),
            BorderColor = new Color(1.0f, 0.60f, 0.94f, 0.85f),
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            BorderWidthTop = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6
        });
        root.AddChild(track);

        var fill = new ColorRect
        {
            Name = "Fill",
            Color = new Color("ff8ef2"),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        track.AddChild(fill);

        for (var step = 1; step <= 5; step++)
        {
            if (step == 3) continue;
            var minorTick = new ColorRect
            {
                Name = $"Tick{step * 10}",
                Color = new Color(1f, 0.90f, 0.96f, 0.35f),
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            track.AddChild(minorTick);
        }

        var tick30 = new ColorRect
        {
            Name = "Tick30",
            Color = new Color(1f, 0.92f, 0.96f, 0.82f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        track.AddChild(tick30);

        var tick60 = new ColorRect
        {
            Name = "Tick60",
            Color = new Color(1f, 0.86f, 0.45f, 0.92f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        track.AddChild(tick60);

        var hpMarker = new ColorRect
        {
            Name = "HpMarker",
            Color = new Color(1f, 1f, 1f, 0.96f),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        track.AddChild(hpMarker);

        root.MouseEntered += () =>
        {
            root.SetMeta(HoverMetaKey, true);
            if (BarContexts.TryGetValue(root, out var ctx))
            {
                ShowHoverTip(root, ctx);
            }
        };

        root.MouseExited += () =>
        {
            root.SetMeta(HoverMetaKey, false);
            NHoverTipSet.Remove(root);
        };

        root.TreeExiting += () =>
        {
            root.SetMeta(HoverMetaKey, false);
            NHoverTipSet.Remove(root);
        };

        return root;
    }

    private static void ShowHoverTip(Control bar, BarTooltipContext ctx)
    {
        if (!GodotObject.IsInstanceValid(bar) || !ctx.Enemy.IsAlive || ctx.Enemy.MaxHp <= 0 || ctx.Share <= 0)
        {
            NHoverTipSet.Remove(bar);
            return;
        }

        var title = new LocString("powers", "WILDSORCERERMOD-CHARM_POWER.title");
        var desc = BuildHoverTipText(ctx.Enemy, ctx.Source, ctx.Share, ctx.TotalCharm, ctx.ShowOwnerHeader);
        var icon = ctx.Enemy.GetPower<CharmPower>()?.Icon;
        var tip = new HoverTip(title, desc, icon);
        var alignment = HoverTip.GetHoverTipAlignment(bar);
        NHoverTipSet.CreateAndShow(bar, tip, alignment);
    }

    private static int NeedForTenths(int maxHp, int tenths) => (maxHp * tenths + 9) / 10;

    private static string BuildHoverTipText(
        Creature enemy,
        Creature source,
        int charm,
        int totalCharm,
        bool showOwnerHeader)
    {
        var isZhs = LocManager.Instance.Language is "zhs" or "zht";
        var maxHp = enemy.MaxHp;
        var thresholdHp = CharmPower.GetEffectiveThresholdHp(enemy);
        if (thresholdHp <= 0) thresholdHp = maxHp;
        var isCapped = maxHp > thresholdHp;
        var currentHp = enemy.CurrentHp;
        var percent = (float)charm * 100f / thresholdHp;
        var reduction = CharmPower.GetFirstHitReduction(enemy, source);
        var isWavering = CharmPower.IsWavering(enemy, source);
        var isSmitten = CharmPower.IsSmitten(enemy, source);
        var needSpare = Math.Max(0, currentHp - totalCharm);
        var isMe = LocalContext.IsMe(source);

        if (isZhs)
        {
            var stage = isSmitten ? "倾心" : isWavering ? "动摇" : "初始";
            var lines = new List<string>();
            if (showOwnerHeader)
            {
                var ownerName = isMe ? "自己" : (string.IsNullOrWhiteSpace(source.Name) ? "队友" : source.Name);
                lines.Add($"归属：[gold]{ownerName}[/gold]");
            }

            lines.Add(isCapped
                ? $"当前魅惑：[blue]{charm}[/blue] / {thresholdHp}（[blue]{percent:F1}%[/blue]，阈值上限 {thresholdHp}）"
                : $"当前魅惑：[blue]{charm}[/blue] / {maxHp}（[blue]{percent:F1}%[/blue]）");
            lines.Add($"当前阶段：[gold]{stage}[/gold]（首击伤害 -[blue]{reduction}[/blue]）");

            if (!isWavering)
            {
                var needWavering = Math.Max(1, NeedForTenths(thresholdHp, 3) - charm);
                lines.Add($"距离[gold]动摇[/gold]（30%）还差 [blue]{needWavering}[/blue] 点");
                if (reduction < 2)
                {
                    var nextTier = reduction + 1;
                    var needNextTier = Math.Max(1, NeedForTenths(thresholdHp, nextTier) - charm);
                    lines.Add($"距离下次减伤（-{nextTier}）还差 [blue]{needNextTier}[/blue] 点");
                }
            }
            else if (!isSmitten)
            {
                var needSmitten = Math.Max(1, NeedForTenths(thresholdHp, 6) - charm);
                lines.Add($"距离[gold]倾心[/gold]（60%）还差 [blue]{needSmitten}[/blue] 点");
                if (reduction < 5)
                {
                    var nextTier = reduction + 1;
                    var needNextTier = Math.Max(1, NeedForTenths(thresholdHp, nextTier) - charm);
                    lines.Add($"距离下次减伤（-{nextTier}）还差 [blue]{needNextTier}[/blue] 点");
                }
            }
            else
            {
                lines.Add("已达最高首击减伤（-[blue]6[/blue]）");
            }

            lines.Add(totalCharm != charm
                ? $"队伍总魅惑：[blue]{totalCharm}[/blue]｜距离[gold]感化[/gold]（≥当前生命 {currentHp}）还差 [blue]{needSpare}[/blue] 点"
                : $"距离[gold]感化[/gold]（≥当前生命 {currentHp}）还差 [blue]{needSpare}[/blue] 点");
            return string.Join("\n", lines);
        }
        else
        {
            var stage = isSmitten ? "Smitten" : isWavering ? "Wavering" : "Initial";
            var lines = new List<string>();
            if (showOwnerHeader)
            {
                var ownerName = isMe ? "You" : (string.IsNullOrWhiteSpace(source.Name) ? "Ally" : source.Name);
                lines.Add($"Owner: [gold]{ownerName}[/gold]");
            }

            lines.Add(isCapped
                ? $"Charm: [blue]{charm}[/blue] / {thresholdHp} ([blue]{percent:F1}%[/blue], capped at {thresholdHp})"
                : $"Charm: [blue]{charm}[/blue] / {maxHp} ([blue]{percent:F1}%[/blue])");
            lines.Add($"Stage: [gold]{stage}[/gold] (First-hit -[blue]{reduction}[/blue])");

            if (!isWavering)
            {
                var needWavering = Math.Max(1, NeedForTenths(thresholdHp, 3) - charm);
                lines.Add($"To [gold]Wavering[/gold] (30%): [blue]{needWavering}[/blue] more");
                if (reduction < 2)
                {
                    var nextTier = reduction + 1;
                    var needNextTier = Math.Max(1, NeedForTenths(thresholdHp, nextTier) - charm);
                    lines.Add($"To next reduction (-{nextTier}): [blue]{needNextTier}[/blue] more");
                }
            }
            else if (!isSmitten)
            {
                var needSmitten = Math.Max(1, NeedForTenths(thresholdHp, 6) - charm);
                lines.Add($"To [gold]Smitten[/gold] (60%): [blue]{needSmitten}[/blue] more");
                if (reduction < 5)
                {
                    var nextTier = reduction + 1;
                    var needNextTier = Math.Max(1, NeedForTenths(thresholdHp, nextTier) - charm);
                    lines.Add($"To next reduction (-{nextTier}): [blue]{needNextTier}[/blue] more");
                }
            }
            else
            {
                lines.Add("Max first-hit reduction (-[blue]6[/blue]) reached");
            }

            lines.Add(totalCharm != charm
                ? $"Total Charm: [blue]{totalCharm}[/blue] | To [gold]Spare[/gold] (≥{currentHp} HP): [blue]{needSpare}[/blue] more"
                : $"To [gold]Spare[/gold] (≥{currentHp} HP): [blue]{needSpare}[/blue] more");
            return string.Join("\n", lines);
        }
    }
}

/// <summary>
/// 精准修复带有魅惑首击减伤的多段攻击意图显示：
/// 例如 1×5 且首击减 1 时，头顶直接显示「0+1x4」（而非误导性的「0x5」），并同步修正总伤害与悬停说明。
/// </summary>
internal static class CharmMultiAttackIntentHelper
{
    internal static bool TryGetSplit(
        MultiAttackIntent intent,
        IEnumerable<Creature> targets,
        Creature? owner,
        out int firstDamage,
        out int restDamage,
        out int restRepeats)
    {
        firstDamage = 0;
        restDamage = 0;
        restRepeats = 0;

        if (CharmPower.SuppressFirstHitReductionForPreview
            || owner == null
            || intent.Repeats <= 1
            || owner.GetPower<CharmPower>() == null)
        {
            return false;
        }

        firstDamage = intent.GetSingleDamage(targets, owner);
        CharmPower.SuppressFirstHitReductionForPreview = true;
        try
        {
            restDamage = intent.GetSingleDamage(targets, owner);
        }
        finally
        {
            CharmPower.SuppressFirstHitReductionForPreview = false;
        }

        if (firstDamage == restDamage)
        {
            return false;
        }

        restRepeats = intent.Repeats - 1;
        return true;
    }
}

[HarmonyPatch(typeof(MultiAttackIntent), nameof(MultiAttackIntent.GetIntentLabel))]
internal static class CharmMultiAttackLabelPatch
{
    [HarmonyPostfix]
    private static void Postfix(
        MultiAttackIntent __instance,
        IEnumerable<Creature> targets,
        Creature owner,
        ref LocString __result)
    {
        if (!CharmMultiAttackIntentHelper.TryGetSplit(
                __instance, targets, owner, out var firstDmg, out var restDmg, out var restRepeats))
        {
            return;
        }

        var loc = new LocString("static_hover_tips", "WILDSORCERERMOD-CHARM_MULTI_ATTACK_LABEL");
        loc.Add("FirstDamage", firstDmg);
        loc.Add("RestDamage", restDmg);
        loc.Add("RestRepeats", restRepeats);
        __result = loc;
    }
}

[HarmonyPatch(typeof(MultiAttackIntent), nameof(MultiAttackIntent.GetTotalDamage))]
internal static class CharmMultiAttackTotalDamagePatch
{
    [HarmonyPostfix]
    private static void Postfix(
        MultiAttackIntent __instance,
        IEnumerable<Creature> targets,
        Creature owner,
        ref int __result)
    {
        if (CharmMultiAttackIntentHelper.TryGetSplit(
                __instance, targets, owner, out var firstDmg, out var restDmg, out var restRepeats))
        {
            __result = firstDmg + restDmg * restRepeats;
        }
    }
}

[HarmonyPatch(typeof(AttackIntent), "GetIntentDescription")]
internal static class CharmMultiAttackDescPatch
{
    [HarmonyPostfix]
    private static void Postfix(
        AttackIntent __instance,
        IEnumerable<Creature> targets,
        Creature owner,
        ref LocString __result)
    {
        if (__instance is not MultiAttackIntent multi) return;
        if (!CharmMultiAttackIntentHelper.TryGetSplit(
                multi, targets, owner, out var firstDmg, out var restDmg, out var restRepeats))
        {
            return;
        }

        var loc = new LocString("static_hover_tips", "WILDSORCERERMOD-CHARM_MULTI_ATTACK_DESC");
        loc.Add("FirstDamage", firstDmg);
        loc.Add("RestDamage", restDmg);
        loc.Add("RestRepeats", restRepeats);
        loc.Add("TotalDamage", firstDmg + restDmg * restRepeats);
        __result = loc;
    }
}
