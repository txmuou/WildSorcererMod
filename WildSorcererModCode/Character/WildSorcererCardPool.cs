using BaseLib.Abstracts;
using Godot;
using WildSorcererMod.WildSorcererModCode.Extensions;

namespace WildSorcererMod.WildSorcererModCode.Character;

public class WildSorcererCardPool : CustomCardPoolModel
{
    public override string Title => WildSorcerer.CharacterId;

    public override string BigEnergyIconPath => "charui/big_energy.png".ImagePath();
    public override string TextEnergyIconPath => "charui/text_energy.png".ImagePath();

    // 狂野魔法奥术紫卡背着色
    public override float H => 0.77f;
    public override float S => 0.80f;
    public override float V => 0.92f;

    public override Color DeckEntryCardColor => WildSorcerer.Color;

    public override bool IsColorless => false;
}
