using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Astra.FemaleOverhaul
{
    [BepInPlugin(Id,"OSYRN Female Body","0.9.4")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id="local.astra.valheim.femaleoverhaul";
        internal static Plugin Instance;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<BodyType> BodyShape;
#if SLIM_DOWNLOAD
        internal const BodyType DownloadBodyType=BodyType.Slim;
#else
        internal const BodyType DownloadBodyType=BodyType.Curvy;
#endif
        internal static readonly Dictionary<int,MeshFitter.State> Meshes=new Dictionary<int,MeshFitter.State>();
        static readonly FieldInfo Chest=AccessTools.Field(typeof(VisEquipment),"m_chestItemInstances");
        static readonly FieldInfo Legs=AccessTools.Field(typeof(VisEquipment),"m_legItemInstances");
        static readonly FieldInfo ChestHash=AccessTools.Field(typeof(VisEquipment),"m_currentChestItemHash");
        static readonly FieldInfo LegsHash=AccessTools.Field(typeof(VisEquipment),"m_currentLegItemHash");
        static readonly FieldInfo Utility=AccessTools.Field(typeof(VisEquipment),"m_utilityItemInstances");
        static readonly FieldInfo UtilityHash=AccessTools.Field(typeof(VisEquipment),"m_currentUtilityItemHash");
        static readonly FieldInfo Trinket=AccessTools.Field(typeof(VisEquipment),"m_trinketItemInstances");
        static readonly FieldInfo TrinketHash=AccessTools.Field(typeof(VisEquipment),"m_currentTrinketItemHash");
        Harmony harmony;
        float cleanupAt;
        static readonly HashSet<string> warnings=new HashSet<string>();
        internal new static void Info(string text){Instance.Logger.LogInfo(text);}
        internal static void Warn(string text){if(warnings.Add(text))Instance.Logger.LogWarning(text);}
        void Awake()
        {
            Instance=this;
            Enabled=Config.Bind("General","Enabled",true,"Enable the female body and outfit refits.");
            BodyShape=Config.Bind("General","BodyType",DownloadBodyType,"Selected automatically by the installed Curvy or Slim download.");
            // Replacing one download with the other also replaces any saved selection.
            BodyShape.Value=DownloadBodyType;
            harmony=new Harmony(Id);
            TestHarness.Initialize(harmony);
            try{PostureClipOverrides.Initialize();}catch(Exception e){Warn("Posture clips left vanilla: "+e.Message);}
            harmony.Patch(AccessTools.Method(typeof(VisEquipment),"UpdateBaseModel"),
                prefix:new HarmonyMethod(typeof(Plugin),nameof(BeforeBase)),postfix:new HarmonyMethod(typeof(Plugin),nameof(AfterBase)));
            harmony.Patch(AccessTools.Method(typeof(VisEquipment),"UpdateEquipmentVisuals"),
                postfix:new HarmonyMethod(typeof(Plugin),nameof(AfterEquipment)));
            harmony.Patch(AccessTools.Method(typeof(VisEquipment),"SetupCloth"),
                prefix:new HarmonyMethod(typeof(DressRestFit),nameof(DressRestFit.BeforeSetup)));
            Enabled.SettingChanged+=(s,e)=>ReleaseAll();
            BodyShape.SettingChanged+=(s,e)=>{ReleaseAll();Info("Body type: "+BodyShape.Value);};
            Info("Slim posture development preview 0.9.4 loaded: "+BodyShape.Value);
        }
        static bool Female(VisEquipment v){return Enabled.Value&&v!=null&&v.m_isPlayer&&!v.m_isArmorStand&&v.GetModelIndex()==1;}
        static void BeforeBase(VisEquipment __instance)
        {
            // Let vanilla compare its own model mesh, avoiding forced material resets every frame.
            MeshFitter.State s;
            if(__instance.m_bodyModel!=null&&Meshes.TryGetValue(__instance.m_bodyModel.GetInstanceID(),out s))s.Restore();
        }
        static void AfterBase(VisEquipment __instance)
        {
            try
            {
                TestHarness.Inspect(__instance);
                if(!Female(__instance))return;
                var body=__instance.m_bodyModel;
                if(body==null||__instance.m_models==null||__instance.m_models.Length<2)return;
                MeshFitter.Apply(body,__instance.m_models[1].m_mesh,body,__instance.m_models[1].m_mesh,false);
                PostureClipOverrides.Ensure(__instance);
            }catch(Exception e){Warn("Body left vanilla: "+e.Message);}
        }
        static void AfterEquipment(VisEquipment __instance)
        {
            try
            {
                if(!Female(__instance)){RestoreEquipment(__instance);DressRestFit.RestoreFor(__instance);ClothCollisionFit.Restore(__instance);CapePhysicsFit.Restore(__instance);return;}
                DressRestFit.Ensure(__instance);
                CapePhysicsFit.Apply(__instance);
                ClothCollisionFit.Apply(__instance);
                var body=__instance.m_bodyModel;
                if(body==null||__instance.m_models.Length<2)return;
                foreach(var field in new[]{Chest,Legs,Utility,Trinket})
                {
                    int hash=(int)(field==Chest?ChestHash:field==Legs?LegsHash:field==Utility?UtilityHash:TrinketHash).GetValue(__instance);
                    bool rigid;bool supported=EquipmentFits.TryGet(hash,out rigid);
                    bool legacy=EquipmentFits.WasV04(hash);
                    var list=field.GetValue(__instance) as List<GameObject>;
                    if(list==null)continue;
                    foreach(var item in list)
                    {
                        if(item==null)continue;
                        // Generic attachment names are not item identities: gate by equipped item hashes.
                        foreach(var renderer in item.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        {
                            TestHarness.InspectEquipment(item,renderer);
                            if(!supported||renderer.GetComponent<Cloth>()!=null)continue;
                            bool cloth=false;foreach(var c in item.GetComponentsInChildren<Component>(true))if(c!=null&&c.GetType().FullName.Contains("MagicaCloth"))cloth=true;
                            if(cloth)continue;
                            MeshFitter.State s;var source=Meshes.TryGetValue(renderer.GetInstanceID(),out s)?s.Original:renderer.sharedMesh;
                            MeshFitter.Apply(renderer,source,body,__instance.m_models[1].m_mesh,rigid,legacy);
                        }
                    }
                }
            }catch(Exception e){Warn("Equipment left vanilla: "+e.Message);}
        }
        static void RestoreEquipment(VisEquipment v)
        {
            foreach(var r in v.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {MeshFitter.State s;if(Meshes.TryGetValue(r.GetInstanceID(),out s))s.Restore();}
        }
        void Update()
        {
            TestHarness.Tick();
            if(Time.unscaledTime<cleanupAt)return;cleanupAt=Time.unscaledTime+2;
            var dead=new List<int>();foreach(var kv in Meshes)if(kv.Value.Renderer==null)dead.Add(kv.Key);
            foreach(int id in dead){Meshes[id].Dispose();Meshes.Remove(id);}
        }
        static void ReleaseAll(){PostureClipOverrides.RestoreAll();DressRestFit.RestoreAll();ClothCollisionFit.ReleaseAll();CapePhysicsFit.ReleaseAll();foreach(var s in Meshes.Values)s.Dispose();Meshes.Clear();ReadableMesh.Clear();}
        void OnDestroy(){ReleaseAll();PostureClipOverrides.Shutdown();if(harmony!=null)harmony.UnpatchSelf();}
    }
}
