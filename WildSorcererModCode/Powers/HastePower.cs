using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 加速术（专注，持续 3 回合）：
/// - 维持期间提供 1 点敏捷，占用 3 点环位上限。
/// - 回合开始时获得额外能量与额外抽牌。
/// - 玩家回合结束时剩余回合数减 1；归零或提前失去专注时：失去 1 点敏捷并获得 1 层倦怠。
/// - 重复施放加速术时重置层数为 3，不触发倦怠。
/// </summary>
public sealed class HastePower : ConcentrationPower
{
    public const int TotalDuration = 3;
    public const int DexterityBonus = 1;

    public const string BonusEnergyVarName = "BonusEnergy";
    public const string BonusDrawVarName = "BonusDraw";
    public const string DexterityVarName = "Dexterity";

    private int _appliedDexterity;

    public int BonusEnergy { get; private set; } = 1;
    public int BonusDraw { get; private set; } = 1;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ..base.CanonicalVars,
        new DynamicVar(BonusEnergyVarName, 1m),
        new DynamicVar(BonusDrawVarName, 1m),
        new DynamicVar(DexterityVarName, DexterityBonus)
    ];

    internal void Configure(int bonusEnergy, int bonusDraw, int appliedDexterity)
    {
        BonusEnergy = bonusEnergy;
        BonusDraw = bonusDraw;
        _appliedDexterity = appliedDexterity;
        DynamicVars[BonusEnergyVarName].BaseValue = bonusEnergy;
        DynamicVars[BonusDrawVarName].BaseValue = bonusDraw;
        DynamicVars[DexterityVarName].BaseValue = appliedDexterity;
    }

    internal void RefreshBonus(int bonusEnergy, int bonusDraw)
    {
        BonusEnergy = Math.Max(BonusEnergy, bonusEnergy);
        BonusDraw = Math.Max(BonusDraw, bonusDraw);
        DynamicVars[BonusEnergyVarName].BaseValue = BonusEnergy;
        DynamicVars[BonusDrawVarName].BaseValue = BonusDraw;
        Flash();
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        await base.AfterPlayerTurnStart(choiceContext, player);
        if (player != Owner.Player || Amount <= 0) return;

        Flash();
        await PlayerCmd.GainEnergy(BonusEnergy, player);
        await CardPileCmd.Draw(choiceContext, BonusDraw, player);
    }

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || Amount <= 0) return;

        await PowerCmd.Decrement(this);
    }

    public override async Task AfterRemoved(Creature oldOwner)
    {
        await base.AfterRemoved(oldOwner);

        if (oldOwner.IsDead || oldOwner.CombatState == null || !CombatManager.Instance.IsInProgress)
        {
            return;
        }

        var ctx = new ThrowingPlayerChoiceContext();

        if (_appliedDexterity > 0)
        {
            var dexToRemove = _appliedDexterity;
            _appliedDexterity = 0;
            await PowerCmd.Apply<DexterityPower>(ctx, oldOwner, -dexToRemove, oldOwner, null);
        }

        await PowerCmd.Apply<LethargyPower>(ctx, oldOwner, 1m, oldOwner, null);
    }
}
