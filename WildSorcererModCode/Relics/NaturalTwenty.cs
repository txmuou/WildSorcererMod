using BaseLib.Abstracts;
using BaseLib.Hooks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using WildSorcererMod.WildSorcererModCode.Mechanics;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Relics;

/// <summary>
/// 天命二十（命运之骰的先古升级版）：
/// 每回合前 2 次消耗环位时，触发一次必定为正面的狂野魔法浪涌；
/// 每次触发狂野魔法浪涌时，回复 1 点环位。
/// </summary>
public sealed class NaturalTwenty : WildSorcererRelic, IAfterSpendResource<SpellSlotResource>
{
    private int _triggersThisTurn;

    public override RelicRarity Rarity => RelicRarity.Starter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("TriggerLimit", 2m),
        new DynamicVar("SlotRecovery", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("static_hover_tips", "WILDSORCERERMOD-WILD_MAGIC_SURGE.title"),
            new LocString("static_hover_tips", "WILDSORCERERMOD-WILD_MAGIC_SURGE.description")),
        new HoverTip(
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.title"),
            new LocString("static_hover_tips", $"{SpellSlotResource.ResourceId}.description"))
    ];

    public override Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner) return Task.CompletedTask;

        _triggersThisTurn = 0;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggersThisTurn = 0;
        Status = RelicStatus.Normal;
        WildMagicSurge.ResetCombatState();
        return Task.CompletedTask;
    }

    public async Task AfterSpendResource(
        ICombatState combatState,
        SpellSlotResource resource,
        AbstractModel? spender,
        int amount)
    {
        var limit = (int)DynamicVars["TriggerLimit"].BaseValue;
        if (_triggersThisTurn >= limit || amount <= 0 || resource.Owner != Owner) return;

        _triggersThisTurn++;
        Status = _triggersThisTurn >= limit ? RelicStatus.Disabled : RelicStatus.Normal;
        Flash();

        if (spender is CardModel)
        {
            WildMagicSurge.QueueWild(Owner, 1, 0, this, positiveOnly: true);
            return;
        }

        await WildMagicSurge.TriggerOrQueueAsync(
            new ThrowingPlayerChoiceContext(),
            Owner,
            0,
            this,
            positiveOnly: true);
    }
}
