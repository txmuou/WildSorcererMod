using BaseLib.Patches.Content;
using MegaCrit.Sts2.Core.Entities.Cards;

namespace WildSorcererMod.WildSorcererModCode.Keywords;

public static class WildSorcererKeywords
{
    /// <summary>
    /// 专注：与原版「消耗」一致的卡牌关键词，自动附加到卡牌描述末尾并附带悬停说明。
    /// </summary>
    [CustomEnum]
    [KeywordProperties(AutoKeywordPosition.After)]
    public static CardKeyword Concentration;
}
