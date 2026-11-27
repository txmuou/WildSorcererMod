using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 变巨术（专注，持续 3 回合）：
/// 在你的回合开始时，获得指定点数的力量和敏捷，随后剩余回合数减 1。
/// 停止专注时仅停止后续增长，已获得的力量与敏捷永久保留在本场战斗中。
/// </summary>
public sealed class EnlargePower : ConcentrationPower
{
    public const string StrengthGainVarName = "StrengthGain";
    public const string DexterityGainVarName = "DexterityGain";

    public int StrengthGain { get; private set; } = 2;
    public int DexterityGain { get; private set; } = 1;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ..base.CanonicalVars,
        new DynamicVar(StrengthGainVarName, 2m),
        new DynamicVar(DexterityGainVarName, 1m)
    ];

    internal void Configure(int strengthGain, int dexterityGain)
    {
        StrengthGain = Math.Max(1, strengthGain);
        DexterityGain = Math.Max(1, dexterityGain);
        DynamicVars[StrengthGainVarName].BaseValue = StrengthGain;
        DynamicVars[DexterityGainVarName].BaseValue = DexterityGain;
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        await base.AfterPlayerTurnStart(choiceContext, player);
        if (player != Owner.Player || Amount <= 0) return;

        Flash();
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, StrengthGain, Owner, null);
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner, DexterityGain, Owner, null);
        await PowerCmd.Decrement(this);
    }
}
