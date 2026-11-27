using BaseLib.Abstracts;
using Godot;
using WildSorcererMod.WildSorcererModCode.Extensions;

namespace WildSorcererMod.WildSorcererModCode.Character;

public class WildSorcererPotionPool : CustomPotionPoolModel
{
    public override Color LabOutlineColor => WildSorcerer.Color;

    public override string BigEnergyIconPath => "charui/big_energy.png".ImagePath();
    public override string TextEnergyIconPath => "charui/text_energy.png".ImagePath();
}
