using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using MagicaCloth2;
using UnityEngine;
namespace Astra.FemaleOverhaul
{
    // Follow the body's animation clock without altering cape shape, damping or wind.
    internal sealed class CapePhysicsFit : MonoBehaviour
    {
        static readonly FieldInfo Shoulder=AccessTools.Field(typeof(VisEquipment),"m_shoulderItemInstances");
        static readonly FieldInfo ShoulderHash=AccessTools.Field(typeof(VisEquipment),"m_currentShoulderItemHash");
        static readonly HashSet<int> capes=new HashSet<int>();
        static readonly HashSet<CapePhysicsFit> active=new HashSet<CapePhysicsFit>();
        MagicaCloth cloth;ClothUpdateMode originalMode;bool released;
        static CapePhysicsFit()
        {
            foreach(string name in new[]{"CapeAsh","CapeAsksvin","CapeDeepNorth","CapeDeepNorthMage","CapeDeerHide","CapeFeather","CapeLinen","CapeLox","CapeOdin","CapeTrollHide","CapeWolf"})capes.Add(name.GetStableHashCode());
        }
        internal static void Apply(VisEquipment visual)
        {
            if(Shoulder==null||ShoulderHash==null||visual.m_bodyModel==null)return;
            if(!capes.Contains((int)ShoulderHash.GetValue(visual)))return;
            var animator=visual.m_bodyModel.GetComponentInParent<Animator>();
            if(animator==null||animator.updateMode!=AnimatorUpdateMode.Fixed)return;
            var items=Shoulder.GetValue(visual) as List<GameObject>;if(items==null)return;
            foreach(var item in items)
            {
                if(item==null)continue;
                foreach(var c in item.GetComponentsInChildren<MagicaCloth>(true))
                {
                    if(!c.IsValid()||c.GetComponent<CapePhysicsFit>()!=null)continue;
                    if(c.SerializeData.updateMode==ClothUpdateMode.UnityPhysics)continue;
                    var state=c.gameObject.AddComponent<CapePhysicsFit>();state.cloth=c;state.originalMode=c.SerializeData.updateMode;
                    c.SerializeData.updateMode=ClothUpdateMode.UnityPhysics;c.SetParameterChange();active.Add(state);
                    Plugin.Info("Cape physics synchronized: "+c.name+" with fixed body animation");
                }
            }
        }
        internal static void Restore(VisEquipment visual)
        {foreach(var state in visual.GetComponentsInChildren<CapePhysicsFit>(true)){state.Release();Destroy(state);}}
        internal static void ReleaseAll()
        {foreach(var state in new List<CapePhysicsFit>(active))if(state!=null){state.Release();Destroy(state);}active.Clear();}
        void Release()
        {
            if(released)return;released=true;
            if(cloth!=null){cloth.SerializeData.updateMode=originalMode;if(cloth.IsValid())cloth.SetParameterChange();}
            active.Remove(this);
        }
        void OnDestroy(){Release();}
    }
}
