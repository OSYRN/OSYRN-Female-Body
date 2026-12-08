using System;
using System.IO;
using System.Text;
using MagicaCloth2;
using UnityEngine;
namespace Astra.FemaleOverhaul
{
    internal static class ClothProbe
    {
        internal static void Report(VisEquipment visual,string root,string label)
        {
            if(!TestHarness.Active)return;
            var b=new StringBuilder("model="+visual.GetModelIndex()+"\ndressFitComponents="+visual.GetComponentsInChildren<DressRestFit>(true).Length+"\ncollisionFitComponents="+visual.GetComponentsInChildren<ClothCollisionFit>(true).Length+"\n");
            b.AppendLine("capePhysicsComponents="+visual.GetComponentsInChildren<CapePhysicsFit>(true).Length);
            foreach(var cloth in visual.GetComponentsInChildren<MagicaCloth>(true))
            {
                try {
                var data=cloth.SerializeData;
                b.AppendLine("CLOTH "+cloth.name+" type="+data.clothType+" valid="+cloth.IsValid()+" enabled="+cloth.enabled);
                b.AppendLine(JsonUtility.ToJson(data,true));
                b.AppendLine("PRIVATE "+JsonUtility.ToJson(cloth.GetSerializeData2(),true));
                foreach(var r in data.sourceRenderers)
                {
                    if(r==null){b.AppendLine("SOURCE null");continue;}
                    var skin=r as SkinnedMeshRenderer;
                    b.AppendLine("SOURCE "+r+" original="+cloth.GetOriginalMesh(r)+" custom="+cloth.GetCustomMesh(r));
                    var runtimeMesh=cloth.GetCustomMesh(r);
                    if(runtimeMesh!=null&&runtimeMesh.isReadable)
                    {
                        int maximum=0;float error=0;
                        using(var counts=runtimeMesh.GetBonesPerVertex())using(var weights=runtimeMesh.GetAllBoneWeights())
                        {
                            int cursor=0;foreach(byte count in counts){maximum=Math.Max(maximum,count);float sum=0;for(int i=0;i<count;i++)sum+=weights[cursor++].weight;error=Math.Max(error,Math.Abs(1-sum));}
                        }
                        b.AppendLine("RUNTIME_SKIN vertices="+runtimeMesh.vertexCount+" maximumInfluences="+maximum+" maximumWeightSumError="+error);
                    }
                    if(skin!=null)foreach(var bone in skin.bones)if(bone!=null)b.AppendLine("BONE "+bone.name+" local="+bone.localPosition+" scale="+bone.lossyScale);
                }
                foreach(var c in data.colliderCollisionConstraint.colliderList)
                    if(c!=null)b.AppendLine("COLLIDER "+c.name+" type="+c.GetType().Name+" parent="+(c.transform.parent==null?"none":c.transform.parent.name)+" local="+c.transform.localPosition+" scale="+c.transform.lossyScale+" data="+JsonUtility.ToJson(c));
                } catch(Exception e){b.AppendLine("DIAGNOSTIC ERROR "+e);}
            }
            foreach(var r in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if(r.enabled&&r.gameObject.activeInHierarchy)b.AppendLine("RENDERER "+r.name+" mesh="+(r.sharedMesh==null?"null":r.sharedMesh.name)+" bounds="+r.localBounds);
            File.WriteAllText(Path.Combine(root,"cloth-"+label+".txt"),b.ToString());
        }
    }
}
