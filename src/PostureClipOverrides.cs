using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace Astra.FemaleOverhaul
{
    // Each actor gets its own override controller. Original clips and shared controllers are never edited.
    internal static class PostureClipOverrides
    {
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<bool> WeaponsEnabled;
        internal static readonly HashSet<string> UnarmedNames=new HashSet<string>{"IdleTweaked","Walk New","Jog New","Jog New Fast","Run New"};
        internal static readonly HashSet<string> WeaponNames=new HashSet<string>{"IdleTweaked","Walk New Sword Right","Jog New Sword Right","Jog New Sword Right Fast","Run New Sword Right","Walk New Dual Wield","Jog New Dual Wield","Jog New Dual Wield Fast","Run New Dual Wield"};
        internal static bool Active;
        internal static readonly Dictionary<string,AnimationClip> Clips=new Dictionary<string,AnimationClip>();
        internal static readonly HashSet<SlimPosturePlayer> Players=new HashSet<SlimPosturePlayer>();
        static AssetBundle bundle;
        internal static void Initialize()
        {
            Enabled=Plugin.Instance.Config.Bind("Animation posture","Enabled",true,"Use Slim female posture clips. Requires the matching posture asset bundle.");
            WeaponsEnabled=Plugin.Instance.Config.Bind("Animation posture","OneHandedWeapons",true,"Also relax one-handed weapon and shield carrying poses. Attack, block, bow and two-handed animations remain vanilla.");
            string path=Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location),"slimposture");
            if(!File.Exists(path)){Plugin.Info("Posture preview bundle absent; original animations retained.");return;}
            bundle=AssetBundle.LoadFromFile(path);
            if(bundle==null)throw new InvalidOperationException("Could not load Slim posture bundle");
            var clips=new Dictionary<string,AnimationClip>();
            foreach(var clip in bundle.LoadAllAssets<AnimationClip>())
                if(UnarmedNames.Contains(clip.name)||WeaponNames.Contains(clip.name))clips.Add(clip.name,clip);
            if(clips.Count!=13)throw new InvalidOperationException("Posture bundle must contain all thirteen validated clips");
            foreach(var pair in clips)Clips.Add(pair.Key,pair.Value);
            Active=true;
            Enabled.SettingChanged+=(s,e)=>RestoreAll();
            WeaponsEnabled.SettingChanged+=(s,e)=>RestoreAll();
            Plugin.Info("Slim posture clips ready: five unarmed and eight weapon locomotion clips, with shared idle; female Slim actors only.");
        }
        internal static void Ensure(VisEquipment visual)
        {
            if(!Active||visual==null||!visual.m_isPlayer||visual.m_isArmorStand)return;
            var component=visual.GetComponent<SlimPosturePlayer>();
            if(component==null)component=visual.gameObject.AddComponent<SlimPosturePlayer>();
            component.Visual=visual;
        }
        internal static void RestoreAll()
        {
            foreach(var actor in Players.ToArray())if(actor!=null)actor.UseVanillaController();
        }
        internal static void Shutdown()
        {
            Active=false;RestoreAll();
            foreach(var actor in Players.ToArray())if(actor!=null)UnityEngine.Object.Destroy(actor);
            Clips.Clear();if(bundle!=null){bundle.Unload(false);bundle=null;}
        }
    }
    internal sealed class SlimPosturePlayer:MonoBehaviour
    {
        internal VisEquipment Visual;
        static readonly FieldInfo Right=AccessTools.Field(typeof(Humanoid),"m_rightItem");
        static readonly FieldInfo Left=AccessTools.Field(typeof(Humanoid),"m_leftItem");
        static readonly FieldInfo VisualRight=AccessTools.Field(typeof(VisEquipment),"m_currentRightItemHash");
        static readonly FieldInfo VisualLeft=AccessTools.Field(typeof(VisEquipment),"m_currentLeftItemHash");
        Animator animator;
        RuntimeAnimatorController original;
        AnimatorOverrideController modified;
        AnimatorOverrideController armed;
        AnimatorOverrideController vanilla;
        internal bool IsApplied{get{return animator!=null&&((modified!=null&&animator.runtimeAnimatorController==modified)||(armed!=null&&animator.runtimeAnimatorController==armed));}}
        internal string AppliedMode{get{return !IsApplied?"vanilla":animator.runtimeAnimatorController==armed?"one-handed":"unarmed";}}
        void Awake(){PostureClipOverrides.Players.Add(this);}
        void LateUpdate()
        {
            if(Visual==null||Visual.m_bodyModel==null)return;
            if(animator==null)animator=Visual.m_bodyModel.GetComponentInParent<Animator>();
            if(animator==null||animator.runtimeAnimatorController==null)return;
            var player=Visual.GetComponentInParent<Player>();
            bool fields=Right!=null&&Left!=null&&VisualRight!=null&&VisualLeft!=null;
            var right=player!=null&&fields?Right.GetValue(player) as ItemDrop.ItemData:null;
            var left=player!=null&&fields?Left.GetValue(player) as ItemDrop.ItemData:null;
            int rightHash=fields?(int)VisualRight.GetValue(Visual):-1,leftHash=fields?(int)VisualLeft.GetValue(Visual):-1;
            bool unarmed=fields&&right==null&&left==null&&rightHash==0&&leftHash==0;
            bool oneHanded=fields&&right!=null&&right.m_dropPrefab!=null
                &&right.m_shared.m_itemType==ItemDrop.ItemData.ItemType.OneHandedWeapon
                &&right.m_shared.m_animationState==ItemDrop.ItemData.AnimationState.OneHanded
                &&rightHash==right.m_dropPrefab.name.GetStableHashCode()
                &&(left==null?leftHash==0:left.m_dropPrefab!=null&&left.m_shared.m_itemType==ItemDrop.ItemData.ItemType.Shield&&leftHash==left.m_dropPrefab.name.GetStableHashCode())
                &&PostureClipOverrides.WeaponsEnabled.Value;
            bool eligible=PostureClipOverrides.Active&&Plugin.Enabled.Value&&Plugin.BodyShape.Value==BodyType.Slim&&PostureClipOverrides.Enabled.Value
                &&Visual.GetModelIndex()==1&&player!=null&&(unarmed||oneHanded)
                &&!player.InAttack()&&!player.IsBlocking()&&!player.IsDrawingBow()&&!player.IsSwimming()&&!player.IsDead()&&!player.IsTeleporting();
            if(!eligible){UseVanillaController();return;}
            if(original!=null&&animator.runtimeAnimatorController!=original&&animator.runtimeAnimatorController!=modified&&animator.runtimeAnimatorController!=armed&&animator.runtimeAnimatorController!=vanilla)
            {DestroyControllers();original=null;}
            if(original==null)original=animator.runtimeAnimatorController;
            var desired=oneHanded?armed:modified;
            if(desired==null)
            {
                desired=new AnimatorOverrideController(original);
                var overrides=new List<KeyValuePair<AnimationClip,AnimationClip>>();desired.GetOverrides(overrides);
                var found=new HashSet<string>();
                var allowed=oneHanded?PostureClipOverrides.WeaponNames:PostureClipOverrides.UnarmedNames;
                for(int i=0;i<overrides.Count;i++)
                {
                    AnimationClip replacement;
                    if(allowed.Contains(overrides[i].Key.name)&&PostureClipOverrides.Clips.TryGetValue(overrides[i].Key.name,out replacement))
                    {found.Add(overrides[i].Key.name);overrides[i]=new KeyValuePair<AnimationClip,AnimationClip>(overrides[i].Key,replacement);}
                }
                if(found.Count!=allowed.Count)
                {UnityEngine.Object.Destroy(desired);Restore();enabled=false;Plugin.Warn("Unexpected animation controller; posture left unchanged.");return;}
                desired.ApplyOverrides(overrides);
                if(oneHanded)armed=desired;else modified=desired;
            }
            // Unity preserves the current state when swapping an override based on the same controller.
            if(animator.runtimeAnimatorController!=desired)ArmTransitionAudit.Assign(animator,desired);
        }
        internal void Restore()
        {
            if(animator!=null&&original!=null&&(IsApplied||animator.runtimeAnimatorController==vanilla))ArmTransitionAudit.Assign(animator,original);
        }
        internal void UseVanillaController()
        {
            if(animator==null||original==null)return;
            var current=animator.runtimeAnimatorController;
            if(current==original||current==vanilla)return;
            if(current!=modified&&current!=armed)return; // Respect another mod taking ownership.
            // Returning directly to the base controller can restart its entry state and
            // discard a running transition. A native-clip override on the same base
            // preserves the state machine while keeping every unsupported/combat clip vanilla.
            if(vanilla==null)vanilla=new AnimatorOverrideController(original);
            ArmTransitionAudit.Assign(animator,vanilla);
        }
        void DestroyControllers(){if(modified!=null)UnityEngine.Object.Destroy(modified);if(armed!=null)UnityEngine.Object.Destroy(armed);if(vanilla!=null)UnityEngine.Object.Destroy(vanilla);modified=null;armed=null;vanilla=null;}
        void OnDisable(){Restore();}
        void OnDestroy(){Restore();PostureClipOverrides.Players.Remove(this);DestroyControllers();}
    }
}
