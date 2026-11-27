using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using WildSorcererMod.WildSorcererModCode.Cards;

namespace WildSorcererMod.WildSorcererModCode.Powers;

/// <summary>
/// 熵变形态（Entropy Form）：
/// 在每个回合开始时，向手牌中加入等同于层数张随机拼接激进效果的 0 费 0 环位「熵变牌」（虚无、消耗）。
/// </summary>
public sealed class EntropyFormPower : WildSorcererPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeHandDraw(
        Player player,
        PlayerChoiceContext choiceContext,
        ICombatState combatState)
    {
        if (player != Owner.Player || Amount <= 0 || Owner.IsDead) return;
        if (combatState is not CombatState combat) return;

        Flash();

        for (var i = 0; i < Amount; i++)
        {
            var card = combat.CreateCard<EntropicStitch>(player);
            card.RollRadicalBuild(player);
            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
        }
    }
}
