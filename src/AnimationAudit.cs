using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Astra.FemaleOverhaul
{
    // Development only. Never runs outside the existing fail-closed sandbox guard.
    // Sampling is restricted to the menu actor: no saved character or world is loaded.
    internal static class AnimationAudit
    {
        static bool inventoried;
        static float poll;
        static GameObject auditActor;
        static AssetBundle baselineBundle;
        static AssetBundle previousBundle;
        static PoseRecord lastPose;
        sealed class PoseRecord
        {
            internal readonly Vector3[] Positions=new Vector3[(int)HumanBodyBones.LastBone];
            internal readonly Quaternion[] Rotations=new Quaternion[(int)HumanBodyBones.LastBone];
            internal readonly bool[] Present=new bool[(int)HumanBodyBones.LastBone];
        }
        internal static void Tick(string root, VisEquipment visual)
        {
            if (!TestHarness.Active || Player.m_localPlayer != null) return;
            if(auditActor==null)
            {
                var menu=UnityEngine.Object.FindFirstObjectByType<FejdStartup>();
                if(menu==null||menu.m_playerPrefab==null||Time.unscaledTime<10)return;
                bool oldInit=ZNetView.m_forceDisableInit;
                try{ZNetView.m_forceDisableInit=true;auditActor=UnityEngine.Object.Instantiate(menu.m_playerPrefab,new Vector3(0,-1000,0),Quaternion.identity);}
                finally{ZNetView.m_forceDisableInit=oldInit;}
                auditActor.name="Astra unsaved animation audit actor";
                var body=auditActor.GetComponent<Rigidbody>();if(body!=null)UnityEngine.Object.Destroy(body);
                auditActor.GetComponent<Player>().SetPlayerModel(1);
                auditActor.GetComponent<Player>().SetHair("Hair6");
                auditActor.GetComponent<Player>().SetHairColor(new Vector3(.025f,.025f,.025f));
                auditActor.GetComponent<Player>().SetBeard("");
                return;
            }
            visual=auditActor.GetComponentInChildren<VisEquipment>(true);
            if(visual==null)return;
            var animator = visual.m_bodyModel == null ? null : visual.m_bodyModel.GetComponentInParent<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null) return;
            RuntimeAnimatorController controller=animator.runtimeAnimatorController;
            while(controller is AnimatorOverrideController)controller=((AnimatorOverrideController)controller).runtimeAnimatorController;
            var clips = controller.animationClips.Distinct().OrderBy(c => c.name).ToArray();
            if (!inventoried)
            {
                var b = new StringBuilder("name\tlength\tframeRate\tloop\thuman\tlegacy\trootMotion\tevents\n");
                foreach (var c in clips) b.AppendLine(c.name+"\t"+c.length.ToString("R",CultureInfo.InvariantCulture)+"\t"+c.frameRate+"\t"+c.isLooping+"\t"+c.humanMotion+"\t"+c.legacy+"\t"+c.hasRootCurves+"\t"+c.events.Length);
                File.WriteAllText(Path.Combine(root,"animation-inventory.tsv"),b.ToString());
                b.Clear(); b.AppendLine("animator="+animator.name+" human="+animator.isHuman+" avatar="+(animator.avatar==null?"none":animator.avatar.name));
                foreach(var t in animator.GetComponentsInChildren<Transform>(true)) b.AppendLine(t.name+" parent="+(t.parent==null?"none":t.parent.name)+" position="+t.localPosition);
                File.WriteAllText(Path.Combine(root,"animation-rig.txt"),b.ToString());
                inventoried=true;
                Plugin.Info("ANIMATION AUDIT ready: "+clips.Length+" clips; no gameplay loaded");
            }
            if(Time.unscaledTime<poll)return; poll=Time.unscaledTime+.25f;
            string command=Path.Combine(root,"animation-command.txt");
            if(!File.Exists(command))return;
            string text;
            try{text=File.ReadAllText(command).Trim();if(text.Length==0)return;File.WriteAllText(command,"");}catch(IOException){return;}
            try
            {
                if(text=="female"){visual.SetModel(1);return;}
                if(text=="hand-fit"){Plugin.Instance.StartCoroutine(HandClearanceAudit.Fit(root,visual,animator,clips));return;}
                if(text=="gates"){Plugin.Instance.StartCoroutine(CheckGates(root,visual));return;}
                if(text=="fixtures"){CreateFixtures(root);return;}
                if(text=="equip-sword"||text=="equip-sword-only"||text=="equip-none")
                {
                    var player=auditActor.GetComponent<Player>();
                    foreach(var old in player.GetInventory().GetAllItems().ToArray())if(old.m_equipped)player.UnequipItem(old,false);
                    if(text!="equip-none")foreach(string itemName in (text=="equip-sword"?new[]{"SwordIron","ShieldWood"}:new[]{"SwordIron"}))
                    {
                        var item=player.GetInventory().GetAllItems().FirstOrDefault(x=>x.m_dropPrefab!=null&&x.m_dropPrefab.name==itemName);
                        if(item==null)item=player.GetInventory().AddItem(itemName,1,1,0,0,"Astra unsaved audit",true,false);
                        if(item==null||!player.EquipItem(item,false))throw new InvalidOperationException("Audit equipment failed: "+itemName);
                    }
                    File.WriteAllText(Path.Combine(root,"audit-equipment.txt"),text+"\n"+string.Join("\n",player.GetInventory().GetAllItems().Where(x=>x.m_equipped).Select(x=>x.m_dropPrefab.name)));return;
                }
                bool bundleTest=text.StartsWith("bundle:");
                if(!bundleTest&&!text.StartsWith("sample:"))return;
                if(visual.GetModelIndex()!=1)throw new InvalidOperationException("Female menu actor required");
                string[] args=text.Substring(7).Split('|');
                string name=args[0]; float phase=args.Length>1?float.Parse(args[1],CultureInfo.InvariantCulture):0;
                if(phase<0||phase>1)throw new InvalidOperationException("Phase outside 0..1");
                var clip=clips.Single(c=>c.name==name);
                float inset=args.Length>2?float.Parse(args[2],CultureInfo.InvariantCulture):0;
                if(inset<0||inset>.50f)throw new InvalidOperationException("Preview arm adjustment outside 0..0.50");
                float twist=args.Length>3?float.Parse(args[3],CultureInfo.InvariantCulture):0;
                if(Mathf.Abs(twist)>.20f)throw new InvalidOperationException("Preview twist outside -0.20..0.20");
                if(bundleTest)CompareBundle(root,visual,animator,clip,phase);
                else Sample(root,visual,animator,clip,phase,inset,args.Length>3?"-probe-"+twist.ToString("0.00",CultureInfo.InvariantCulture):"",true,twist);
            }
            catch(Exception e){File.WriteAllText(Path.Combine(root,"animation-error.txt"),e.ToString());Plugin.Warn("Animation audit: "+e.Message);}
        }
        static void Sample(string root,VisEquipment visual,Animator animator,AnimationClip clip,float phase,float inset,string suffix="",bool capture=true,float twist=0)
        {
            var transforms=animator.GetComponentsInChildren<Transform>(true);
            var positions=transforms.Select(t=>t.localPosition).ToArray();
            var rotations=transforms.Select(t=>t.localRotation).ToArray();
            var scales=transforms.Select(t=>t.localScale).ToArray();
            bool oldEvents=animator.fireEvents, oldRoot=animator.applyRootMotion;
            bool oldEnabled=animator.enabled;
            var oldCulling=animator.cullingMode;
            PlayableGraph graph=default(PlayableGraph);
            string label="audit-"+clip.name+"-"+Mathf.RoundToInt(phase*100).ToString("D3")+suffix;
            foreach(char c in Path.GetInvalidFileNameChars())label=label.Replace(c,'_');
            try
            {
                animator.enabled=true;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                animator.fireEvents=false;animator.applyRootMotion=false;
                graph=PlayableGraph.Create("Astra isolated pose audit");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var playable=AnimationClipPlayable.Create(graph,clip);
                playable.SetApplyFootIK(false);playable.SetApplyPlayableIK(false);
                AnimationPlayableOutput.Create(graph,"pose",animator).SetSourcePlayable(playable);
                graph.Play(); playable.SetTime(phase*clip.length); graph.Evaluate(.000001f);
                var b=new StringBuilder("clip="+clip.name+"\nphase="+phase+"\ntime="+(phase*clip.length)+"\n");
                lastPose=new PoseRecord();
                for(int i=0;i<(int)HumanBodyBones.LastBone;i++)
                {
                    var bone=animator.GetBoneTransform((HumanBodyBones)i);if(bone==null)continue;
                    lastPose.Present[i]=true;lastPose.Positions[i]=animator.transform.root.InverseTransformPoint(bone.position);lastPose.Rotations[i]=bone.localRotation;
                }
                foreach(var t in transforms)b.AppendLine(t.name+"|position="+visual.transform.InverseTransformPoint(t.position)+"|rotation="+t.localRotation);
                File.WriteAllText(Path.Combine(root,label+"-bones.txt"),b.ToString());
                if(capture)ComparisonStudio.Capture(visual,Path.Combine(root,"animation-captures"),label);
                if(inset>0)
                {
                    using(var handler=new HumanPoseHandler(animator.avatar,animator.transform))
                    {
                        HumanPose pose=new HumanPose();handler.GetHumanPose(ref pose);
                        string[] names=HumanTrait.MuscleName;
                        var measures=new StringBuilder("clip="+clip.name+" phase="+phase+" armInset="+inset+" twist="+twist+"\n");
                        var armBones=new[]{HumanBodyBones.LeftLowerArm,HumanBodyBones.RightLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightHand};
                        foreach(var arm in armBones)measures.AppendLine("before-"+arm+"="+animator.transform.root.InverseTransformPoint(animator.GetBoneTransform(arm).position).ToString("F6"));
                        var feet=new[]{animator.GetBoneTransform(HumanBodyBones.LeftFoot),animator.GetBoneTransform(HumanBodyBones.RightFoot)};
                        var footPositions=feet.Select(t=>t.position).ToArray();
                        var sampledPositions=transforms.Select(t=>t.localPosition).ToArray();
                        var sampledRotations=transforms.Select(t=>t.localRotation).ToArray();
                        foreach(string muscle in new[]{"Left Arm Down-Up","Right Arm Down-Up","Left Shoulder Down-Up","Right Shoulder Down-Up"})
                        {
                            int index=Array.IndexOf(names,muscle);if(index<0)throw new InvalidOperationException("Missing muscle "+muscle);
                            float before=pose.muscles[index];float adjustment=muscle.Contains("Shoulder")?.02f:inset;
                            pose.muscles[index]=Mathf.Max(-1,before-adjustment);
                            measures.AppendLine(muscle+"="+before.ToString("R",CultureInfo.InvariantCulture)+" -> "+pose.muscles[index].ToString("R",CultureInfo.InvariantCulture));
                        }
                        foreach(string muscle in new[]{"Left Arm Twist In-Out","Right Arm Twist In-Out"})
                        {
                            int index=Array.IndexOf(names,muscle);if(index<0)throw new InvalidOperationException("Missing muscle "+muscle);
                            pose.muscles[index]+=twist;
                        }
                        handler.SetHumanPose(ref pose);
                        float roundtrip=0;for(int i=0;i<feet.Length;i++)roundtrip=Mathf.Max(roundtrip,Vector3.Distance(footPositions[i],feet[i].position));
                        // Preview only the intended shoulder/upper-arm deltas. HumanPoseHandler's
                        // centre-of-mass reconstruction must not introduce unrelated leg/root drift.
                        var correctedBones=new[]{HumanBodyBones.LeftShoulder,HumanBodyBones.RightShoulder,HumanBodyBones.LeftUpperArm,HumanBodyBones.RightUpperArm}.Select(animator.GetBoneTransform).ToArray();
                        var correctedRotations=correctedBones.Select(t=>t.localRotation).ToArray();
                        for(int i=0;i<transforms.Length;i++){transforms[i].localPosition=sampledPositions[i];transforms[i].localRotation=sampledRotations[i];}
                        for(int i=0;i<correctedBones.Length;i++)correctedBones[i].localRotation=correctedRotations[i];
                        foreach(var arm in armBones)measures.AppendLine("after-"+arm+"="+animator.transform.root.InverseTransformPoint(animator.GetBoneTransform(arm).position).ToString("F6"));
                        float maxFootChange=0;for(int i=0;i<feet.Length;i++)maxFootChange=Mathf.Max(maxFootChange,Vector3.Distance(footPositions[i],feet[i].position));
                        measures.AppendLine("humanPoseSolverRoundtripBeforeRestore="+roundtrip.ToString("R",CultureInfo.InvariantCulture));
                        measures.AppendLine("maxFootDisplacement="+maxFootChange.ToString("R",CultureInfo.InvariantCulture));
                        if(maxFootChange>.002f)throw new InvalidOperationException("Preview changed foot placement by "+maxFootChange+"m; rejected");
                        ComparisonStudio.Capture(visual,Path.Combine(root,"animation-captures"),label+"-proposed");
                        File.WriteAllText(Path.Combine(root,label+"-preview-metrics.txt"),measures.ToString());
                    }
                }
                File.WriteAllText(Path.Combine(root,label+"-done.txt"),"Native engine sample; original clip, events disabled, root motion disabled; no world loaded.\n");
            }
            finally
            {
                if(graph.IsValid())graph.Destroy();
                animator.fireEvents=oldEvents;animator.applyRootMotion=oldRoot;
                animator.enabled=oldEnabled;animator.cullingMode=oldCulling;
                for(int i=0;i<transforms.Length;i++)if(transforms[i]!=null){transforms[i].localPosition=positions[i];transforms[i].localRotation=rotations[i];transforms[i].localScale=scales[i];}
            }
        }

        static void CompareBundle(string root,VisEquipment visual,Animator animator,AnimationClip original,float phase)
        {
            AnimationClip edited;if(!PostureClipOverrides.Clips.TryGetValue(original.name,out edited))throw new InvalidOperationException("Edited clips not loaded");
            if(baselineBundle==null)baselineBundle=AssetBundle.LoadFromFile(Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location),"posturebaseline"));
            if(baselineBundle==null)throw new InvalidOperationException("Baseline bundle not loaded");
            var baseline=baselineBundle.LoadAllAssets<AnimationClip>().Single(c=>c.name==original.name);
            Sample(root,visual,animator,original,phase,0,"",original.name=="Jog New"||original.name=="Run New");var native=lastPose;
            Sample(root,visual,animator,baseline,phase,0,"-imported",false);var imported=lastPose;
            if(previousBundle==null)previousBundle=AssetBundle.LoadFromFile(Path.Combine(Path.GetDirectoryName(typeof(Plugin).Assembly.Location),"postureprevious"));
            if(previousBundle==null)throw new InvalidOperationException("Previous preview bundle required for the revision comparison");
            var previousClip=previousBundle.LoadAllAssets<AnimationClip>().SingleOrDefault(c=>c.name==original.name)??original;
            if(!previousClip.humanMotion||!previousClip.hasRootCurves||Mathf.Abs(previousClip.length-original.length)>.00001f||previousClip.frameRate!=original.frameRate)
                throw new InvalidOperationException("Invalid previous reference clip: "+original.name);
            Sample(root,visual,animator,previousClip,phase,0,"-previous");var previous=lastPose;
            Sample(root,visual,animator,edited,phase,0,"-proposed");var proposed=lastPose;
            float maxImportPosition=0,maxImportAngle=0,maxLowerPosition=0,maxLowerAngle=0;
            for(int i=0;i<native.Positions.Length;i++)if(native.Present[i]&&imported.Present[i])
            {maxImportPosition=Mathf.Max(maxImportPosition,Vector3.Distance(native.Positions[i],imported.Positions[i]));maxImportAngle=Mathf.Max(maxImportAngle,Quaternion.Angle(native.Rotations[i],imported.Rotations[i]));}
            foreach(var bone in new[]{HumanBodyBones.Hips,HumanBodyBones.LeftUpperLeg,HumanBodyBones.RightUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot,HumanBodyBones.LeftToes,HumanBodyBones.RightToes})
            {int i=(int)bone;if(!imported.Present[i]||!proposed.Present[i])continue;maxLowerPosition=Mathf.Max(maxLowerPosition,Vector3.Distance(imported.Positions[i],proposed.Positions[i]));maxLowerAngle=Mathf.Max(maxLowerAngle,Quaternion.Angle(imported.Rotations[i],proposed.Rotations[i]));}
            bool timing=Mathf.Abs(original.length-edited.length)<.00001f&&Mathf.Abs(original.frameRate-edited.frameRate)<.00001f&&original.isLooping==edited.isLooping&&original.events.Length==edited.events.Length;
            float previousElbows=ArmWidth(previous,false),editedElbows=ArmWidth(proposed,false),previousForearms=ArmWidth(previous,true),editedForearms=ArmWidth(proposed,true);
            bool closer=original.name=="IdleTweaked"||(editedElbows<=previousElbows+.002f&&editedForearms<=previousForearms+.002f);
            bool pass=timing&&maxImportPosition<.01f&&maxImportAngle<2&&maxLowerPosition<.01f&&maxLowerAngle<.5f;
            string label="bundle-"+original.name+"-"+Mathf.RoundToInt(phase*100).ToString("D3");
            File.WriteAllText(Path.Combine(root,label+".txt"),"pass="+pass+"\ntiming="+timing+"\nimportMaxPosition="+maxImportPosition.ToString("R",CultureInfo.InvariantCulture)+"\nimportMaxAngle="+maxImportAngle.ToString("R",CultureInfo.InvariantCulture)+"\neditedLowerBodyMaxPosition="+maxLowerPosition.ToString("R",CultureInfo.InvariantCulture)+"\neditedLowerBodyMaxAngle="+maxLowerAngle.ToString("R",CultureInfo.InvariantCulture)+"\n");
            File.AppendAllText(Path.Combine(root,label+".txt"),"closerThanPrevious="+closer+"\npreviousElbowWidth="+previousElbows.ToString("R",CultureInfo.InvariantCulture)+"\neditedElbowWidth="+editedElbows.ToString("R",CultureInfo.InvariantCulture)+"\npreviousForearmWidth="+previousForearms.ToString("R",CultureInfo.InvariantCulture)+"\neditedForearmWidth="+editedForearms.ToString("R",CultureInfo.InvariantCulture)+"\n");
            Plugin.Info("BUNDLE POSE TEST "+label+" pass="+pass);
        }

        // Sum of both lateral offsets from the chest. Forearm is measured at each
        // elbow-to-wrist midpoint, so a lower shoulder alone cannot masquerade as a tuck.
        static float ArmWidth(PoseRecord pose,bool forearm)
        {
            float centre=pose.Positions[(int)HumanBodyBones.Chest].x,total=0;
            foreach(var pair in new[]{new[]{HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand},new[]{HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand}})
            {
                float x=pose.Positions[(int)pair[0]].x;
                if(forearm)x=(x+pose.Positions[(int)pair[1]].x)*.5f;
                total+=Mathf.Abs(x-centre);
            }
            return total;
        }

        static IEnumerator CheckGates(string root,VisEquipment visual)
        {
            var player=visual.GetComponentInParent<Player>();var component=visual.GetComponent<SlimPosturePlayer>();
            if(player==null||component==null)throw new InvalidOperationException("Posture test actor unavailable");
            int oldModel=player.GetPlayerModel();var oldShape=Plugin.BodyShape.Value;bool oldBody=Plugin.Enabled.Value,oldPosture=PostureClipOverrides.Enabled.Value;
            var report=new StringBuilder();bool all=true;
            string[] names={"female-slim","male","female-restored","curvy","slim-restored","body-off","body-restored","posture-off","posture-restored"};
            bool[] expected={true,false,true,false,true,false,true,false,true};
            try
            {
                Plugin.Enabled.Value=true;PostureClipOverrides.Enabled.Value=true;Plugin.BodyShape.Value=BodyType.Slim;player.SetPlayerModel(1);
                for(int i=0;i<names.Length;i++)
                {
                    if(i==1)player.SetPlayerModel(0);if(i==2)player.SetPlayerModel(1);
                    if(i==3)Plugin.BodyShape.Value=BodyType.Curvy;if(i==4)Plugin.BodyShape.Value=BodyType.Slim;
                    if(i==5)Plugin.Enabled.Value=false;if(i==6)Plugin.Enabled.Value=true;
                    if(i==7)PostureClipOverrides.Enabled.Value=false;if(i==8)PostureClipOverrides.Enabled.Value=true;
                    yield return null;yield return null;yield return null;
                    bool pass=component.IsApplied==expected[i];all&=pass;report.AppendLine(names[i]+" applied="+component.IsApplied+" pass="+pass);
                }
                report.AppendLine("pass="+all);File.WriteAllText(Path.Combine(root,"posture-gates.txt"),report.ToString());
            }
            finally{player.SetPlayerModel(oldModel);Plugin.BodyShape.Value=oldShape;Plugin.Enabled.Value=oldBody;PostureClipOverrides.Enabled.Value=oldPosture;}
        }
        static void CreateFixtures(string root)
        {
            if(!TestHarness.Active||FileHelpers.CloudStorageSupported||FileHelpers.CloudStorageSupportedAndEnabled||Player.m_localPlayer!=null)
                throw new InvalidOperationException("Disposable fixture isolation not active");
            string expected=Path.GetFullPath(Path.Combine(root,"..","..","sandbox","saves"));
            if(!string.Equals(Path.GetFullPath(Utils.GetSaveDataPath(FileHelpers.FileSource.Local)),expected,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unexpected fixture save root");
            string character=Path.Combine(expected,"characters_local","astratestf.fch");
            if(!File.Exists(character))
            {
                var profile=new PlayerProfile("astratestf",FileHelpers.FileSource.Local);profile.SetName("Astra animation lab");
                profile.SavePlayerData(auditActor.GetComponent<Player>());if(!profile.Save())throw new InvalidOperationException("Could not save disposable test character");
            }
            var world=World.GetCreateWorld("AstraLab",FileHelpers.FileSource.Local);
            if(!Path.GetFullPath(world.GetDBPath()).StartsWith(expected+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("World outside sandbox");
            File.WriteAllText(Path.Combine(root,"fixtures-created.txt"),"Disposable local astratestf / AstraLab only.\nsaveRoot="+expected+"\n");
        }
    }
}
