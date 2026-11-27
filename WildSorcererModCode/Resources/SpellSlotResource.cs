using BaseLib.Abstracts;
using BaseLib.BaseLibScenes;
using BaseLib.Patches.UI;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using WildSorcererMod.WildSorcererModCode.Character;
using WildSorcererMod.WildSorcererModCode.Extensions;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Resources;

/// <summary>
/// 狂野术士专属次级资源：环位 (Spell Slots)。
/// - 独立于能量费用体系，基础上限 9 点。
/// - 仅在战斗内存在，狂野术士进入战斗时默认拥有 3 点环位。
/// - 维持「专注」法术时会占用对应数量的环位上限（EffectiveMaxSlots = BaseMaxSlots - ReservedSlots）。
/// - 玩家回合结束时，若当前环位小于当前环位上限，则自动回复 1 点（拥有「术法复苏」时除外）。
/// </summary>
public sealed class SpellSlotResource : BasicCustomResource
{
    public const string ResourceId = "WILDSORCERERMOD-SPELL_SLOTS";
    public const int BaseMaxSlots = 9;
    public const int StartingSlots = 3;
    public const int TurnEndRecovery = 1;

    private int _reservedSlots;
    private int _bonusMaxSlots;
    private bool _isReservingMaxSlots;

    /// <summary>
    /// 本场战斗中已消耗环位的次数（供「众星冠冕」等卡牌统计）。
    /// </summary>
    public int SpendCountThisCombat { get; private set; }

    /// <summary>
    /// 本回合中已使用的环位总点数（供「奥术喷发」等卡牌实时减费）。
    /// </summary>
    public int SlotsSpentThisTurn { get; private set; }

    /// <summary>
    /// 当前环位上限变化时触发（用于立即刷新 UI 显示的「当前/上限」文本）。
    /// </summary>
    public event Action? MaxSlotsChanged;

    // setEachTurn 传 -1：不随每回合自动重置满值，改为类似辉星的持久化资源
    public SpellSlotResource() : base(ResourceId, setEachTurn: -1)
    {
        AmountChanged += (oldAmount, newAmount) =>
        {
            if (newAmount < oldAmount && !_isReservingMaxSlots)
            {
                var spent = oldAmount - newAmount;
                SpendCountThisCombat++;
                SlotsSpentThisTurn += spent;
                RefreshCostDependentCards();
                WeaveResonancePower.NotifySlotsSpent(Owner, spent);
            }
        };
    }

    /// <summary>
    /// 因负面效果直接损失环位，不计入「消耗环位」次数与本回合使用环位点数。
    /// </summary>
    internal void LoseSlotsWithoutSpendTracking(int amount)
    {
        if (amount <= 0 || Amount <= 0) return;

        var loss = Math.Min(Amount, amount);
        _isReservingMaxSlots = true;
        try
        {
            ModifyAmount(-loss);
        }
        finally
        {
            _isReservingMaxSlots = false;
        }
    }

    internal void ResetTurnState()
    {
        SlotsSpentThisTurn = 0;
        RefreshCostDependentCards();
    }

    private void RefreshCostDependentCards()
    {
        var allCards = Owner?.PlayerCombatState?.AllCards;
        if (allCards == null) return;

        foreach (var card in allCards.OfType<Cards.ArcaneEruption>())
        {
            card.InvokeEnergyCostChanged();
        }
    }

    public int ReservedSlots => _reservedSlots;

    /// <summary>
    /// 当前实际环位上限 = 基础上限(9) + 额外上限 - 专注占用的环位上限。
    /// </summary>
    public int EffectiveMaxSlots => Math.Max(0, BaseMaxSlots + _bonusMaxSlots - _reservedSlots);

    public override string TexturePath => "charui/spell_slot.png".ImagePath();
    public override string? IconPath => TexturePath;
    public override Color MainColor => new("8f2be0");

    public override int Amount
    {
        get => base.Amount;
        set => base.Amount = Math.Clamp(value, 0, EffectiveMaxSlots);
    }

    public override void PrepForCombat<T>(PlayerCombatState playerCombatState)
    {
        base.PrepForCombat<T>(playerCombatState);
        _reservedSlots = 0;
        _bonusMaxSlots = 0;
        _isReservingMaxSlots = true;
        try
        {
            Amount = Owner?.Character is WildSorcerer ? StartingSlots : 0;
        }
        finally
        {
            _isReservingMaxSlots = false;
        }
        SpendCountThisCombat = 0;
        SlotsSpentThisTurn = 0;
    }

    /// <summary>
    /// 因维持专注法术而减少环位上限。
    /// </summary>
    public void ReserveMaxSlots(int amount)
    {
        if (amount <= 0) return;

        _reservedSlots += amount;
        if (Amount > EffectiveMaxSlots)
        {
            _isReservingMaxSlots = true;
            try
            {
                Amount = EffectiveMaxSlots;
            }
            finally
            {
                _isReservingMaxSlots = false;
            }
        }
        MaxSlotsChanged?.Invoke();
    }

    /// <summary>
    /// 专注法术失效或被取代时，返还对应的环位上限。
    /// </summary>
    public void ReleaseMaxSlots(int amount)
    {
        if (amount <= 0) return;

        _reservedSlots = Math.Max(0, _reservedSlots - amount);
        MaxSlotsChanged?.Invoke();
    }

    /// <summary>
    /// 增加本场战斗的额外环位上限。
    /// </summary>
    public void AddBonusMaxSlots(int amount)
    {
        if (amount <= 0) return;

        _bonusMaxSlots += amount;
        MaxSlotsChanged?.Invoke();
    }

    public override string GetTextForAmount(int displayAmount)
    {
        return $"{displayAmount}/{EffectiveMaxSlots}";
    }

    public override bool ShouldShowDisplay()
    {
        return Owner?.Character is WildSorcerer || Amount > 0;
    }

    public override void RegisterResourceVisuals<T>()
    {
        ValidateType<T>();

        ExtraCombatUi.RegisterCombatUiElement(static (ui, player, _) =>
        {
            var playerCombatState = player.PlayerCombatState;
            if (playerCombatState == null) return null;

            var resource = CustomResources<T>.Get(playerCombatState);
            if (resource is not SpellSlotResource spellSlots) return null;

            var tex = ResourceLoader.Load<Texture2D>(spellSlots.TexturePath);
            var display = NAdditionalResourceDisplay.Create<T>(player, spellSlots, tex);

            var traverse = Traverse.Create(display);
            traverse.Field("_currentCount").SetValue(spellSlots.Amount);
            traverse.Field("_lerpResourceCount").SetValue((float)spellSlots.Amount);
            traverse.Field("_displayedResourceCount").SetValue(spellSlots.Amount);

            // 当环位上限变化时立即刷新文本分母（例如 8/8 -> 6/7）
            void OnMaxSlotsChanged()
            {
                if (!GodotObject.IsInstanceValid(display)) return;
                var label = traverse.Field("_label").GetValue<MegaRichTextLabel>();
                if (label != null)
                {
                    label.Text = spellSlots.GetTextForAmount(spellSlots.Amount);
                }
            }

            spellSlots.MaxSlotsChanged += OnMaxSlotsChanged;
            display.TreeExited += () => spellSlots.MaxSlotsChanged -= OnMaxSlotsChanged;

            ui.AddChild(display);
            display.RefreshVisibility();
            return display;
        }, ExtraCombatUi.CombatUiPositioning.AroundEnergy);

        var getDisplay = ExtraCardUi.RegisterCreateCardUiElement(
            ExtraCardUi.CardUiPositioning.AroundCost,
            _ => new NAdditionalCostDisplay(Id, TexturePath, MainColor),
            (card, model, display) =>
            {
                if (model == null) return false;
                var cost = CustomResources<T>.Cost(model);
                if (cost == null) return false;

                display.UpdateCostVisual(card, cost, PileType.None);
                return true;
            });

        CustomResources<T>.UpdateCostVisuals += (card, cost, pileType) =>
        {
            getDisplay(card).UpdateCostVisual(card, cost, pileType);
        };
    }
}

/// <summary>
/// 玩家回合开始时，重置本回合已使用的环位点数并刷新动态费用显示。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.BeforeSideTurnStart))]
internal static class SpellSlotTurnStartPatch
{
    [HarmonyPrefix]
    private static void ResetTurnSpentSlots(ICombatState combatState, CombatSide side)
    {
        if (side != CombatSide.Player) return;

        foreach (var player in combatState.Players)
        {
            if (CustomResources<SpellSlotResource>.TryGet(player.PlayerCombatState, out var spellSlots))
            {
                spellSlots.ResetTurnState();
            }
        }
    }
}

/// <summary>
/// 玩家回合结束时，若环位未满（小于当前实际环位上限），自动回复 1 点环位。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterSideTurnEnd))]
internal static class SpellSlotTurnEndPatch
{
    [HarmonyPrefix]
    private static void RecoverSpellSlotAtTurnEnd(ICombatState combatState, CombatSide side)
    {
        if (side != CombatSide.Player) return;

        foreach (var player in combatState.Players)
        {
            if (player.Character is not WildSorcerer) continue;
            if (!CustomResources<SpellSlotResource>.TryGet(player.PlayerCombatState, out var spellSlots)) continue;

            if (spellSlots.Amount < spellSlots.EffectiveMaxSlots)
            {
                spellSlots.ModifyAmount(SpellSlotResource.TurnEndRecovery);
            }
        }
    }
}
