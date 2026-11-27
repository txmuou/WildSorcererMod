using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using WildSorcererMod.WildSorcererModCode.Character;
using WildSorcererMod.WildSorcererModCode.Extensions;

namespace WildSorcererMod.WildSorcererModCode.Relics;

[Pool(typeof(WildSorcererRelicPool))]
public abstract class WildSorcererRelic : CustomRelicModel
{
    public override string PackedIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".RelicImagePath();
    protected override string PackedIconOutlinePath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}_outline.png".RelicImagePath();
    protected override string BigIconPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigRelicImagePath();
}
