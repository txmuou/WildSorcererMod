using BaseLib.Hooks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using WildSorcererMod.WildSorcererModCode.Mechanics;
using WildSorcererMod.WildSorcererModCode.Resources;

namespace WildSorcererMod.WildSorcererModCode.Relics;

/// <summary>
/// 命运之骰（狂野术士初始遗物）：
/// 每回合第一次消耗环位时，触发一次狂野魔法浪涌（若由卡牌消耗环位触发，会延迟至该卡牌及其重放完全结算完毕后再弹窗结算）。
/// </summary>
public sealed class DiceOfFate : WildSorcererRelic, IAfterSpendResource<SpellSlotResource>
{
    private bool _triggeredThisTurn;

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override RelicModel GetUpgradeReplacement() => ModelDb.Relic<NaturalTwenty>();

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

        _triggeredThisTurn = false;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        _triggeredThisTurn = false;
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
        if (_triggeredThisTurn || amount <= 0 || resource.Owner != Owner) return;

        _triggeredThisTurn = true;
        Status = RelicStatus.Disabled;
        Flash();

        // 若由卡牌支付环位触发，只入队等待该卡牌及其全部重放完全结算完毕后再统一弹出
        if (spender is CardModel)
        {
            WildMagicSurge.QueueWild(Owner, 1, 0, this);
            return;
        }

        await WildMagicSurge.TriggerOrQueueAsync(new ThrowingPlayerChoiceContext(), Owner, 0, this);
    }
}
