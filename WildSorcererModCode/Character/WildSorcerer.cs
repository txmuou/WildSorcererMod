using BaseLib.Abstracts;
using BaseLib.Utils.NodeFactories;
using Godot;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using WildSorcererMod.WildSorcererModCode.Cards;
using WildSorcererMod.WildSorcererModCode.Extensions;
using WildSorcererMod.WildSorcererModCode.Relics;

namespace WildSorcererMod.WildSorcererModCode.Character;

/// <summary>
/// 狂野术士 (The Wild Sorcerer) 角色定义。
/// 继承 PlaceholderCharacterModel 先借用原版战斗模型/动画/音效作为占位，
/// 后续可以按需逐项替换为自定义立绘、Spine 动画与专属机制。
/// </summary>
public class WildSorcerer : PlaceholderCharacterModel
{
    public const string CharacterId = "WildSorcerer";

    // 狂野魔法主题色：奥术紫红
    public static readonly Color Color = new("b84dff");

    public override Color NameColor => Color;
    public override CharacterGender Gender => CharacterGender.Feminine;
    public override int StartingHp => 77;

    // 初始牌组：4张打击 + 4张防御 + 1张混乱箭 + 1张狂野魔法
    public override IEnumerable<CardModel> StartingDeck =>
    [
        ModelDb.Card<Strike>(),
        ModelDb.Card<Strike>(),
        ModelDb.Card<Strike>(),
        ModelDb.Card<Strike>(),
        ModelDb.Card<Defend>(),
        ModelDb.Card<Defend>(),
        ModelDb.Card<Defend>(),
        ModelDb.Card<Defend>(),
        ModelDb.Card<ChaosRay>(),
        ModelDb.Card<WildMagic>()
    ];

    // 初始遗物：命运之骰
    public override IReadOnlyList<RelicModel> StartingRelics =>
    [
        ModelDb.Relic<DiceOfFate>()
    ];

    public override CardPoolModel CardPool => ModelDb.CardPool<WildSorcererCardPool>();
    public override RelicPoolModel RelicPool => ModelDb.RelicPool<WildSorcererRelicPool>();
    public override PotionPoolModel PotionPool => ModelDb.PotionPool<WildSorcererPotionPool>();

    public override Control CustomIcon
    {
        get
        {
            var icon = NodeFactory<Control>.CreateFromResource(CustomIconTexturePath);
            icon.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            return icon;
        }
    }

    public override string CustomIconTexturePath => "character_icon_char_name.png".CharacterUiPath();
    public override string CustomIconOutlineTexturePath => CustomIconTexturePath;
    public override string CustomCharacterSelectIconPath => "char_select_char_name.png".CharacterUiPath();
    public override string CustomCharacterSelectLockedIconPath => "char_select_char_name_locked.png".CharacterUiPath();
    public override string CustomMapMarkerPath => "map_marker_char_name.png".CharacterUiPath();

    public const string CharacterSelectBgAsset = "char_select_bg_wild_sorcerer.png";

    public override NCreatureVisuals? CreateCustomVisuals() =>
        NodeFactory<NCreatureVisuals>.CreateFromResource("wild_sorcerer_model.png".CharacterUiPath());
}
