using System;
using System.IO;
using System.Text;
using UnityEngine;
namespace Astra.FemaleOverhaul
{
    internal static class EquipmentProbe
    {
        internal static void Wear(Player p,VisEquipment visual,string[] items,string root)
        {
            if(!TestHarness.Active||visual==null)throw new InvalidOperationException("Isolated equipment preview only");
            foreach(string name in items)
            {
                var prefab=ObjectDB.instance.GetItemPrefab(name);var item=prefab==null?null:prefab.GetComponent<ItemDrop>();
                if(item==null||!EquipmentCatalog.Wearable(item.m_itemData.m_shared.m_itemType))throw new InvalidOperationException("Not a wearable: "+name);
            }
            if(p==null)
            {
                visual.SetChestItem(0);visual.SetLegItem(0);visual.SetHelmetItem(0);visual.SetShoulderItem(0,0,1);visual.SetUtilityItem(0);visual.SetTrinketItem("");
                foreach(string name in items)
                {
                    string type=ObjectDB.instance.GetItemPrefab(name).GetComponent<ItemDrop>().m_itemData.m_shared.m_itemType.ToString();int hash=name.GetStableHashCode();
                    if(type=="Chest")visual.SetChestItem(hash);else if(type=="Legs")visual.SetLegItem(hash);else if(type=="Helmet")visual.SetHelmetItem(hash);else if(type=="Shoulder")visual.SetShoulderItem(hash,0,1);else if(type=="Utility")visual.SetUtilityItem(hash);else if(type=="Trinket")visual.SetTrinketItem(name);
                }
            }
            else
            {
                foreach(var item in p.GetInventory().GetAllItems().ToArray())
                {
                    if(item.m_equipped)p.UnequipItem(item,false);
                    // Disposable items created by this harness only; real saves are inaccessible.
                    if(!item.m_equipped&&item.m_crafterName=="Astra isolated test")p.GetInventory().RemoveItem(item);
                }
                foreach(string name in items)
                {
                    var item=p.GetInventory().AddItem(name,1,1,0,0,"Astra isolated test",true,false);
                    if(item==null)
                    {File.WriteAllText(Path.Combine(root,"equipped-"+items[0]+".txt"),"blocked=True\nitem="+name+"\nreason=Test inventory could not add item; check capacity before treating as an equip restriction.\n");return;}
                    // AddItem does not retain its crafter argument for every wearable.
                    // Tag only this disposable fixture item so switching can reclaim it.
                    item.m_crafterName="Astra isolated test";
                    if(!p.EquipItem(item,false))
                    {File.WriteAllText(Path.Combine(root,"equipped-"+items[0]+".txt"),"blocked=True\nitem="+name+"\nreason=Game refused normal inventory equip; no entitlement or restriction bypass attempted.\n");return;}
                }
            }
            File.WriteAllText(Path.Combine(root,"equipped-"+items[0]+".txt"),"actualInventory="+(p!=null)+"\nmodel="+visual.GetModelIndex()+"\n"+string.Join("\n",items));
        }
        internal static void Report(VisEquipment visual,string root,string label)
        {
            var b=new StringBuilder("model="+visual.GetModelIndex()+"\n");
            foreach(var r in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if(!r.enabled||!r.gameObject.activeInHierarchy||r.sharedMesh==null)continue;
                MeshFitter.State state;bool fitted=Plugin.Meshes.TryGetValue(r.GetInstanceID(),out state)&&r.sharedMesh==state.Modified;
                b.AppendLine(r.name+"|"+r.sharedMesh.name+"|fitted="+fitted+"|vertices="+r.sharedMesh.vertexCount);
            }
            foreach(var c in visual.GetComponentsInChildren<MagicaCloth2.MagicaCloth>(true))
                b.AppendLine("cloth|"+c.name+"|restFitted="+(c.GetComponent<DressRestFit>()!=null)+"|collisionFitted="+(c.GetComponent<ClothCollisionFit>()!=null)+"|simulationValid="+c.IsValid());
            File.WriteAllText(Path.Combine(root,"fit-"+label+".txt"),b.ToString());
        }
    }
}
