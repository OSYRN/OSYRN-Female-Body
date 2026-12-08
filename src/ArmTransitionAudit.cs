using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Astra.FemaleOverhaul
{
    // Runs only inside TestHarness's fail-closed, save-isolated test process.
    [DefaultExecutionOrder(30000)]
    internal sealed class ArmTransitionAudit:MonoBehaviour
    {
        static ArmTransitionAudit instance;
        int clearanceSamples;float minimumClearance;
        string root,command,label="";float poll,began,stageBegan;int stage,frames,switches,lostTransitions,timeResets;
        bool oldWalk,crouchPulse;int snapshotFrame;Step[] steps;readonly StringBuilder trace=new StringBuilder(),events=new StringBuilder();
        Vector3[] prior;float priorTime;float maxArmStep,maxLegStep;readonly HashSet<string> clips=new HashSet<string>();readonly HashSet<string> weapons=new HashSet<string>();
        sealed class Step{internal string name;internal float duration;internal Step(string n,float d){name=n;duration=d;}}
        internal static void Tick(string reports)
        {
            if(!TestHarness.Active)return;
            if(instance==null){instance=Plugin.Instance.gameObject.AddComponent<ArmTransitionAudit>();instance.root=Path.Combine(reports,"arm-transition-review");Directory.CreateDirectory(instance.root);instance.command=Path.Combine(instance.root,"command.txt");File.WriteAllText(instance.command,"");}
            if(Time.unscaledTime<instance.poll)return;instance.poll=Time.unscaledTime+.1f;
            string text;try{text=File.ReadAllText(instance.command).Trim();if(text.Length==0)return;File.WriteAllText(instance.command,"");}catch(IOException){return;}
            if(instance.steps!=null)throw new InvalidOperationException("Transition test already running");
            var parts=text.Split('|');if(parts.Length!=2||parts.Any(p=>p.Any(c=>!char.IsLetterOrDigit(c)&&c!='-')))throw new InvalidOperationException("Invalid transition case");
            instance.StartCase(parts[0],parts[1]);
        }
        void StartCase(string name,string tag)
        {
            var p=Player.m_localPlayer;if(p==null||!p.IsOnGround()||p.IsTeleporting())throw new InvalidOperationException("Disposable player must be grounded");
            var visual=p.GetVisEquipment();var animator=visual.m_bodyModel.GetComponentInParent<Animator>();animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            foreach(var renderer in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))renderer.updateWhenOffscreen=true;
            switch(name){
                case "speeds":steps=new[]{new Step("idle",.6f),new Step("slow",1),new Step("jog",1),new Step("sprint",1.2f),new Step("jog",.8f),new Step("slow",.8f),new Step("idle",.8f)};break;
                case "directions":steps=new[]{new Step("idle",.5f),new Step("jog",.8f),new Step("back",.8f),new Step("left",.8f),new Step("right",.8f),new Step("turn",.8f),new Step("idle",.8f)};break;
                case "combat":steps=new[]{new Step("idle",.5f),new Step("jog",.8f),new Step("attack",.25f),new Step("jog",1.1f),new Step("block",.6f),new Step("jog",.8f),new Step("jump",.1f),new Step("jog",1.3f),new Step("idle",.8f)};break;
                case "holster":steps=new[]{new Step("idle",.5f),new Step("sprint",1),new Step("holster",1),new Step("draw",1),new Step("holster",.7f),new Step("draw",1),new Step("idle",1)};break;
                case "swaps":steps=new[]{new Step("sword",1),new Step("axe",1),new Step("sword",1),new Step("bow",1),new Step("axe",1),new Step("sword",1),new Step("idle",1)};break;
                case "queued":steps=new[]{new Step("queue-sword",1.6f),new Step("queue-axe",1.6f),new Step("queue-sword",1.6f),new Step("queue-bow",1.6f),new Step("queue-axe",1.6f),new Step("queue-sword",1.6f),new Step("idle",1)};break;
                case "queuemix":steps=new[]{new Step("queue-sword",1.6f),new Step("attack",.2f),new Step("queue-axe",2),new Step("queue-sword",1.8f),new Step("block",.4f),new Step("queue-bow",2),new Step("queue-axe",2),new Step("idle",1)};break;
                case "crouch":steps=new[]{new Step("idle",.6f),new Step("crouch",.8f),new Step("crouch-move",.8f),new Step("uncrouch",1),new Step("idle",1)};break;
                default:throw new InvalidOperationException("Unknown transition case");
            }
            label=tag;oldWalk=p.GetWalk();p.AddStamina(100);p.SetLookDir(Vector3.forward,0);began=stageBegan=Time.unscaledTime;stage=frames=switches=lostTransitions=timeResets=0;snapshotFrame=0;maxArmStep=maxLegStep=0;prior=null;clips.Clear();weapons.Clear();trace.Clear();events.Clear();
            trace.AppendLine("time,stage,dt,mode,state,timeNormalized,transition,nextState,nextTime,clips,leftElbowX,leftElbowY,leftElbowZ,rightElbowX,rightElbowY,rightElbowZ,leftHandX,leftHandY,leftHandZ,rightHandX,rightHandY,rightHandZ,hipsX,hipsY,hipsZ,leftFootX,leftFootY,leftFootZ,rightFootX,rightFootY,rightFootZ,torsoPitch");
            events.AppendLine("time,stage,event,layer,beforeState,afterState,beforeTime,afterTime,beforeTransition,afterTransition");Enter(p);
            clearanceSamples=0;minimumClearance=1;
        }
        void Enter(Player p)
        {
            var name=steps[stage].name;crouchPulse=name=="crouch"||name=="uncrouch";
            if(name=="holster")p.HideHandItems(false,false);
            if(name=="draw")foreach(var item in p.GetInventory().GetAllItems().Where(i=>i.m_dropPrefab!=null&&(i.m_dropPrefab.name=="SwordIron"||i.m_dropPrefab.name=="ShieldWood")))p.EquipItem(item,false);
            if(name=="sword"||name=="axe"||name=="bow"){
                foreach(var old in p.GetInventory().GetAllItems().ToArray())if(old.m_equipped&&!EquipmentCatalog.Wearable(old.m_shared.m_itemType))p.UnequipItem(old,false);
                string prefab=name=="axe"?"Battleaxe":name=="bow"?"Bow":"SwordIron";var item=p.GetInventory().GetAllItems().FirstOrDefault(i=>i.m_dropPrefab!=null&&i.m_dropPrefab.name==prefab)??p.GetInventory().AddItem(prefab,1,1,0,0,"Astra isolated test",true,false);if(item==null||!p.EquipItem(item,false))throw new InvalidOperationException("Cannot equip "+prefab);
            }
            if(name.StartsWith("queue-")){
                string prefab=name=="queue-axe"?"Battleaxe":name=="queue-bow"?"Bow":"SwordIron";var item=p.GetInventory().GetAllItems().FirstOrDefault(i=>i.m_dropPrefab!=null&&i.m_dropPrefab.name==prefab)??p.GetInventory().AddItem(prefab,1,1,0,0,"Astra isolated test",true,false);
                var method=HarmonyLib.AccessTools.Method(typeof(Player),"QueueEquipAction");if(method==null)throw new InvalidOperationException("Native equip queue API unavailable");
                var parameters=method.GetParameters();File.WriteAllText(Path.Combine(root,"native-equip-queue.txt"),method.ToString());
                var args=new object[parameters.Length];for(int i=0;i<args.Length;i++){if(parameters[i].ParameterType==typeof(ItemDrop.ItemData))args[i]=item;else if(parameters[i].HasDefaultValue)args[i]=parameters[i].DefaultValue;else if(parameters[i].ParameterType==typeof(bool))args[i]=false;else throw new InvalidOperationException("Unexpected equip queue signature");}
                method.Invoke(p,args);
            }
        }
        internal static bool Controls()
        {
            var s=instance;var p=Player.m_localPlayer;if(s==null||s.steps==null||p==null)return false;
            string name=s.steps[s.stage].name;bool moving=name!="idle"&&name!="crouch";
            p.SetWalk(name=="slow");if(name=="turn")p.SetLookDir(Vector3.right,0);else p.SetLookDir(Vector3.forward,0);
            var direction=name=="back"?Vector3.back:name=="left"?Vector3.left:name=="right"?Vector3.right:Vector3.forward;
            bool sprint=name=="sprint"||name=="holster"||name=="draw",attack=name=="attack",block=name=="block";
            p.SetControls(moving?direction:Vector3.zero,attack,attack,false,false,block,block,name=="jump",s.crouchPulse,sprint,false,false);s.crouchPulse=false;return true;
        }
        internal static void Assign(Animator animator,RuntimeAnimatorController controller)
        {
            var s=instance;if(!TestHarness.Active||s==null||s.steps==null){animator.runtimeAnimatorController=controller;return;}
            int count=animator.layerCount;var states=new AnimatorStateInfo[count];var transitions=new bool[count];
            for(int i=0;i<count;i++){states[i]=animator.GetCurrentAnimatorStateInfo(i);transitions[i]=animator.IsInTransition(i);}
            animator.runtimeAnimatorController=controller;s.switches++;
            for(int i=0;i<count;i++){
                var after=animator.GetCurrentAnimatorStateInfo(i);bool next=animator.IsInTransition(i);bool lost=transitions[i]&&!next;bool reset=states[i].fullPathHash!=0&&(after.fullPathHash!=states[i].fullPathHash||after.normalizedTime<states[i].normalizedTime-.001f);
                if(lost)s.lostTransitions++;if(reset){s.timeResets++;if(s.timeResets==1)s.snapshotFrame=Time.frameCount+1;}
                s.events.AppendLine(F(Time.unscaledTime-s.began)+","+s.steps[s.stage].name+",controller-switch,"+i+","+states[i].fullPathHash+","+after.fullPathHash+","+F(states[i].normalizedTime)+","+F(after.normalizedTime)+","+transitions[i]+","+next);
            }
        }
        void LateUpdate()
        {
            if(steps==null)return;var p=Player.m_localPlayer;if(p==null)return;
            var v=p.GetVisEquipment();var a=v==null||v.m_bodyModel==null?null:v.m_bodyModel.GetComponentInParent<Animator>();if(a==null)return;
            var bones=new[]{HumanBodyBones.LeftLowerArm,HumanBodyBones.RightLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightHand,HumanBodyBones.Hips,HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot};
            var pose=bones.Select(b=>p.transform.InverseTransformPoint(a.GetBoneTransform(b).position)).ToArray();float now=Time.unscaledTime,dt=prior==null?0:now-priorTime;
            var chest=a.GetBoneTransform(HumanBodyBones.Neck).position-a.GetBoneTransform(HumanBodyBones.Hips).position;var local=p.transform.InverseTransformDirection(chest);float pitch=Mathf.Atan2(local.z,local.y)*Mathf.Rad2Deg;
            var state=a.GetCurrentAnimatorStateInfo(0);var next=a.GetNextAnimatorStateInfo(0);var component=v.GetComponent<SlimPosturePlayer>();
            var weapon=p.GetCurrentWeapon();if(weapon!=null&&weapon.m_dropPrefab!=null)weapons.Add(weapon.m_dropPrefab.name);
            var playing=a.GetCurrentAnimatorClipInfo(0).Where(c=>c.weight>.01f).Select(c=>c.clip.name+":"+F(c.weight)).ToArray();foreach(var clip in playing)clips.Add(clip.Split(':')[0]);
            trace.Append(F(now-began)+","+steps[stage].name+","+F(dt)+","+(component==null?"none":component.AppliedMode)+","+state.fullPathHash+","+F(state.normalizedTime)+","+a.IsInTransition(0)+","+next.fullPathHash+","+F(next.normalizedTime)+","+string.Join(";",playing));
            foreach(var point in pose)trace.Append(","+F(point.x)+","+F(point.y)+","+F(point.z));trace.AppendLine(","+F(pitch));
            if(prior!=null&&dt>.001f&&dt<.06f){for(int i=0;i<4;i++)maxArmStep=Math.Max(maxArmStep,Vector3.Distance(prior[i],pose[i]));for(int i=4;i<7;i++)maxLegStep=Math.Max(maxLegStep,Vector3.Distance(prior[i],pose[i]));}
            prior=pose;priorTime=now;frames++;
            if(frames%4==0&&component!=null&&component.AppliedMode=="unarmed"&&!p.InAttack()&&!p.IsBlocking()){
                float locomotion=a.GetCurrentAnimatorClipInfo(0).Where(c=>PostureClipOverrides.UnarmedNames.Contains(c.clip.name)&&c.clip.name!="IdleTweaked").Sum(c=>c.weight);
                bool upperBodyAction=false;for(int layer=1;layer<a.layerCount;layer++)if(a.GetLayerWeight(layer)>.05f&&(a.GetCurrentAnimatorClipInfo(layer).Any(c=>c.weight>.03f)||a.GetNextAnimatorClipInfo(layer).Any(c=>c.weight>.03f)))upperBodyAction=true;
                // Native equip/reach poses are intentionally untouched; measure locomotion, not hand-to-sheath contact.
                if(locomotion>.6f&&!upperBodyAction){float clearance=HandClearanceAudit.Live(v,a);minimumClearance=Mathf.Min(minimumClearance,clearance);clearanceSamples++;if(clearance<0)File.AppendAllText(Path.Combine(root,label+"-skin-contacts.txt"),F(now-began)+" "+steps[stage].name+" clearance="+F(clearance)+" clips="+string.Join(";",playing)+"\n");}
            }
            if(snapshotFrame>0&&Time.frameCount>=snapshotFrame){snapshotFrame=0;ComparisonStudio.Capture(v,Path.Combine(root,"captures"),"rc-"+label+"-state-reset");}
            if(now-stageBegan<steps[stage].duration)return;
            if(++stage<steps.Length){stageBegan=now;Enter(p);return;}
            File.WriteAllText(Path.Combine(root,label+"-frames.csv"),trace.ToString());File.WriteAllText(Path.Combine(root,label+"-switches.csv"),events.ToString());
            File.WriteAllText(Path.Combine(root,label+"-summary.txt"),"completed=True\nframes="+frames+"\ncontrollerSwitches="+switches+"\nlostTransitions="+lostTransitions+"\nstateOrTimeResets="+timeResets+"\nmaxArmFrameStep="+F(maxArmStep)+"\nmaxLegFrameStep="+F(maxLegStep)+"\nclips="+string.Join(";",clips)+"\nweapons="+string.Join(";",weapons)+"\n");
            File.AppendAllText(Path.Combine(root,label+"-summary.txt"),"liveClearanceSamples="+clearanceSamples+"\nminimumLiveSkinClearance="+F(minimumClearance)+"\n");
            steps=null;p.SetControls(Vector3.zero,false,false,false,false,false,false,false,false,false,false,false);p.SetWalk(oldWalk);
        }
        static string F(float f){return f.ToString("R",CultureInfo.InvariantCulture);}
    }
}
