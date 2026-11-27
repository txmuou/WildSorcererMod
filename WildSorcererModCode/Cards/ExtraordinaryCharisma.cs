using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Saves.Runs;
using WildSorcererMod.WildSorcererModCode.Powers;

namespace WildSorcererMod.WildSorcererModCode.Cards;

/// <summary>
/// 超凡魅力（稀有技能）：0费，消耗。
/// 获得 5 点魅力；如果本回合有非爪牙敌人死亡，则这张牌的魅力永久增加 2 点。
/// 升级：获得保留。
/// </summary>
public sealed class ExtraordinaryCharisma() : WildSorcererCard(
    cost: 0,
    type: CardType.Skill,
    rarity: CardRarity.Rare,
    target: TargetType.Self)
{
    public const int BaseCharisma = 5;
    public const int PermanentGain = 2;

    internal static ICombatState? LastKillCombat { get; set; }
    internal static int LastKillRound { get; set; } = -1;

    private int _increasedCharisma;

    [SavedProperty]
    public int IncreasedCharisma
    {
        get => _increasedCharisma;
        set
        {
            AssertMutable();
            _increasedCharisma = value;
            SyncCharismaVar();
        }
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Charisma", BaseCharisma),
        new DynamicVar("Bonus", PermanentGain)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<CharismaPower>()
    ];

    private void SyncCharismaVar()
    {
        DynamicVars["Charisma"].BaseValue = BaseCharisma + _increasedCharisma;
    }

    internal void PermanentlyIncreaseCharisma(int delta)
    {
        if (delta <= 0) return;

        IncreasedCharisma += delta;
        if (DeckVersion is ExtraordinaryCharisma deckCard)
        {
            deckCard.IncreasedCharisma += delta;
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        SyncCharismaVar();

        await PowerCmd.Apply<CharismaPower>(
            choiceContext,
            Owner.Creature,
            DynamicVars["Charisma"].BaseValue,
            Owner.Creature,
            this);

        var combat = CombatState;
        var alreadyKilledNonMinionThisTurn = combat != null
            && ReferenceEquals(LastKillCombat, combat)
            && LastKillRound == combat.RoundNumber;

        if (alreadyKilledNonMinionThisTurn)
        {
            PermanentlyIncreaseCharisma(PermanentGain);
        }
        else
        {
            var tracker = await PowerCmd.Apply<ExtraordinaryCharismaPower>(
                choiceContext,
                Owner.Creature,
                1m,
                Owner.Creature,
                this);

            if (tracker != null)
            {
                tracker.CardInstance = this;
            }
        }
    }

    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}

/// <summary>
/// 记录本回合是否已有非爪牙敌人死亡，以支持先击杀再打出「超凡魅力」的场景。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.AfterDeath))]
internal static class ExtraordinaryCharismaKillTrackerPatch
{
    [HarmonyPostfix]
    private static void Postfix(ICombatState combatState, Creature creature, bool wasRemovalPrevented)
    {
        if (wasRemovalPrevented || creature.Side != CombatSide.Enemy) return;
        if (creature.HasPower<MinionPower>() || !creature.Powers.All(p => p.ShouldOwnerDeathTriggerFatal())) return;

        ExtraordinaryCharisma.LastKillCombat = combatState;
        ExtraordinaryCharisma.LastKillRound = combatState.RoundNumber;
    }
}
