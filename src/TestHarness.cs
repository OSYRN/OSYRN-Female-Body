using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace Astra.FemaleOverhaul
{
    // Development-only behavior is gated by an explicit launch flag AND a test-copy marker.
    // It never changes Steam Cloud settings or real save files.
    internal static class TestHarness
    {
        internal static bool Active;
        static string saveRoot,reportRoot;
        static readonly HashSet<string> seen=new HashSet<string>();
        static bool verified;
        static float next;
        internal static VisEquipment inspected;
        static int outfit,capture;
        internal static void Initialize(Harmony h)
        {
            Active=Array.IndexOf(Environment.GetCommandLineArgs(),"--astra-test")>=0;
            if(!Active)return;
            Application.runInBackground=true;
            try
            {
                string sandbox=Path.GetFullPath(Path.Combine(Paths.GameRootPath,".."));
                string marker=Path.Combine(sandbox,"ASTRA-ISOLATED-TEST.txt");
                if(!File.Exists(marker)||File.ReadAllText(marker).Trim()!="Astra-Valheim-FemaleOverhaul isolated test only")throw new Exception("Missing isolation marker");
                if(!string.Equals(new DirectoryInfo(Paths.GameRootPath).Name,"Valheim",StringComparison.OrdinalIgnoreCase)||new DirectoryInfo(sandbox).Name!="sandbox")throw new Exception("Unexpected test location");
                saveRoot=Path.Combine(sandbox,"saves");reportRoot=Path.GetFullPath(Path.Combine(sandbox,"..","tests","results"));
                Directory.CreateDirectory(saveRoot);Directory.CreateDirectory(reportRoot);
                var cloud=AccessTools.PropertyGetter(typeof(FileHelpers),"CloudStorageSupported");
                var enabled=AccessTools.PropertyGetter(typeof(FileHelpers),"CloudStorageSupportedAndEnabled");
                var saves=AccessTools.Method(typeof(Utils),"GetSaveDataPath");
                if(cloud==null||enabled==null||saves==null)throw new Exception("Save API changed; refuse unsafe test launch");
                h.Patch(cloud,prefix:new HarmonyMethod(typeof(TestHarness),nameof(NoCloud)));
                h.Patch(enabled,prefix:new HarmonyMethod(typeof(TestHarness),nameof(NoCloud)));
                h.Patch(saves,prefix:new HarmonyMethod(typeof(TestHarness),nameof(IsolatedPath)));
                Utils.SetSaveDataPath(saveRoot);
                if(FileHelpers.CloudStorageSupported||FileHelpers.CloudStorageSupportedAndEnabled)throw new Exception("Cloud isolation check failed");
                Plugin.Info("TEST ISOLATION ACTIVE: "+saveRoot+"; cloud storage unavailable to this process.");
                GameplayProbe.Initialize(h,reportRoot);
            }
            catch(Exception e)
            {
                Plugin.Warn("TEST ABORT: "+e);
                Environment.Exit(90); // Fail closed before the menu can enumerate existing profiles.
            }
        }
        static bool NoCloud(ref bool __result){__result=false;return false;}
        static bool IsolatedPath(ref string __result){__result=saveRoot;return false;}
        internal static void Tick()
        {
            if(!Active)return;
            AnimationAudit.Tick(reportRoot,inspected);
            GameplayProbe.Tick();
            ArmTransitionAudit.Tick(reportRoot);
            if(Input.GetKeyDown(KeyCode.F6)){Plugin.Enabled.Value=!Plugin.Enabled.Value;Plugin.Info("TEST shape enabled="+Plugin.Enabled.Value);}
            if(Input.GetKeyDown(KeyCode.F7)&&inspected!=null)
            {
                outfit=(outfit+1)%4;
                string[] names={"","ArmorRags","ArmorLeather","ArmorIron"};
                inspected.SetChestItem(outfit==0?0:(names[outfit]+"Chest").GetStableHashCode());
                inspected.SetLegItem(outfit==0?0:(names[outfit]+"Legs").GetStableHashCode());
                Plugin.Info("TEST outfit="+names[outfit]);
            }
            if(Input.GetKeyDown(KeyCode.F8))ScreenCapture.CaptureScreenshot(Path.Combine(reportRoot,"capture-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+(capture++)+".png"));
            if(Time.unscaledTime<next)return;next=Time.unscaledTime+1;
            if(!verified)
            {
                File.WriteAllText(Path.Combine(reportRoot,"isolation.txt"),"Active local save root: "+saveRoot+"\nCloudStorageSupported="+FileHelpers.CloudStorageSupported+"\nCloudStorageSupportedAndEnabled="+FileHelpers.CloudStorageSupportedAndEnabled+"\nGame="+global::Version.GetVersionString()+"\nUnity="+Application.unityVersion+"\n");
                verified=true;
            }
        }
        internal static void Inspect(VisEquipment v)
        {
            if(!Active||v==null||!v.m_isPlayer||v.m_models==null||v.m_bodyModel==null)return;
            inspected=v;
            if(v.GetModelIndex()==0&&seen.Add("male-reference-check"))File.WriteAllText(Path.Combine(reportRoot,"male-check.txt"),"Male body mesh reference is original="+(v.m_bodyModel.sharedMesh==v.m_models[0].m_mesh));
            for(int i=0;i<v.m_models.Length;i++)
            {
                var mesh=v.m_models[i].m_mesh;if(mesh==null)continue;
                string key="body-"+i+"-"+mesh.name;if(!seen.Add(key))continue;
                Report(key,v.m_bodyModel,mesh);
                if(mesh.isReadable)ExportObj(key,mesh);
            }
        }
        internal static void InspectEquipment(GameObject item,SkinnedMeshRenderer renderer)
        {
            if(!Active||renderer.sharedMesh==null)return;
            string key="equipment-"+outfit+"-"+item.name+"-"+renderer.name;
            if(seen.Add(key))Report(key,renderer,renderer.sharedMesh);
        }
        internal static void RecordMesh(SkinnedMeshRenderer r,Mesh original,Mesh modified)
        {
            if(!Active)return;
            string key="modified-"+Plugin.BodyShape.Value.ToString().ToLowerInvariant()+"-"+original.name;
            if(seen.Add(key))
            {
                Report(key,r,modified);ExportObj(key,modified);
                var b=new StringBuilder();bool bind=original.bindposes.Length==modified.bindposes.Length;
                for(int i=0;bind&&i<original.bindposes.Length;i++)bind&=original.bindposes[i]==modified.bindposes[i];
                bool uv=true;var aUv=original.uv;var bUv=modified.uv;for(int i=0;i<aUv.Length;i++)uv&=(aUv[i]-bUv[i]).sqrMagnitude<1e-12f;
                bool skin=true;float maxSumError=0;int maxInfluences=0;
                using(var ac=original.GetBonesPerVertex())using(var aw=original.GetAllBoneWeights())using(var bc=modified.GetBonesPerVertex())using(var bw=modified.GetAllBoneWeights())
                {
                    int ai=0,bi=0;for(int v=0;v<bc.Length;v++)
                    {
                        float sum=0;maxInfluences=Math.Max(maxInfluences,bc[v]);
                        if(v<ac.Length){skin&=ac[v]==bc[v];for(int j=0;j<ac[v];j++){skin&=aw[ai+j].boneIndex==bw[bi+j].boneIndex&&Math.Abs(aw[ai+j].weight-bw[bi+j].weight)<.00005f;}ai+=ac[v];}
                        for(int j=0;j<bc[v];j++)sum+=bw[bi+j].weight;bi+=bc[v];maxSumError=Math.Max(maxSumError,Math.Abs(sum-1));
                    }
                }
                b.AppendLine("originalVertices="+original.vertexCount+" refinedVertices="+modified.vertexCount);
                b.AppendLine("originalBindPosesUnchanged="+bind+" originalVertexUVsUnchanged="+uv+" originalSkinWeightsUnchanged="+skin);
                b.AppendLine("maximumWeightSumError="+maxSumError+" maximumInfluences="+maxInfluences);
                File.WriteAllText(Path.Combine(reportRoot,Safe(key)+"-invariants.txt"),b.ToString());
            }
        }
        internal static void RecordVariant(string variant,string name,Mesh mesh)
        {
            if(Active&&seen.Add(variant+"-reference-"+name))ExportObj(variant+"-reference-"+name,mesh);
        }
        static string Safe(string s){foreach(char c in Path.GetInvalidFileNameChars())s=s.Replace(c,'_');return s;}
        static void Report(string key,SkinnedMeshRenderer r,Mesh mesh)
        {
            var text=new StringBuilder();text.AppendLine("mesh="+mesh.name+" vertices="+mesh.vertexCount+" submeshes="+mesh.subMeshCount+" readable="+mesh.isReadable);
            text.AppendLine("bounds="+mesh.bounds+" localToWorld="+r.transform.localToWorldMatrix);
            text.AppendLine("root="+(r.rootBone==null?"null":r.rootBone.name));
            foreach(var m in r.sharedMaterials)if(m!=null)text.AppendLine("material="+m.name+" shader="+m.shader.name);
            var bones=r.bones;var bind=mesh.bindposes;
            for(int i=0;i<bones.Length;i++)text.AppendLine("bone["+i+"]="+(bones[i]==null?"null":bones[i].name)+" bind="+(i<bind.Length?bind[i].ToString():"missing"));
            File.WriteAllText(Path.Combine(reportRoot,Safe(key)+".txt"),text.ToString());
        }
        static void ExportObj(string key,Mesh mesh)
        {
            // Local inspection only. These copyrighted mesh exports are excluded from Git/package.
            var b=new StringBuilder("# Local Valheim inspection; DO NOT DISTRIBUTE\n");
            foreach(var v in mesh.vertices)b.AppendFormat(CultureInfo.InvariantCulture,"v {0:R} {1:R} {2:R}\n",v.x,v.y,v.z);
            var tris=mesh.triangles;for(int i=0;i<tris.Length;i+=3)b.AppendFormat("f {0} {1} {2}\n",tris[i]+1,tris[i+1]+1,tris[i+2]+1);
            File.WriteAllText(Path.Combine(reportRoot,Safe(key)+".obj"),b.ToString());
        }
    }
}
