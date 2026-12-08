using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Astra.FemaleOverhaul
{
    // Test-only, synchronous snapshots: all variants use the exact same animated bone pose.
    internal static class ComparisonStudio
    {
        internal static void Capture(VisEquipment visual,string directory,string label,bool closeups=false,bool bodyTypes=false)
        {
            if(!TestHarness.Active||visual==null)return;
            Directory.CreateDirectory(directory);
            var oldAmbient=RenderSettings.ambientMode;var oldColor=RenderSettings.ambientLight;
            float oldReflection=RenderSettings.reflectionIntensity;bool oldFog=RenderSettings.fog;
            var lights=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            var enabled=new List<Light>();foreach(var l in lights)if(l.enabled){enabled.Add(l);l.enabled=false;}
            var stage=new GameObject("Astra comparison stage");stage.transform.position=new Vector3(0,-20000,0);
            var assets=new List<UnityEngine.Object>();
            var actor=visual.GetComponentInParent<Player>();var actorFrame=actor!=null?actor.transform:visual.transform.root;
            var diagnostics=new System.Text.StringBuilder();
            if(visual.GetComponentsInChildren<MagicaCloth2.MagicaCloth>(true).Length>0)
                diagnostics.AppendLine("CLOTH LIMIT: body variants share the current live simulated garment; they are not historical cloth-simulation reconstructions. Separate cloth enabled/disabled trials are reported independently.");
            try
            {
                RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.52f,.52f,.52f);
                RenderSettings.reflectionIntensity=0;RenderSettings.fog=false;
                var cameraObject=new GameObject("Astra comparison camera");cameraObject.transform.SetParent(stage.transform,false);
                var camera=cameraObject.AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.orthographicSize=1.25f;
                camera.aspect=.75f;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.13f,.17f,.20f);
                camera.cullingMask=1<<30;camera.nearClipPlane=.05f;camera.farClipPlane=20;camera.allowHDR=false;
                var rt=new RenderTexture(768,1024,24,RenderTextureFormat.ARGB32);rt.antiAliasing=4;assets.Add(rt);camera.targetTexture=rt;
                var lightObject=new GameObject("Astra comparison key");lightObject.transform.SetParent(stage.transform,false);
                var key=lightObject.AddComponent<Light>();key.type=LightType.Directional;key.intensity=1.15f;key.color=Color.white;key.cullingMask=1<<30;key.shadows=LightShadows.None;
                string[] views={"front","side","rear","three-quarter","rear-three-quarter"};float[] angles={0,90,180,45,135};
                // Equipment smoke captures use the live preview only. Body captures
                // compare vanilla, the published body, and this preview in one pose.
                bool candidateOnly=(label.StartsWith("rc-")||label.StartsWith("weaponreview-")||label.StartsWith("audit-"))&&!bodyTypes;
                string[] variants=bodyTypes?new[]{"curvy","refined"}:candidateOnly?new[]{"refined"}:new[]{"vanilla","published","refined"};
                for(int variant=0;variant<variants.Length;variant++)
                {
                    var objects=new List<GameObject>();
                    foreach(var renderer in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if(!renderer.enabled||!renderer.gameObject.activeInHierarchy||renderer.sharedMesh==null)continue;
                        var current=renderer.sharedMesh;MeshFitter.State state;
                        if(Plugin.Meshes.TryGetValue(renderer.GetInstanceID(),out state)&&current==state.Modified)
                        {
                            if(variants[variant]=="vanilla")renderer.sharedMesh=state.Original;
                            else if(variant<variants.Length-1)renderer.sharedMesh=MeshFitter.Comparison(state,visual,variants[variant]);
                        }
                        var baked=new Mesh();assets.Add(baked);
                        try{renderer.BakeMesh(baked,false);}finally{renderer.sharedMesh=current;}
                        // Valheim's skeleton bakes inherited model scale into the snapshot already.
                        // Applying localToWorldMatrix here would apply its ~95x scale twice.
                        Matrix4x4 map=actorFrame.worldToLocalMatrix*Matrix4x4.TRS(renderer.transform.position,renderer.transform.rotation,Vector3.one);
                        var vertices=baked.vertices;var normals=baked.normals;var tangents=baked.tangents;
                        for(int i=0;i<vertices.Length;i++)
                        {
                            vertices[i]=map.MultiplyPoint3x4(vertices[i]);
                            if(normals.Length==vertices.Length)normals[i]=map.inverse.transpose.MultiplyVector(normals[i]).normalized;
                            if(tangents.Length==vertices.Length)
                            {var t=map.MultiplyVector(new Vector3(tangents[i].x,tangents[i].y,tangents[i].z)).normalized;tangents[i]=new Vector4(t.x,t.y,t.z,tangents[i].w);}
                        }
                        baked.vertices=vertices;if(normals.Length==vertices.Length)baked.normals=normals;if(tangents.Length==vertices.Length)baked.tangents=tangents;baked.RecalculateBounds();
                        diagnostics.AppendLine("variant="+variant+" renderer="+renderer.name+" bounds="+baked.bounds+" skinQuality="+renderer.quality);
                        var obj=new GameObject(renderer.name);obj.layer=30;obj.transform.SetParent(stage.transform,false);objects.Add(obj);
                        obj.AddComponent<MeshFilter>().sharedMesh=baked;var mr=obj.AddComponent<MeshRenderer>();mr.sharedMaterials=renderer.sharedMaterials;
                        var props=new MaterialPropertyBlock();renderer.GetPropertyBlock(props);
                        // Use the game's hair tint property on the staged hair only.
                        // Both shapes are baked from this same pose in one synchronous call.
                        if(bodyTypes&&renderer.name=="hair6")props.SetColor("_SkinColor",variants[variant]=="curvy"?new Color(.85f,.72f,.44f):new Color(.025f,.025f,.025f));
                        mr.SetPropertyBlock(props);
                    }
                    // Include actual weapon/shield meshes parented to the original hand bones.
                    foreach(var filter in visual.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var originalRenderer=filter.GetComponent<MeshRenderer>();
                        if(originalRenderer==null||!originalRenderer.enabled||!filter.gameObject.activeInHierarchy||filter.sharedMesh==null)continue;
                        // Include all active static attachments, including helmets and utility pieces.
                        var readable=ReadableMesh.Get(filter.sharedMesh);if(readable==null)throw new InvalidOperationException("Cannot capture static attachment "+filter.name);
                        var baked=UnityEngine.Object.Instantiate(readable);assets.Add(baked);
                        var map=actorFrame.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                        var vv=baked.vertices;var nn=baked.normals;
                        for(int i=0;i<vv.Length;i++){vv[i]=map.MultiplyPoint3x4(vv[i]);if(nn.Length==vv.Length)nn[i]=map.inverse.transpose.MultiplyVector(nn[i]).normalized;}
                        baked.vertices=vv;if(nn.Length==vv.Length)baked.normals=nn;baked.RecalculateBounds();
                        var obj=new GameObject(filter.name);obj.layer=30;obj.transform.SetParent(stage.transform,false);objects.Add(obj);
                        obj.AddComponent<MeshFilter>().sharedMesh=baked;var mr=obj.AddComponent<MeshRenderer>();mr.sharedMaterials=originalRenderer.sharedMaterials;
                        var props=new MaterialPropertyBlock();originalRenderer.GetPropertyBlock(props);mr.SetPropertyBlock(props);
                        diagnostics.AppendLine("variant="+variant+" handAttachment="+filter.name);
                    }
                    string[] regions=closeups?new[]{"upper-back"}:new[]{"full"};
                    foreach(string region in regions)
                    for(int view=0;view<views.Length;view++)
                    {
                        var direction=Quaternion.Euler(0,angles[view],0)*Vector3.forward;
                        var focus=Vector3.up*1.03f;camera.orthographicSize=1.25f;
                        if(closeups)
                        {
                            Transform upper=null,elbow=null,hand=null;
                            foreach(var bone in visual.m_bodyModel.bones)
                            {if(bone.name=="RightArm")upper=bone;if(bone.name=="RightForeArm")elbow=bone;if(bone.name=="RightHand")hand=bone;}
                            if(upper==null||elbow==null||hand==null)throw new InvalidOperationException("Missing arm bones for comparison framing");
                            var point=region=="shoulder"?upper.position:region=="upper-arm"?(upper.position+elbow.position)*.5f:region=="elbow"?elbow.position:region=="forearm"?(elbow.position+hand.position)*.5f:hand.position;
                            focus=actorFrame.InverseTransformPoint(point);camera.orthographicSize=region=="upper-arm"?.34f:region=="forearm"?.30f:.26f;
                        }
                        if(closeups&&region=="feet")
                        {
                            var feet=Vector3.zero;int feetCount=0;
                            foreach(var bone in visual.m_bodyModel.bones)
                                if(bone.name=="LeftFoot"||bone.name=="RightFoot")
                                {feet+=actorFrame.InverseTransformPoint(bone.position);feetCount++;}
                            if(feetCount!=2)throw new InvalidOperationException("Missing feet for comparison framing");
                            focus=feet/feetCount;camera.orthographicSize=.44f;
                        }
                        if(closeups&&region=="upper-back")
                        {
                            foreach(var bone in visual.m_bodyModel.bones)if(bone.name=="Spine1")focus=actorFrame.InverseTransformPoint(bone.position);
                            focus=Vector3.up*1.43f;camera.orthographicSize=.56f;
                        }
                        var target=stage.transform.position+focus;
                        camera.transform.position=target+direction*4;camera.transform.LookAt(target);
                        key.transform.rotation=camera.transform.rotation*Quaternion.Euler(35,-30,0);
                        camera.Render();var old=RenderTexture.active;RenderTexture.active=rt;
                        var image=new Texture2D(768,1024,TextureFormat.RGB24,false);
                        try{image.ReadPixels(new Rect(0,0,768,1024),0,0);image.Apply();File.WriteAllBytes(Path.Combine(directory,label+(closeups?"-"+region:"")+"-"+variants[variant]+"-"+views[view]+".png"),image.EncodeToPNG());}
                        finally{UnityEngine.Object.Destroy(image);RenderTexture.active=old;}
                    }
                    foreach(var obj in objects){obj.SetActive(false);UnityEngine.Object.Destroy(obj);}
                }
                File.WriteAllText(Path.Combine(directory,label+(closeups?"-closeups":"")+"-capture.txt"),(candidateOnly?"Live equipment on the proposed Slim back/shoulder body; current simulated garment.\n":"Runtime skinned mesh snapshots: vanilla / published Slim 0.8.0 / proposed Slim 0.8.1, original materials/property blocks; identical bone pose for all variants.\n")+"768x1024 orthographic; full size 1.25, shoulder/elbow/wrist .26, upper arm .34, forearm .30; four yaw views 0/90/180/45; fixed key and ambient light; no environmental lights/fog/reflection.\nmodel="+visual.GetModelIndex()+"\n"+diagnostics);
                Plugin.Info("TEST comparison captured: "+label);
            }
            finally
            {
                UnityEngine.Object.Destroy(stage);foreach(var asset in assets)UnityEngine.Object.Destroy(asset);
                foreach(var l in enabled)if(l!=null)l.enabled=true;
                RenderSettings.ambientMode=oldAmbient;RenderSettings.ambientLight=oldColor;RenderSettings.reflectionIntensity=oldReflection;RenderSettings.fog=oldFog;
            }
        }
    }
}
