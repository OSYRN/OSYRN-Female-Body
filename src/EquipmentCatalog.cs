using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
namespace Astra.FemaleOverhaul
{
    internal static class EquipmentCatalog
    {
        internal static bool Wearable(ItemDrop.ItemData.ItemType type)
        {
            string name=type.ToString();return name=="Chest"||name=="Legs"||name=="Helmet"||name=="Shoulder"||name=="Utility"||name=="Trinket";
        }
        static string Cell(string value){return "\""+(value??"").Replace("\"","\"\"")+"\"";}
        internal static void Export(string root)
        {
            if(!TestHarness.Active||ObjectDB.instance==null)throw new InvalidOperationException("Catalog requires isolated game ObjectDB");
            var b=new StringBuilder("prefab,slot,displayName,armor,skinnedMeshes,staticMeshes,clothComponents,materials,dlc\n");
            var types=new SortedDictionary<string,int>();int total=0;
            foreach(var prefab in ObjectDB.instance.m_items)
            {
                if(prefab==null)continue;var drop=prefab.GetComponent<ItemDrop>();if(drop==null)continue;
                var data=drop.m_itemData.m_shared;string type=data.m_itemType.ToString();
                if(!types.ContainsKey(type))types[type]=0;types[type]++;
                if(!Wearable(data.m_itemType))continue;
                var skins=new List<string>();var statics=new List<string>();var cloth=new List<string>();var materials=new HashSet<string>();
                foreach(var r in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    var skin=r as SkinnedMeshRenderer;
                    if(skin!=null)skins.Add(r.name+":"+(skin.sharedMesh==null?"null":skin.sharedMesh.name));
                    var filter=r.GetComponent<MeshFilter>();if(filter!=null&&filter.sharedMesh!=null)statics.Add(r.name+":"+filter.sharedMesh.name);
                    foreach(var m in r.sharedMaterials)if(m!=null)materials.Add(m.name);
                }
                foreach(var c in prefab.GetComponentsInChildren<Component>(true))if(c!=null&&(c is Cloth||c.GetType().FullName.Contains("MagicaCloth")))cloth.Add(c.GetType().FullName);
                b.AppendLine(string.Join(",",new[]{Cell(prefab.name),Cell(type),Cell(data.m_name),Cell(data.m_armor.ToString(System.Globalization.CultureInfo.InvariantCulture)),Cell(string.Join(";",skins)),Cell(string.Join(";",statics)),Cell(string.Join(";",cloth)),Cell(string.Join(";",materials)),Cell(data.m_dlc)}));total++;
            }
            File.WriteAllText(Path.Combine(root,"equipment-catalog-v05.csv"),b.ToString());
            var summary=new StringBuilder("Game="+global::Version.GetVersionString()+"\nWearable prefab count="+total+"\nAll item types:\n");
            foreach(var pair in types)summary.AppendLine(pair.Key+"="+pair.Value);
            File.WriteAllText(Path.Combine(root,"equipment-catalog-v05.txt"),summary.ToString());
        }
    }
}
