using System;
using System.IO;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Astra.FemaleOverhaul
{
    // Explicit test-process instrument. No controls, teleport, or benchmark behavior in normal play.
    internal static class GameplayProbe
    {
        static string root,commandFile,mode="",outfitLabel="rag";
        static bool poseCaptured,blocked,drew;
        static bool postureObserved;
        static readonly HashSet<string> playedClips=new HashSet<string>();
        static GameObject arena;
        static int maxNearby;
        static float minHealth;
        static float began;
        static float end,poll;
        static Vector3 start,home;
        static Quaternion homeRotation;
        static bool haveHome,ran,airborne,attacked,swam;
        static float maxSpeed,maxHeight;
        static readonly List<float> frameTimes=new List<float>();
        internal static void Initialize(Harmony h,string reports)
        {
            root=reports;commandFile=Path.Combine(root,"test-command.txt");File.WriteAllText(commandFile,"");
            h.Patch(AccessTools.Method(typeof(PlayerController),"FixedUpdate"),postfix:new HarmonyMethod(typeof(GameplayProbe),nameof(Controls)));
        }
        internal static void Tick()
        {
            var p=Player.m_localPlayer;
            if(!string.IsNullOrEmpty(mode)&&p!=null)
            {
                var v=p.GetVisEquipment();var posture=v==null?null:v.GetComponent<SlimPosturePlayer>();postureObserved|=posture!=null&&posture.IsApplied;
                var a=v==null||v.m_bodyModel==null?null:v.m_bodyModel.GetComponentInParent<Animator>();
                if(a!=null)for(int layer=0;layer<a.layerCount;layer++)foreach(var c in a.GetCurrentAnimatorClipInfo(layer))if(c.weight>.05f)
                    playedClips.Add(c.clip.name+(PostureClipOverrides.Clips.ContainsValue(c.clip)?" [replacement]":" [vanilla]"));
                frameTimes.Add(Time.unscaledDeltaTime*1000);
                blocked|=p.IsBlocking();drew|=p.IsDrawingBow();minHealth=Math.Min(minHealth,p.GetHealth());maxNearby=Math.Max(maxNearby,Nearby(p));
                ran|=p.IsRunning();airborne|=!p.IsOnGround();attacked|=p.InAttack();swam|=p.IsSwimming();
                maxSpeed=Math.Max(maxSpeed,p.GetVelocity().magnitude);maxHeight=Math.Max(maxHeight,p.transform.position.y-start.y);
                if(!poseCaptured&&Time.unscaledTime>began+.25f&&((mode=="jump"&&maxHeight>.3f)||((mode=="attack"||mode=="weapon-attack")&&p.InAttack())||(mode=="block"&&p.IsBlocking())||(mode=="bow-draw"&&p.IsDrawingBow()&&p.GetAttackDrawPercentage()>.85f)))
                {
                    poseCaptured=true;var watch=System.Diagnostics.Stopwatch.StartNew();
                    ComparisonStudio.Capture(p.GetVisEquipment(),Path.Combine(root,"comparisons"),outfitLabel+"-"+mode);
                    end+=(float)watch.Elapsed.TotalSeconds;
                }
                if(Time.unscaledTime>=end)Finish(p);
            }
            if(Time.unscaledTime<poll)return;poll=Time.unscaledTime+.25f;
            if(!File.Exists(commandFile))return;
            string cmd;
            try{cmd=File.ReadAllText(commandFile).Trim();if(cmd.Length==0)return;File.WriteAllText(commandFile,"");}
            catch(IOException){return;} // The local command writer may briefly own the file; retry next poll.
            if(cmd=="quit"){Application.Quit();return;}
            if(cmd=="posture-off"){PostureClipOverrides.Enabled.Value=false;return;}
            if(cmd=="posture-on"){PostureClipOverrides.Enabled.Value=true;return;}
            if(cmd=="unpause-test"){Time.timeScale=1;return;}
            if(cmd=="weapon-catalog"){
                var catalog=new System.Text.StringBuilder("prefab,type,animation\n");
                foreach(var prefab in ObjectDB.instance.m_items){var item=prefab==null?null:prefab.GetComponent<ItemDrop>();if(item==null)continue;var data=item.m_itemData.m_shared;if(EquipmentCatalog.Wearable(data.m_itemType))continue;catalog.AppendLine(prefab.name+","+data.m_itemType+","+data.m_animationState);}
                File.WriteAllText(Path.Combine(root,"weapon-catalog.csv"),catalog.ToString());return;
            }
            if(cmd.StartsWith("equip-test:")&&p!=null){
                foreach(var old in p.GetInventory().GetAllItems().ToArray())if(old.m_equipped&&!EquipmentCatalog.Wearable(old.m_shared.m_itemType))p.UnequipItem(old,false);
                foreach(string name in cmd.Substring(11).Split(','))Equip(p,name);
                var report=new System.Text.StringBuilder();foreach(var item in p.GetInventory().GetAllItems())if(item.m_equipped)report.AppendLine(item.m_dropPrefab.name+" type="+item.m_shared.m_itemType+" animation="+item.m_shared.m_animationState);
                File.WriteAllText(Path.Combine(root,"test-weapon-equipped.txt"),report.ToString());return;
            }
            if(cmd=="weapon-holster"&&p!=null){File.WriteAllText(Path.Combine(root,"weapon-holster.txt"),"nativeHideHandItems="+p.HideHandItems(false,false));return;}
            if(cmd=="weapon-posture-off"){PostureClipOverrides.WeaponsEnabled.Value=false;return;}
            if(cmd=="weapon-posture-on"){PostureClipOverrides.WeaponsEnabled.Value=true;return;}
            if(cmd=="finish-intro"&&p!=null)
            {
                if(TextViewer.instance!=null)TextViewer.instance.HideIntro();
                var valkyrie=UnityEngine.Object.FindFirstObjectByType<Valkyrie>();
                if(valkyrie!=null)valkyrie.DropPlayer(true);
                File.WriteAllText(Path.Combine(root,"intro-finished.txt"),"Disposable sandbox player only; native intro hidden and Valkyrie.DropPlayer invoked.\n");return;
            }
            if(cmd=="body-curvy"){Plugin.BodyShape.Value=BodyType.Curvy;return;}
            if(cmd=="body-slim"){Plugin.BodyShape.Value=BodyType.Slim;return;}
            if(cmd=="load-test"){IsolatedMenu.Load(root);return;}
            if(cmd=="screen"){ScreenCapture.CaptureScreenshot(Path.Combine(root,"current-screen.png"));return;}
            if(cmd=="catalog"){EquipmentCatalog.Export(root);return;}
            if(cmd=="cloth-off"){ClothCollisionFit.TestDisabled=true;ClothCollisionFit.ReleaseAll();return;}
            if(cmd=="cloth-on"){ClothCollisionFit.TestDisabled=false;return;}
            if(cmd.StartsWith("label:"))
            {var label=cmd.Substring(6);foreach(char c in label)if(!char.IsLetterOrDigit(c)&&c!='-'&&c!='_')throw new InvalidOperationException("Invalid test label");outfitLabel=label;return;}
            var visual=p!=null?p.GetVisEquipment():TestHarness.inspected;
            if(cmd.StartsWith("wear:")&&visual!=null){var items=cmd.Substring(5).Split(',');EquipmentProbe.Wear(p,visual,items,root);outfitLabel=items[0];return;}
            if(cmd=="fit-report"&&visual!=null){EquipmentProbe.Report(visual,root,outfitLabel);return;}
            if(cmd=="cloth-report"&&visual!=null){ClothProbe.Report(visual,root,outfitLabel);return;}
            if(cmd=="closeups"&&visual!=null){ComparisonStudio.Capture(visual,Path.Combine(root,"comparisons"),outfitLabel,true);return;}
            if(cmd=="compare-bodies"&&visual!=null){ComparisonStudio.Capture(visual,Path.Combine(root,"comparisons"),outfitLabel,false,true);return;}
            if(cmd=="compare"&&visual!=null){ComparisonStudio.Capture(visual,Path.Combine(root,"comparisons"),outfitLabel);return;}
            if(cmd=="male"&&p==null&&visual!=null){visual.SetModel(0);outfitLabel="male";return;}
            if(cmd=="female"&&p==null&&visual!=null){visual.SetModel(1);outfitLabel="body";return;}
            if(cmd=="outfit-body"||cmd=="outfit-rag"||cmd=="outfit-leather"||cmd=="outfit-iron")
            {
                if(visual==null)return;outfitLabel=cmd.Substring(7);
                string item=outfitLabel=="rag"?"ArmorRags":outfitLabel=="leather"?"ArmorLeather":outfitLabel=="iron"?"ArmorIron":"";
                if(p==null)
                {visual.SetChestItem(item==""?0:(item+"Chest").GetStableHashCode());visual.SetLegItem(item==""?0:(item+"Legs").GetStableHashCode());}
                else
                {
                    foreach(var old in p.GetInventory().GetAllItems().ToArray())
                        if(old.m_equipped&&EquipmentCatalog.Wearable(old.m_shared.m_itemType))p.UnequipItem(old,false);
                    if(item!="")foreach(string slot in new[]{"Chest","Legs"})
                    {
                        string name=item+slot;ItemDrop.ItemData found=null;
                        foreach(var entry in p.GetInventory().GetAllItems())if(entry.m_dropPrefab!=null&&entry.m_dropPrefab.name==name){found=entry;break;}
                        if(found==null)found=p.GetInventory().AddItem(name,1,1,0,0,"Astra isolated test",true,false);
                        if(found==null||!p.EquipItem(found,false))throw new Exception("Test equipment failed: "+name);
                    }
                    File.WriteAllText(Path.Combine(root,"equipped-"+outfitLabel+".txt"),"Isolated local player actual inventory equipment\n"+string.Join("\n",p.GetInventory().GetAllItems().FindAll(x=>x.m_equipped).ConvertAll(x=>x.m_dropPrefab.name)));
                }
                Plugin.Info("TEST outfit selected="+outfitLabel+" actualInventory="+(p!=null));return;
            }
            if(p==null){Plugin.Warn("TEST command refused: no local player");return;}
            if(cmd=="arena")
            {
                if(arena==null)
                {
                    arena=GameObject.CreatePrimitive(PrimitiveType.Cube);arena.name="Astra temporary isolated test platform";
                    arena.transform.position=p.transform.position+Vector3.up*60;
                    arena.transform.localScale=new Vector3(220,1,220);
                    int layer=LayerMask.NameToLayer("static_solid");if(layer<0)throw new Exception("Missing ground layer");arena.layer=layer;
                }
                home=arena.transform.position+Vector3.up*1.5f;homeRotation=Quaternion.identity;haveHome=true;
                p.SetGhostMode(true);p.Heal(p.GetMaxHealth(),false);
                bool accepted=p.TeleportTo(home,homeRotation,true);
                File.WriteAllText(Path.Combine(root,"arena.txt"),"Process-only collider platform, 60m above entry location; not saved as a world piece. Ghost mode on for disposable player.\nteleportAccepted="+accepted+"\ncenter="+home);
                return;
            }
            if(cmd=="weapon-none"||cmd=="weapon-sword"||cmd=="weapon-sword-only"||cmd=="weapon-bow")
            {
                foreach(var old in p.GetInventory().GetAllItems().ToArray())
                    if(old.m_equipped&&!EquipmentCatalog.Wearable(old.m_shared.m_itemType))p.UnequipItem(old,false);
                if(cmd=="weapon-sword"){Equip(p,"SwordIron");Equip(p,"ShieldWood");}
                if(cmd=="weapon-sword-only")Equip(p,"SwordIron");
                if(cmd=="weapon-bow"){Equip(p,"Bow");var arrows=p.GetInventory().AddItem("ArrowWood",100,1,0,0,"Astra isolated test",true,false);if(arrows==null)throw new Exception("Cannot add test arrows");p.EquipItem(arrows,false);}
                File.WriteAllText(Path.Combine(root,outfitLabel+"-"+cmd+".txt"),string.Join("\n",p.GetInventory().GetAllItems().FindAll(x=>x.m_equipped).ConvertAll(x=>x.m_dropPrefab.name)));
                return;
            }
            if(cmd=="water")
            {
                home=p.transform.position;homeRotation=p.transform.rotation;haveHome=true;
                float water=ZoneSystem.instance.m_waterLevel;
                for(int radius=40;radius<=600;radius+=20)for(int angle=0;angle<360;angle+=20)
                {
                    float a=angle*Mathf.Deg2Rad;var pos=home+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);
                    if(WorldGenerator.instance.GetHeight(pos)>water-3)continue;
                    pos.y=water+.5f;
                    Plugin.Info("TEST water teleport accepted="+p.TeleportTo(pos,homeRotation,true)+" destination="+pos);return;
                }
                Plugin.Warn("TEST no nearby deep water found");return;
            }
            if(cmd=="return"&&haveHome){p.TeleportTo(home,homeRotation,true);return;}
            if(cmd=="status")
            {
                var posture=visual==null?null:visual.GetComponent<SlimPosturePlayer>();
                var animator=visual==null||visual.m_bodyModel==null?null:visual.m_bodyModel.GetComponentInParent<Animator>();
                string clips="";if(animator!=null)for(int i=0;i<animator.layerCount;i++)foreach(var c in animator.GetCurrentAnimatorClipInfo(i))if(c.weight>.01f)clips+=i+":"+c.clip.name+"@"+c.weight+";";
                File.WriteAllText(Path.Combine(root,"player-status.txt"),"position="+p.transform.position+" swimming="+p.IsSwimming()+" grounded="+p.IsOnGround()+" intro="+p.InIntro()+" teleporting="+p.IsTeleporting()+" dead="+p.IsDead()+" timeScale="+Time.timeScale+" stamina="+p.GetStamina()+" health="+p.GetHealth()+" nearbyNonPlayers="+Nearby(p)+" model="+p.GetPlayerModel()+" postureApplied="+(posture!=null&&posture.IsApplied)+" postureMode="+(posture==null?"vanilla":posture.AppliedMode)+" clips="+clips);return;
            }
            if(cmd!="walk"&&cmd!="run"&&cmd!="jump"&&cmd!="attack"&&cmd!="swim"&&cmd!="perf-on"&&cmd!="perf-off"&&cmd!="weapon-attack"&&cmd!="block"&&cmd!="bow-draw")return;
            if(mode.Length>0){Plugin.Warn("TEST command ignored while test active");return;}
            p.AddStamina(100);p.SetLookDir(Vector3.forward,0);
            mode=cmd;start=p.transform.position;ran=airborne=attacked=swam=poseCaptured=blocked=drew=postureObserved=false;playedClips.Clear();maxNearby=Nearby(p);minHealth=p.GetHealth();maxSpeed=maxHeight=0;frameTimes.Clear();began=Time.unscaledTime;
            end=Time.unscaledTime+(cmd.StartsWith("perf-")?12:3);
            if(cmd.StartsWith("perf-"))Plugin.Enabled.Value=cmd=="perf-on";
            Plugin.Info("TEST BEGIN "+mode);
        }
        static int Nearby(Player p)
        {
            int count=0;foreach(var c in Character.GetAllCharacters())if(c!=null&&!c.IsPlayer()&&!c.IsDead()&&Vector3.Distance(c.transform.position,p.transform.position)<40)count++;return count;
        }
        static void Equip(Player p,string name)
        {
            ItemDrop.ItemData found=null;foreach(var item in p.GetInventory().GetAllItems())if(item.m_dropPrefab!=null&&item.m_dropPrefab.name==name){found=item;break;}
            if(found==null)found=p.GetInventory().AddItem(name,1,1,0,0,"Astra isolated test",true,false);
            if(found==null||!p.EquipItem(found,false))throw new Exception("Test weapon equip failed: "+name);
        }
        static void Controls()
        {
            if(ArmTransitionAudit.Controls())return;
            var p=Player.m_localPlayer;if(p==null||mode.Length==0||mode.StartsWith("perf-")||p.IsTeleporting())return;
            bool move=mode=="walk"||mode=="run"||mode=="swim";
            bool attack=mode=="attack"||mode=="weapon-attack"||mode=="bow-draw";
            p.SetControls(move?Vector3.forward:Vector3.zero,attack,attack,false,false,mode=="block",mode=="block",mode=="jump",false,mode=="run",false,false);
        }
        static void Finish(Player p)
        {
            float distance=Vector3.Distance(start,p.transform.position);
            bool pass=mode=="walk"?distance>.5f:mode=="run"?ran&&distance>.5f:mode=="jump"?airborne&&maxHeight>.3f:(mode=="attack"||mode=="weapon-attack")?attacked:mode=="block"?blocked:mode=="bow-draw"?drew&&poseCaptured:mode=="swim"?swam&&distance>.2f:!p.IsDead()&&maxNearby==0&&distance<.1f;
            frameTimes.Sort();double total=0;foreach(float f in frameTimes)total+=f;
            string report="mode="+mode+"\npass="+pass+"\ndistance="+distance+"\nmaxSpeed="+maxSpeed+"\nmaxHeight="+maxHeight+"\nrunningObserved="+ran+"\nairborneObserved="+airborne+"\nattackObserved="+attacked+"\nswimmingObserved="+swam+"\nblockingObserved="+blocked+"\nbowDrawObserved="+drew+"\nposeCaptured="+poseCaptured+"\nminimumHealth="+minHealth+"\nmaxNearbyNonPlayers40m="+maxNearby+"\nweapon="+(p.GetCurrentWeapon()==null?"none":p.GetCurrentWeapon().m_shared.m_name)+"\nframes="+frameTimes.Count+"\nmeanFrameMs="+(frameTimes.Count>0?total/frameTimes.Count:0)+"\np95FrameMs="+(frameTimes.Count>0?frameTimes[Math.Min(frameTimes.Count-1,(int)(frameTimes.Count*.95))]:0)+"\n";
            File.WriteAllText(Path.Combine(root,"gameplay-"+outfitLabel+"-"+mode+".txt"),report);Plugin.Info("TEST END "+outfitLabel+" "+mode+" pass="+pass+" distance="+distance);
            File.AppendAllText(Path.Combine(root,"gameplay-"+outfitLabel+"-"+mode+".txt"),"postureObserved="+postureObserved+"\nplayedClips="+string.Join(";",playedClips)+"\n");
            ScreenCapture.CaptureScreenshot(Path.Combine(root,"gameplay-"+outfitLabel+"-"+mode+".png"));
            if(mode=="run"||mode=="swim")ComparisonStudio.Capture(p.GetVisEquipment(),Path.Combine(root,"comparisons"),outfitLabel+"-"+mode);
            p.SetControls(Vector3.zero,false,false,false,false,false,false,false,false,false,false,false);
            bool returnHome=mode=="swim"&&haveHome;mode="";
            if(returnHome)p.TeleportTo(home,homeRotation,true);
        }
    }
}
