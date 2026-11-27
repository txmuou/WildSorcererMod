using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 所有「专注」法术能力效果的基类。
/// - 默认持续 3 回合（Amount 表示剩余回合数），维持期间占用等同于施放消耗的环位上限。
/// - 施放专注法术时获得 1 层「专注护盾」；受到敌方伤害时消耗 1 层专注护盾，无护盾时自动结束专注。
/// - 无论因到期、受击打断还是被新专注取代而移除，AfterRemoved 都会返还占用的环位上限并清除专注护盾。
/// </summary>
public abstract class ConcentrationPower : WildSorcererPower
{
    public const string ReservedSlotsVarName = "ReservedSlots";
    public const int DefaultDuration = 3;

    private bool _hasReserved;
    private bool _isBreaking;

    public int ReservedSpellSlots { get; private set; }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(ReservedSlotsVarName, 0m)
    ];

    /// <summary>
    /// 在能力施加到角色身上后调用：登记本次专注占用的环位上限。
    /// </summary>
    internal void ApplySpellSlotReservation(int slots)
    {
        if (_hasReserved || slots <= 0) return;

        ReservedSpellSlots = slots;
        DynamicVars[ReservedSlotsVarName].BaseValue = slots;

        var playerCombatState = Owner?.Player?.PlayerCombatState;
        if (CustomResources<SpellSlotResource>.TryGet(playerCombatState, out var spellSlots))
        {
            spellSlots.ReserveMaxSlots(slots);
            _hasReserved = true;
        }
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (_isBreaking || target != Owner || Owner.IsDead)
        {
            return;
        }

        if (result.UnblockedDamage <= 0)
        {
            return;
        }

        // 仅敌方造成的伤害会消耗专注护盾或打断专注
        if (dealer == null || dealer.Side == Owner.Side)
        {
            return;
        }

        // 战地施法者：专注不会再被打断
        var warCaster = Owner.Powers.OfType<WarCasterPower>().FirstOrDefault();
        if (warCaster != null)
        {
            warCaster.TriggerFlash();
            return;
        }

        var shield = Owner.Powers.OfType<ConcentrationShieldPower>().FirstOrDefault();
        if (shield != null && shield.Amount > 0)
        {
            shield.TriggerFlash();
            await PowerCmd.Decrement(shield);
            return;
        }

        _isBreaking = true;
        Flash();
        MainFile.Logger.Info(
            $"[Concentration] {GetType().Name} broken: took {result.UnblockedDamage} enemy damage without Concentration Shield.");
        await PowerCmd.Remove(this);
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        if (_hasReserved && ReservedSpellSlots > 0)
        {
            var playerCombatState = oldOwner.Player?.PlayerCombatState;
            if (CustomResources<SpellSlotResource>.TryGet(playerCombatState, out var spellSlots))
            {
                spellSlots.ReleaseMaxSlots(ReservedSpellSlots);
            }

            _hasReserved = false;
            ReservedSpellSlots = 0;
        }

        // 失去专注后，若身上不再有任何专注效果，则一并移除专注护盾
        if (!oldOwner.Powers.OfType<ConcentrationPower>().Any())
        {
            var shields = oldOwner.Powers.OfType<ConcentrationShieldPower>().ToList();
            foreach (var shield in shields)
            {
                await PowerCmd.Remove(shield);
            }
        }

        await base.AfterRemoved(oldOwner);
    }
}
