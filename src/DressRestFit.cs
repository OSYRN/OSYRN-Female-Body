using System;
using System.Collections.Generic;
using HarmonyLib;
using MagicaCloth2;
using UnityEngine;
namespace Astra.FemaleOverhaul
{
    // Fit the private instance BEFORE Valheim builds MeshCloth. Keep vertex ordering,
    // attributes, weights and bind matrices; transform selection coordinates with the mesh.
    internal sealed class DressRestFit : MonoBehaviour
    {
        static readonly HashSet<DressRestFit> active=new HashSet<DressRestFit>();
        static readonly HashSet<string> failed=new HashSet<string>();
        static readonly System.Reflection.FieldInfo currentChest=AccessTools.Field(typeof(VisEquipment),"m_currentChestItemHash");
        VisEquipment owner;
        Mesh fitted;
        MagicaCloth cloth;
        float deadline;
        bool completed;
        bool rebuilding;
        internal static void BeforeSetup(VisEquipment __instance,GameObject __0)
        {
            if(!Plugin.Enabled.Value||!__instance.m_isPlayer||__instance.m_isArmorStand||__instance.GetModelIndex()!=1)return;
            foreach(var cloth in __0.GetComponentsInChildren<MagicaCloth>(true))
            {
                if(cloth.name!="Dress1"&&cloth.name!="Dress2"&&cloth.name!="Dress3")continue;
                if(cloth.GetComponent<DressRestFit>()!=null||failed.Contains(cloth.name))continue;
                Mesh pending=null,originalMesh=null;SkinnedMeshRenderer pendingRenderer=null;
                RenderSetupSerializeData pendingSetup=null;SelectionData originalSelection=null;
                ClothSerializeData2 pendingExtra=null;DressRestFit pendingState=null;
                ClothSerializeData pendingData=null;float originalBackstop=0;
                bool originalCustomSkinning=false;List<Transform> originalSkinBones=null;
                int originalLocalHash=0,originalGlobalHash=0;
                try
                {
                    var data=cloth.SerializeData;var extra=cloth.GetSerializeData2();
                    if(data.clothType!=ClothProcess.ClothType.MeshCloth||data.sourceRenderers.Count!=1||extra.preBuildData.UsePreBuild())throw new InvalidOperationException("Unsupported cloth build layout");
                    var renderer=data.sourceRenderers[0] as SkinnedMeshRenderer;
                    if(renderer==null||renderer.transform!=cloth.transform||renderer.sharedMesh==null)throw new InvalidOperationException("Unsupported cloth coordinate frame");
                    if(extra.selectionData==null||!extra.selectionData.IsValid()||extra.initData.clothSetupDataList.Count!=1)throw new InvalidOperationException("Missing original cloth selection or initialization data");
                    var original=renderer.sharedMesh;var setup=extra.initData.clothSetupDataList[0];
                    if(setup.originalMesh!=original||setup.vertexCount!=original.vertexCount)throw new InvalidOperationException("Cloth initialization mesh mismatch");
                    int expectedVertices=cloth.name=="Dress1"?357:cloth.name=="Dress2"?742:880;
                    int expectedSelection=cloth.name=="Dress1"?58:cloth.name=="Dress2"?43:76;
                    if(original.vertexCount!=expectedVertices||extra.selectionData.Count!=expectedSelection||!data.motionConstraint.useBackstop||data.motionConstraint.backstopDistance.useCurve)
                        throw new InvalidOperationException("Unrecognized vanilla dress authoring layout");
                    Func<Vector3,Vector3> deform;
                    var mesh=MeshFitter.PrepareClothRest(renderer,original,__instance.m_bodyModel,__instance.m_models[1].m_mesh,out deform);pending=mesh;
                    var selection=extra.selectionData.Clone();
                    int moving=0,pinned=0;
                    // These three verified assets are Z-up in their serialized rest
                    // coordinates. Release the original knee anchors and let the hip
                    // panels participate in simulation; keep the waist/torso attached.
                    for(int i=0;i<selection.positions.Length;i++)
                    {
                        var p=selection.positions[i];
                        if(selection.attributes[i].IsFixed()){selection.attributes[i]=VertexAttribute.Move;moving++;}
                        else if(p.z>=.0095f&&p.z<.01065f&&Mathf.Abs(p.x)<.0033f){selection.attributes[i]=VertexAttribute.Fixed;pinned++;}
                    }
                    if(moving<6||pinned<3)throw new InvalidOperationException("Unexpected dress waist/skirt selection");
                    var skinBones=new List<Transform>();
                    foreach(string name in new[]{"Hips","Spine1","LeftUpLeg","LeftLeg","LeftFoot","RightUpLeg","RightLeg","RightFoot"})
                    {
                        Transform found=null;foreach(var bone in renderer.bones)if(bone!=null&&bone.name==name){found=bone;break;}
                        if(found==null)throw new InvalidOperationException("Missing dress pose bone: "+name);skinBones.Add(found);
                    }
                    for(int i=0;i<selection.positions.Length;i++)selection.positions[i]=deform(selection.positions[i]);
                    // Fields belong to this instantiated component, not an imported asset.
                    var state=cloth.gameObject.AddComponent<DressRestFit>();pendingState=state;state.owner=__instance;state.fitted=mesh;state.cloth=cloth;state.deadline=Time.realtimeSinceStartup+30;
                    pendingRenderer=renderer;originalMesh=original;pendingSetup=setup;pendingExtra=extra;originalSelection=extra.selectionData;
                    pendingData=data;originalBackstop=data.motionConstraint.backstopDistance.value;
                    originalCustomSkinning=data.customSkinningSetting.enable;originalSkinBones=data.customSkinningSetting.skinningBones;
                    originalLocalHash=extra.initData.localHash;originalGlobalHash=extra.initData.globalHash;
                    renderer.sharedMesh=mesh;setup.originalMesh=mesh;extra.selectionData=selection;
                    data.motionConstraint.backstopDistance.value=0;
                    // Cloth proxy pose follows the existing skeleton. Renderer skin
                    // weights/bindposes remain original. The engine rebuilds cached
                    // initialization when its custom-bone list no longer matches.
                    data.customSkinningSetting.enable=true;data.customSkinningSetting.skinningBones=skinBones;
                    extra.initData.localHash=(int)AccessTools.Method(typeof(ClothInitSerializeData),"GetLocalHash").Invoke(extra.initData,null);
                    extra.initData.globalHash=(int)AccessTools.Method(typeof(ClothInitSerializeData),"GetGlobalHash").Invoke(extra.initData,null);
                    active.Add(state);
                    cloth.OnBuildComplete+=(c,success)=>{
                        Plugin.Info("Dress rest fit build: "+c.name+" success="+success+" result="+c.Process.Result.GetResultString()+" info="+c.Process.Result.GetResultInformation());
                        // The original dresses report false/Success from initialization,
                        // then true/Success on completion. Observe completed running state;
                        // never discard an asynchronous build on that interim callback.
                        if(success&&c.IsValid()&&c.Process.IsRunning())state.completed=true;
                    };
                    Plugin.Info("Prepared dress rest fit: "+cloth.name+" vertices="+mesh.vertexCount+" selection="+selection.Count+" moving="+moving+" waistPins="+pinned);
                }
                catch(Exception e)
                {
                    if(pendingRenderer!=null)pendingRenderer.sharedMesh=originalMesh;
                    if(pendingSetup!=null)pendingSetup.originalMesh=originalMesh;
                    if(pendingData!=null){pendingData.motionConstraint.backstopDistance.value=originalBackstop;pendingData.customSkinningSetting.enable=originalCustomSkinning;pendingData.customSkinningSetting.skinningBones=originalSkinBones;}
                    if(pendingExtra!=null){pendingExtra.selectionData=originalSelection;pendingExtra.initData.localHash=originalLocalHash;pendingExtra.initData.globalHash=originalGlobalHash;}
                    if(pendingState!=null)Destroy(pendingState);else if(pending!=null)Destroy(pending);
                    failed.Add(cloth.name);Plugin.Warn("Dress rest fit left original: "+cloth.name+" / "+e.Message);
                }
            }
        }
        internal static void RestoreFor(VisEquipment visual)
        {foreach(var state in new List<DressRestFit>(active))if(state!=null&&state.owner==visual)state.RequestRebuild();}
        internal static void RestoreAll()
        {foreach(var state in new List<DressRestFit>(active))if(state!=null)state.RequestRebuild();}
        internal static void Ensure(VisEquipment visual)
        {
            // Re-enable after an in-session configuration change using Valheim's
            // normal attachment lifecycle, never replace a running simulation mesh.
            foreach(var cloth in visual.GetComponentsInChildren<MagicaCloth>(true))
                if((cloth.name=="Dress1"||cloth.name=="Dress2"||cloth.name=="Dress3")&&cloth.GetComponent<DressRestFit>()==null&&!failed.Contains(cloth.name))
                {currentChest.SetValue(visual,-1);return;}
        }
        void Update()
        {
            if(rebuilding||completed||cloth==null)return;
            if(cloth.IsValid()&&cloth.Process.IsRunning()){completed=true;return;}
            if(Time.realtimeSinceStartup<deadline)return;
            failed.Add(cloth.name);RequestRebuild();Plugin.Warn("Dress fit did not become a valid running simulation; restoring original garment: "+cloth.name);
        }
        void RequestRebuild()
        {
            if(rebuilding||owner==null)return;rebuilding=true;
            // Invalidate only the instantiated visual cache. The next normal equipment
            // update destroys this attachment and builds the original garment again.
            currentChest.SetValue(owner,-1);
        }
        void OnDestroy(){active.Remove(this);if(fitted!=null)Destroy(fitted);}
    }
}
