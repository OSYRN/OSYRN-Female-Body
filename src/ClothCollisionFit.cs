using System;
using System.Collections.Generic;
using MagicaCloth2;
using UnityEngine;
namespace Astra.FemaleOverhaul
{
    // Per-instance simulation parameters only. No shared mesh, rest data, bone or body change.
    internal sealed class ClothCollisionFit : MonoBehaviour
    {
        static readonly HashSet<ClothCollisionFit> active=new HashSet<ClothCollisionFit>();
        internal static bool TestDisabled;
        MagicaCloth cloth;
        List<ColliderComponent> originalColliders;
        ColliderCollisionConstraint.Mode originalMode;
        readonly List<GameObject> additions=new List<GameObject>();
        bool released;
        internal static bool Supports(string name)
        {return name=="Dress1"||name=="Dress2"||name=="Dress3"||name=="WolfCape_cloth"||name=="MageCape";}
        internal static void Apply(VisEquipment visual)
        {
            if(TestHarness.Active&&TestDisabled)return;
            foreach(var c in visual.GetComponentsInChildren<MagicaCloth>(true))
            {
                if(!Supports(c.name)||!c.IsValid()||c.GetComponent<ClothCollisionFit>()!=null)continue;
                var state=c.gameObject.AddComponent<ClothCollisionFit>();
                try{state.Initialize(c,visual);}catch(Exception e){state.Release();Destroy(state);Plugin.Warn("Cloth collision left original: "+c.name+" / "+e.Message);}
            }
        }
        void Initialize(MagicaCloth target,VisEquipment visual)
        {
            cloth=target;var data=cloth.SerializeData.colliderCollisionConstraint;
            originalColliders=data.colliderList;originalMode=data.mode;
            var colliders=new List<ColliderComponent>(originalColliders);
            foreach(string side in new[]{"Left","Right"})
            {
                Transform foot=null,toe=null;
                foreach(var bone in visual.m_bodyModel.bones)
                {if(bone!=null&&bone.name==side+"Foot")foot=bone;if(bone!=null&&bone.name==side+"ToeBase")toe=bone;}
                if(foot==null||toe==null)throw new InvalidOperationException("Missing original foot/toe bones");
                var obj=new GameObject("Astra cloth foot clearance "+side);additions.Add(obj);
                obj.transform.SetParent(foot,false);obj.transform.localScale=Vector3.one*.1f;
                obj.transform.position=(foot.position+toe.position)*.5f;
                var axis=toe.position-foot.position;if(axis.sqrMagnitude<.0001f)throw new InvalidOperationException("Invalid foot axis");
                obj.transform.rotation=Quaternion.FromToRotation(Vector3.up,axis);
                var capsule=obj.AddComponent<MagicaCapsuleCollider>();capsule.direction=MagicaCapsuleCollider.Direction.Y;
                capsule.alignedOnCenter=true;float scale=Mathf.Abs(obj.transform.lossyScale.x);
                capsule.SetSize(.065f/scale,.065f/scale,(axis.magnitude+.13f)/scale);capsule.UpdateParameters();
                colliders.Add(capsule);
            }
            data.colliderList=colliders;data.mode=ColliderCollisionConstraint.Mode.Edge;cloth.SetParameterChange();
            active.Add(this);Plugin.Info("Cloth collision fit: "+cloth.name+" edge mode, original colliders plus two foot capsules");
        }
        internal static void Restore(VisEquipment visual)
        {foreach(var state in visual.GetComponentsInChildren<ClothCollisionFit>(true)){state.Release();Destroy(state);}}
        internal static void ReleaseAll()
        {foreach(var state in new List<ClothCollisionFit>(active))if(state!=null){state.Release();Destroy(state);}active.Clear();}
        void Release()
        {
            if(released)return;released=true;
            if(cloth!=null&&originalColliders!=null)
            {
                var data=cloth.SerializeData.colliderCollisionConstraint;data.colliderList=originalColliders;data.mode=originalMode;
                if(cloth.IsValid())cloth.SetParameterChange();
            }
            foreach(var obj in additions)if(obj!=null)Destroy(obj);additions.Clear();active.Remove(this);
        }
        void OnDestroy(){Release();}
    }
}
