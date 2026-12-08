using System.Collections.Generic;
namespace Astra.FemaleOverhaul
{
    internal static class EquipmentFits
    {
        static readonly Dictionary<int,bool> Profiles=new Dictionary<int,bool>();
        static EquipmentFits()
        {
            Profiles.Add("ArmorAshlandsMediumChest".GetStableHashCode(),false);
            Profiles.Add("ArmorAshlandsMediumlegs".GetStableHashCode(),false);
            Profiles.Add("ArmorBerserkerChest".GetStableHashCode(),false);
            Profiles.Add("ArmorBerserkerLegs".GetStableHashCode(),false);
            Profiles.Add("ArmorBerserkerUndeadChest".GetStableHashCode(),false);
            Profiles.Add("ArmorBerserkerUndeadLegs".GetStableHashCode(),false);
            Profiles.Add("ArmorBronzeChest".GetStableHashCode(),true);
            Profiles.Add("ArmorBronzeLegs".GetStableHashCode(),true);
            Profiles.Add("ArmorCarapaceChest".GetStableHashCode(),true);
            Profiles.Add("ArmorCarapaceLegs".GetStableHashCode(),true);
            Profiles.Add("ArmorDeepNorthHeavyChest".GetStableHashCode(),true);
            Profiles.Add("ArmorDeepNorthHeavylegs".GetStableHashCode(),true);
            Profiles.Add("ArmorDeepNorthMageChest".GetStableHashCode(),false);
            Profiles.Add("ArmorDeepNorthMagelegs".GetStableHashCode(),false);
            Profiles.Add("ArmorDeepNorthMediumChest".GetStableHashCode(),false);
            Profiles.Add("ArmorDeepNorthMediumlegs".GetStableHashCode(),false);
            Profiles.Add("ArmorFenringChest".GetStableHashCode(),false);
            Profiles.Add("ArmorFenringLegs".GetStableHashCode(),false);
            Profiles.Add("ArmorFlametalChest".GetStableHashCode(),true);
            Profiles.Add("ArmorFlametalLegs".GetStableHashCode(),true);
            Profiles.Add("ArmorHarvester1".GetStableHashCode(),false);
            Profiles.Add("ArmorHarvester2".GetStableHashCode(),false);
            Profiles.Add("ArmorIronChest".GetStableHashCode(),true);
            Profiles.Add("ArmorIronLegs".GetStableHashCode(),true);
            Profiles.Add("ArmorLeatherChest".GetStableHashCode(),false);
            Profiles.Add("ArmorLoxChest".GetStableHashCode(),false);
            Profiles.Add("ArmorLoxLegs".GetStableHashCode(),false);
            Profiles.Add("ArmorMageChest".GetStableHashCode(),false);
            Profiles.Add("ArmorMageChest_Ashlands".GetStableHashCode(),false);
            Profiles.Add("ArmorMageLegs".GetStableHashCode(),false);
            Profiles.Add("ArmorMageLegs_Ashlands".GetStableHashCode(),false);
            Profiles.Add("ArmorPaddedCuirass".GetStableHashCode(),true);
            Profiles.Add("ArmorPaddedGreaves".GetStableHashCode(),true);
            Profiles.Add("ArmorRagsChest".GetStableHashCode(),false);
            Profiles.Add("ArmorRootChest".GetStableHashCode(),true);
            Profiles.Add("ArmorRootLegs".GetStableHashCode(),true);
            Profiles.Add("ArmorTrollLeatherChest".GetStableHashCode(),false);
            Profiles.Add("ArmorTunic1".GetStableHashCode(),false);
            Profiles.Add("ArmorTunic10".GetStableHashCode(),false);
            Profiles.Add("ArmorTunic2".GetStableHashCode(),false);
            Profiles.Add("ArmorTunic3".GetStableHashCode(),false);
            Profiles.Add("ArmorTunic4".GetStableHashCode(),false);
            Profiles.Add("ArmorTunic5".GetStableHashCode(),false);
            Profiles.Add("ArmorTunic6".GetStableHashCode(),false);
            Profiles.Add("ArmorTunic7".GetStableHashCode(),false);
            Profiles.Add("ArmorTunic8".GetStableHashCode(),false);
            Profiles.Add("ArmorTunic9".GetStableHashCode(),false);
            Profiles.Add("ArmorWolfChest".GetStableHashCode(),true);
            Profiles.Add("ArmorWolfLegs".GetStableHashCode(),true);
            Profiles.Add("BeltStrength".GetStableHashCode(),true);
            Profiles.Add("IceShoes".GetStableHashCode(),true);
            Profiles.Add("IceSkates".GetStableHashCode(),true);
            Profiles.Add("TrinketFlametalEitr".GetStableHashCode(),true);
        }
        internal static bool TryGet(int hash,out bool rigid){return Profiles.TryGetValue(hash,out rigid);}
        internal static bool WasV04(int hash)
        {
            foreach(string prefix in new[]{"ArmorRags","ArmorLeather","ArmorIron"})foreach(string slot in new[]{"Chest","Legs"})if(hash==(prefix+slot).GetStableHashCode())return true;
            return false;
        }
    }
}
