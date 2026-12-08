using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
namespace Astra.FemaleOverhaul
{
    // Private native-renderer fitting; explicit isolated menu test only.
    internal static class HandClearanceAudit
    {
        struct Candidate{internal float inset,twist;internal Candidate(float i,float t){inset=i;twist=t;}}
        struct HandVertex{internal int index,side;internal bool hand;}
        sealed class Surface
        {
            internal readonly int[] triangles;internal readonly HandVertex[] hands;
            internal Surface(SkinnedMeshRenderer renderer){
                var mesh=renderer.sharedMesh;var bones=renderer.bones;var arm=new bool[bones.Length];var side=new int[bones.Length];var hand=new bool[bones.Length];
                for(int i=0;i<bones.Length;i++){string n=bones[i].name;side[i]=n.StartsWith("Left")?-1:n.StartsWith("Right")?1:0;hand[i]=n.Contains("Hand")||n.Contains("Finger")||n.Contains("Thumb");arm[i]=n.Contains("Arm")||hand[i];}
                var body=new float[mesh.vertexCount];var lower=new float[mesh.vertexCount];var handWeight=new float[mesh.vertexCount];var sides=new float[mesh.vertexCount];
                using(var counts=mesh.GetBonesPerVertex())using(var weights=mesh.GetAllBoneWeights()){int k=0;for(int i=0;i<counts.Length;i++)for(int j=0;j<counts[i];j++,k++){var w=weights[k];int b=w.boneIndex;if(!arm[b])body[i]+=w.weight;if(bones[b].name.Contains("ForeArm")||hand[b]){lower[i]+=w.weight;sides[i]+=side[b]*w.weight;}if(hand[b])handWeight[i]+=w.weight;}}
                var t=mesh.triangles;var selected=new List<int>();for(int i=0;i<t.Length;i+=3)if(body[t[i]]>.8f&&body[t[i+1]]>.8f&&body[t[i+2]]>.8f){selected.Add(t[i]);selected.Add(t[i+1]);selected.Add(t[i+2]);}triangles=selected.ToArray();
                var hs=new List<HandVertex>();for(int i=0;i<lower.Length;i++)if(lower[i]>.6f&&Mathf.Abs(sides[i])>.5f)hs.Add(new HandVertex{index=i,side=sides[i]<0?-1:1,hand=handWeight[i]>.35f});hands=hs.ToArray();
                if(triangles.Length<300||hands.Length<30)throw new InvalidOperationException("Unexpected hand/body skin classification: body="+triangles.Length+" hand="+hands.Length);
            }
            internal float Measure(Vector3[] points,Animator animator,Matrix4x4 worldToFrame,out int penetrations,out float minLeft,out float minRight){
                float min=1;minLeft=minRight=1;penetrations=0;var elbows=new[]{worldToFrame.MultiplyPoint3x4(animator.GetBoneTransform(HumanBodyBones.LeftLowerArm).position),worldToFrame.MultiplyPoint3x4(animator.GetBoneTransform(HumanBodyBones.RightLowerArm).position)};var wrists=new[]{worldToFrame.MultiplyPoint3x4(animator.GetBoneTransform(HumanBodyBones.LeftHand).position),worldToFrame.MultiplyPoint3x4(animator.GetBoneTransform(HumanBodyBones.RightHand).position)};
                foreach(var vertex in hands){var p=points[vertex.index];int sideIndex=vertex.side<0?0:1;var direction=wrists[sideIndex]-elbows[sideIndex];if(!vertex.hand&&Vector3.Dot(p-elbows[sideIndex],direction)<direction.sqrMagnitude*.45f)continue;
                    float boundary=vertex.side<0?float.PositiveInfinity:float.NegativeInfinity;bool hit=false;
                    for(int i=0;i<triangles.Length;i+=3){var a=points[triangles[i]];var b=points[triangles[i+1]];var c=points[triangles[i+2]];
                        float by=b.y-a.y,bz=b.z-a.z,cy=c.y-a.y,cz=c.z-a.z,py=p.y-a.y,pz=p.z-a.z;float det=by*cz-bz*cy;if(Mathf.Abs(det)<1e-10f)continue;float u=(py*cz-pz*cy)/det,v=(by*pz-bz*py)/det;if(u<0||v<0||u+v>1)continue;
                        float x=a.x+u*(b.x-a.x)+v*(c.x-a.x);boundary=vertex.side<0?Mathf.Min(boundary,x):Mathf.Max(boundary,x);hit=true;
                    }
                    if(!hit)continue;float clearance=vertex.side<0?boundary-p.x:p.x-boundary;min=Mathf.Min(min,clearance);if(vertex.side<0)minLeft=Mathf.Min(minLeft,clearance);else minRight=Mathf.Min(minRight,clearance);if(clearance<-.001f)penetrations++;
                }return min;
            }
        }
        static Surface liveSurface;static Mesh liveMesh;static int liveMeshId;
        internal static float Live(VisEquipment visual,Animator animator){
            if(!TestHarness.Active)throw new InvalidOperationException("Isolated tests only");var renderer=visual.m_bodyModel;int id=renderer.sharedMesh.GetInstanceID();if(liveSurface==null||id!=liveMeshId){liveSurface=new Surface(renderer);liveMeshId=id;}if(liveMesh==null)liveMesh=new Mesh();renderer.BakeMesh(liveMesh,false);
            var coordinate=Matrix4x4.TRS(animator.transform.position,animator.transform.rotation,Vector3.one).inverse;var map=coordinate*Matrix4x4.TRS(renderer.transform.position,renderer.transform.rotation,Vector3.one);var points=liveMesh.vertices;for(int i=0;i<points.Length;i++)points[i]=map.MultiplyPoint3x4(points[i]);int count;float left,right;return liveSurface.Measure(points,animator,coordinate,out count,out left,out right);
        }
        internal static IEnumerator Fit(string reports,VisEquipment visual,Animator animator,AnimationClip[] originals)
        {
            if(!TestHarness.Active||Player.m_localPlayer!=null||Plugin.BodyShape.Value!=BodyType.Slim)throw new InvalidOperationException("Slim isolated menu actor required");
            string root=Path.Combine(reports,"hand-clearance");Directory.CreateDirectory(root);var renderer=visual.m_bodyModel;var surface=new Surface(renderer);var frame=visual.GetComponentInParent<Player>().transform;
            var baked=new Mesh();var graph=PlayableGraph.Create("isolated hand clearance fitting");graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var output=AnimationPlayableOutput.Create(graph,"pose",animator);var handler=new HumanPoseHandler(animator.avatar,animator.transform);bool oldEvents=animator.fireEvents;var oldCulling=animator.cullingMode;animator.fireEvents=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            bool release=File.Exists(Path.Combine(root,"evaluate-release.txt"));int samples=release?241:48;
            var csv=new StringBuilder("clip,inset,twistDelta,minClearance,penetratingVertexSamples,minimumElbowWidth\n");
            var phaseCsv=new StringBuilder("clip,twistDelta,phase,leftClearance,rightClearance\n");
            var transforms=animator.GetComponentsInChildren<Transform>(true);var savedP=transforms.Select(t=>t.localPosition).ToArray();var savedR=transforms.Select(t=>t.localRotation).ToArray();
            try{
                graph.Play();foreach(string name in new[]{"Walk New","Jog New","Jog New Fast","Run New"}){
                    var clip=release?PostureClipOverrides.Clips[name]:originals.Single(c=>c.name==name);var playable=AnimationClipPlayable.Create(graph,clip);playable.SetApplyFootIK(false);playable.SetApplyPlayableIK(false);output.SetSourcePlayable(playable);
                    var candidates=new[]{new Candidate(.36f,name=="Walk New"?-.12f:-.14f),new Candidate(.36f,0),new Candidate(.36f,.04f),new Candidate(.34f,0),new Candidate(.32f,0),new Candidate(.32f,.04f),new Candidate(.30f,.04f),new Candidate(.30f,.08f),new Candidate(.28f,0),new Candidate(.28f,.04f)};
                    string grid=Path.Combine(root,"candidate-grid.csv");if(File.Exists(grid))candidates=File.ReadAllLines(grid).Where(l=>l.Length>0).Select(l=>{var v=l.Split(',');var c=new Candidate(float.Parse(v[0],CultureInfo.InvariantCulture),float.Parse(v[1],CultureInfo.InvariantCulture));if(c.inset<0||c.inset>.5f||Mathf.Abs(c.twist)>.3f)throw new InvalidOperationException("Candidate out of bounds");return c;}).ToArray();
                    if(release)candidates=new[]{new Candidate(0,0)};
                    foreach(var candidate in candidates){float min=1,minElbows=1;int totalPenetrations=0;
                        for(int i=0;i<samples;i++){
                            playable.SetTime(i*clip.length/(release?samples-1:samples));graph.Evaluate(.000001f);HumanPose pose=new HumanPose();if(!release)handler.GetHumanPose(ref pose);
                            if(!release){foreach(string muscle in new[]{"Left Arm Down-Up","Right Arm Down-Up","Left Shoulder Down-Up","Right Shoulder Down-Up","Left Arm Twist In-Out","Right Arm Twist In-Out"}){int index=Array.IndexOf(HumanTrait.MuscleName,muscle);pose.muscles[index]+=muscle.Contains("Twist")?candidate.twist:muscle.Contains("Shoulder")?-.02f:-candidate.inset;}handler.SetHumanPose(ref pose);}
                            renderer.BakeMesh(baked,false);var vertices=baked.vertices;var map=frame.worldToLocalMatrix*Matrix4x4.TRS(renderer.transform.position,renderer.transform.rotation,Vector3.one);for(int j=0;j<vertices.Length;j++)vertices[j]=map.MultiplyPoint3x4(vertices[j]);int penetrations;float leftClearance,rightClearance;min=Mathf.Min(min,surface.Measure(vertices,animator,frame.worldToLocalMatrix,out penetrations,out leftClearance,out rightClearance));totalPenetrations+=penetrations;phaseCsv.AppendLine(name+","+F(candidate.twist)+","+F(i/(float)(release?samples-1:samples))+","+F(leftClearance)+","+F(rightClearance));
                            var left=frame.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.LeftLowerArm).position);var right=frame.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.RightLowerArm).position);minElbows=Mathf.Min(minElbows,right.x-left.x);
                        }
                        csv.AppendLine(name+","+F(candidate.inset)+","+F(candidate.twist)+","+F(min)+","+totalPenetrations+","+F(minElbows));File.WriteAllText(Path.Combine(root,release?"release-clearance.csv":"candidate-fit.csv"),csv.ToString());yield return null;
                        File.WriteAllText(Path.Combine(root,release?"release-phases.csv":"phase-fit.csv"),phaseCsv.ToString());
                    }playable.Destroy();
                }File.WriteAllText(Path.Combine(root,release?"release-complete.txt":"fit-complete.txt"),"Native fitted body mesh; hands/fingers and distal forearms against non-arm skin triangles; phases="+samples+" per candidate.\n");
            }finally{handler.Dispose();graph.Destroy();UnityEngine.Object.Destroy(baked);animator.fireEvents=oldEvents;animator.cullingMode=oldCulling;for(int i=0;i<transforms.Length;i++){transforms[i].localPosition=savedP[i];transforms[i].localRotation=savedR[i];}}
        }
        static string F(float value){return value.ToString("R",CultureInfo.InvariantCulture);}
    }
}
