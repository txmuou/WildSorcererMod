using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using WildSorcererMod.WildSorcererModCode.Character;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 祈愿术（稀有技能）：3费 + 9环位，消耗。
/// 从卡牌库（所有原版角色 + 狂野术士的卡牌，不含无色/状态/诅咒以及祈愿术/奇迹于你）中选择 1 张牌，
/// 将这张牌（升级版：其升级形态）打出 1 次然后将其消耗。
/// 若触发了命运之骰的狂野魔法浪涌，会延迟至祈愿术全部结算完毕后再触发。
/// </summary>
public sealed class Wish() : WildSorcererCard(
    cost: 3,
    type: CardType.Skill,
    rarity: CardRarity.Rare,
    target: TargetType.Self,
    spellSlotCost: 9)
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
    [
        CardKeyword.Exhaust
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Upgraded", 0m)
    ];

    private static IEnumerable<CardModel> GetAllCharacterLibraryCards(bool isMultiplayer)
    {
        CardPoolModel[] pools =
        [
            ModelDb.CardPool<IroncladCardPool>(),
            ModelDb.CardPool<SilentCardPool>(),
            ModelDb.CardPool<DefectCardPool>(),
            ModelDb.CardPool<RegentCardPool>(),
            ModelDb.CardPool<NecrobinderCardPool>(),
            ModelDb.CardPool<WildSorcererCardPool>()
        ];

        var seen = new HashSet<ModelId>();
        foreach (var pool in pools)
        {
            foreach (var card in pool.AllCards)
            {
                if (card is Wish or WonderOfU) continue;
                if (card.Type is CardType.Status or CardType.Curse or CardType.Quest) continue;
                if (card.Rarity is not (CardRarity.Basic or CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)) continue;
                if (card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly && !isMultiplayer) continue;
                if (card.MultiplayerConstraint == CardMultiplayerConstraint.SingleplayerOnly && isMultiplayer) continue;
                if (!isMultiplayer && card.TargetType is TargetType.AnyAlly or TargetType.AllAllies) continue;
                if (seen.Add(card.Id))
                {
                    yield return card;
                }
            }
        }
    }

    private Creature? PickRandomEnemy(CombatState combat)
    {
        var enemies = combat.HittableEnemies;
        if (enemies.Count == 0) return null;

        var idx = Owner.RunState.Rng.CombatCardGeneration.NextInt(enemies.Count);
        return enemies[idx];
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not CombatState combat) return;

        var isMultiplayer = Owner.RunState.Players.Count > 1;
        var candidates = new List<CardModel>();
        foreach (var canonical in GetAllCharacterLibraryCards(isMultiplayer))
        {
            var instance = combat.CreateCard(canonical, Owner);
            if (IsUpgraded && instance.IsUpgradable)
            {
                CardCmd.Upgrade(instance, CardPreviewStyle.None);
            }
            candidates.Add(instance);
        }

        if (candidates.Count == 0) return;

        var prompt = new LocString("static_hover_tips", "WILDSORCERERMOD-WISH_PROMPT");
        var prefs = new CardSelectorPrefs(prompt, 1)
        {
            Cancelable = false
        };

        var selected = (await CardSelectCmd.FromSimpleGrid(choiceContext, candidates, Owner, prefs)).FirstOrDefault();

        // 立即清理未选中的所有预览卡，避免污染 CombatState
        foreach (var candidate in candidates)
        {
            if (candidate != selected)
            {
                combat.RemoveCard(candidate);
            }
        }

        if (selected == null) return;

        // 将选中的牌打出 1 次然后将其消耗
        var target = selected.TargetType == TargetType.AnyEnemy ? PickRandomEnemy(combat) : null;
        await CardCmd.AutoPlay(choiceContext, selected, target);

        if (selected.Type != CardType.Power && selected.Pile != null && selected.Pile.Type != PileType.Exhaust)
        {
            await CardCmd.Exhaust(choiceContext, selected);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars["Upgraded"].UpgradeValueBy(1m);
    }
}
