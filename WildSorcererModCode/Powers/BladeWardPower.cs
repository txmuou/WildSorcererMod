using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 剑刃防护（专注，持续 3 回合）：在你的回合结束时，获得指定点数的格挡，随后剩余回合数减 1。
/// </summary>
public sealed class BladeWardPower : ConcentrationPower
{
    public const string BlockVarName = "Block";

    public decimal BlockAmount { get; private set; } = 6m;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        ..base.CanonicalVars,
        new DynamicVar(BlockVarName, 6m)
    ];

    internal void Configure(decimal blockAmount)
    {
        BlockAmount = blockAmount;
        DynamicVars[BlockVarName].BaseValue = blockAmount;
    }

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext,
        CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side != Owner.Side || Amount <= 0) return;

        Flash();
        await CreatureCmd.GainBlock(Owner, BlockAmount, ValueProp.Unpowered, null);
        await PowerCmd.Decrement(this);
    }
}
