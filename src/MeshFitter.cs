using System;
using System.Collections.Generic;
using UnityEngine;
namespace Astra.FemaleOverhaul
{
    internal static class MeshFitter
    {
        internal sealed class State
        {
            internal SkinnedMeshRenderer Renderer;
            internal Mesh Original,Modified;
            internal readonly Dictionary<string,Mesh> Comparisons=new Dictionary<string,Mesh>();
            internal Bounds OriginalBounds;
            internal bool Rigid,WasV04;
            internal void Restore(){if(Renderer!=null&&Renderer.sharedMesh==Modified){Renderer.sharedMesh=Original;Renderer.localBounds=OriginalBounds;}}
            internal void Dispose(){Restore();if(Modified!=null)UnityEngine.Object.Destroy(Modified);foreach(var mesh in Comparisons.Values)UnityEngine.Object.Destroy(mesh);Comparisons.Clear();}
        }
        struct Frame
        {
            internal Vector3 Center,Right,Up,Forward;
            internal float Height,Min;
            internal Point Normalize(Vector3 v)
            {
                var d=v-Center;
                return new Point(Vector3.Dot(d,Right)/Height,(Vector3.Dot(v,Up)-Min)/Height,Vector3.Dot(d,Forward)/Height);
            }
            internal Vector3 Deform(Vector3 v,bool rigid,double waist,bool dress=false,bool published=false,bool curvyComparison=false)
            {
                var p=Normalize(v);
                var q=published?ShapePublished.ApplyBody(p,curvyComparison?BodyType.Curvy:Plugin.BodyShape.Value,1,rigid):Shape.ApplyBody(p,Plugin.BodyShape.Value,1,rigid);
                if(dress)
                {
                    // Garment ease for the verified hip/upper-thigh contact. This is
                    // never used by the body or other equipment deformation path.
                    double ease=.008*Shape.Bell(p.Y,.575,.145)*(1-Shape.Smooth(.13,.17,Math.Abs(p.X)));
                    double radial=Math.Sqrt(q.X*q.X+q.Z*q.Z);
                    if(radial>1e-8)q=new Point(q.X+ease*q.X/radial,q.Y,q.Z+ease*q.Z/radial);
                }
                return v+Right*(float)((q.X-p.X)*Height)+Up*(float)((q.Y-p.Y)*Height)+Forward*(float)((q.Z-p.Z)*Height);
            }
        }
        internal static void Apply(SkinnedMeshRenderer renderer,Mesh source,SkinnedMeshRenderer body,Mesh bodySource,bool rigid,bool wasV04=true)
        {
            if(source==null||bodySource==null||!bodySource.isReadable)return;
            var readable=ReadableMesh.Get(source);if(readable==null)return;
            State old;int id=renderer.GetInstanceID();
            if(Plugin.Meshes.TryGetValue(id,out old))
            {
                if(old.Original==source&&old.Rigid==rigid&&old.WasV04==wasV04){renderer.sharedMesh=old.Modified;renderer.localBounds=old.Modified.bounds;return;}
                old.Dispose();Plugin.Meshes.Remove(id);
            }
            double maxDelta;
            var clone=Build(renderer,source,body,bodySource,rigid,Shape.SelectedArmReduction,out maxDelta);
            var state=new State{Renderer=renderer,Original=source,Modified=clone,OriginalBounds=renderer.localBounds,Rigid=rigid,WasV04=wasV04};
            Plugin.Meshes[id]=state;renderer.sharedMesh=clone;renderer.localBounds=clone.bounds;
            Plugin.Info("Fitted "+renderer.name+" / "+source.name+" vertices="+clone.vertexCount+" maxDelta="+maxDelta.ToString("F4")+" rigid="+rigid);
            TestHarness.RecordMesh(renderer,readable,clone);
        }
        internal static Mesh Comparison(State state,VisEquipment visual,string variant)
        {
            if(!TestHarness.Active)throw new InvalidOperationException("Comparison geometry is test-only");
            Mesh result;if(state.Comparisons.TryGetValue(variant,out result))return result;
            double waist=variant=="published"?Shape.SelectedArmReduction:variant=="v05"?0:variant=="armA"?.08:variant=="armB"?.13:.18;
            double delta;
            result=Build(state.Renderer,state.Original,visual.m_bodyModel,visual.m_models[1].m_mesh,state.Rigid,waist,out delta,false,variant=="published"||variant=="curvy",variant=="curvy");
            state.Comparisons.Add(variant,result);TestHarness.RecordVariant(variant,state.Original.name,result);return result;
        }
        internal static Mesh PrepareClothRest(SkinnedMeshRenderer renderer,Mesh source,SkinnedMeshRenderer body,Mesh bodySource,out Func<Vector3,Vector3> deform)
        {
            var readable=ReadableMesh.Get(source);if(readable==null)throw new InvalidOperationException("No readable cloth source");
            double delta;var result=Build(renderer,source,body,bodySource,false,Shape.SelectedArmReduction,out delta,true);
            var vertices=readable.vertices;var fitted=result.vertices;var triangles=readable.triangles;
            // A reduced cloth selection point has no skin weights of its own. Carry
            // its offset with the closest original surface triangle's displacement,
            // rather than incorrectly assigning one bind matrix to the entire dress.
            deform=point=>{
                float nearest=float.MaxValue;var displacement=Vector3.zero;
                for(int i=0;i<triangles.Length;i+=3)
                {
                    int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                    if(Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]).sqrMagnitude<1e-20f)continue;
                    var weights=ClosestTriangleWeights(point,vertices[a],vertices[b],vertices[c]);
                    var closest=vertices[a]*weights.x+vertices[b]*weights.y+vertices[c]*weights.z;
                    float distance=(closest-point).sqrMagnitude;if(distance>=nearest)continue;nearest=distance;
                    displacement=(fitted[a]-vertices[a])*weights.x+(fitted[b]-vertices[b])*weights.y+(fitted[c]-vertices[c])*weights.z;
                }
                if(nearest>readable.bounds.size.sqrMagnitude*.075f*.075f)throw new InvalidOperationException("Cloth selection point too far from its source surface: "+Math.Sqrt(nearest));
                return point+displacement;
            };
            TestHarness.RecordVariant("cloth-original",source.name,readable);
            TestHarness.RecordMesh(renderer,readable,result);return result;
        }
        static Vector3 ClosestTriangleWeights(Vector3 p,Vector3 a,Vector3 b,Vector3 c)
        {
            var ab=b-a;var ac=c-a;var ap=p-a;float d1=Vector3.Dot(ab,ap),d2=Vector3.Dot(ac,ap);
            if(d1<=0&&d2<=0)return new Vector3(1,0,0);
            var bp=p-b;float d3=Vector3.Dot(ab,bp),d4=Vector3.Dot(ac,bp);
            if(d3>=0&&d4<=d3)return new Vector3(0,1,0);
            float vc=d1*d4-d3*d2;
            if(vc<=0&&d1>=0&&d3<=0){float v=d1/(d1-d3);return new Vector3(1-v,v,0);}
            var cp=p-c;float d5=Vector3.Dot(ab,cp),d6=Vector3.Dot(ac,cp);
            if(d6>=0&&d5<=d6)return new Vector3(0,0,1);
            float vb=d5*d2-d1*d6;
            if(vb<=0&&d2>=0&&d6<=0){float w=d2/(d2-d6);return new Vector3(1-w,0,w);}
            float va=d3*d6-d5*d4;
            if(va<=0&&(d4-d3)>=0&&(d5-d6)>=0){float w=(d4-d3)/((d4-d3)+(d5-d6));return new Vector3(0,1-w,w);}
            float inverse=1/(va+vb+vc);return new Vector3(1-(vb+vc)*inverse,vb*inverse,vc*inverse);
        }
        static Mesh Build(SkinnedMeshRenderer renderer,Mesh source,SkinnedMeshRenderer body,Mesh bodySource,bool rigid,double waist,out double maxDelta,bool preserveTopology=false,bool published=false,bool curvyComparison=false)
        {
            source=ReadableMesh.Get(source);if(source==null)throw new InvalidOperationException("No safe readable source");
            var frame=MakeFrame(body,bodySource);
            var originalMaps=VertexMaps(renderer,source,body,bodySource);
            Mesh clone;
            if(!rigid&&!preserveTopology)
            {
                var originalVertices=source.vertices;var normalized=new Point[originalVertices.Length];
                for(int i=0;i<normalized.Length;i++)normalized[i]=frame.Normalize(originalMaps[i].MultiplyPoint3x4(originalVertices[i]));
                clone=SurfaceRefiner.Refine(source,normalized);
            }
            else clone=UnityEngine.Object.Instantiate(source);
            var maps=VertexMaps(renderer,clone,body,bodySource);
            var vertices=clone.vertices;var normals=clone.normals;var tangents=clone.tangents;
            float step=frame.Height*.0001f;maxDelta=0;
            for(int i=0;i<vertices.Length;i++)
            {
                var toBody=maps[i];var fromBody=toBody.inverse;
                Vector3 v=vertices[i];Vector3 q=fromBody.MultiplyPoint3x4(frame.Deform(toBody.MultiplyPoint3x4(v),rigid,waist,preserveTopology,published,curvyComparison));
                maxDelta=Math.Max(maxDelta,(q-v).magnitude);vertices[i]=q;
                // Transport original normals with the deformation Jacobian, preserving split hard edges.
                var j=Matrix4x4.identity;
                for(int axis=0;axis<3;axis++)
                {
                    var dv=Vector3.zero;dv[axis]=step;
                    var plus=fromBody.MultiplyPoint3x4(frame.Deform(toBody.MultiplyPoint3x4(v+dv),rigid,waist,preserveTopology,published,curvyComparison));
                    var minus=fromBody.MultiplyPoint3x4(frame.Deform(toBody.MultiplyPoint3x4(v-dv),rigid,waist,preserveTopology,published,curvyComparison));
                    j.SetColumn(axis,new Vector4((plus.x-minus.x)/(2*step),(plus.y-minus.y)/(2*step),(plus.z-minus.z)/(2*step),0));
                }
                if(normals.Length==vertices.Length)normals[i]=j.inverse.transpose.MultiplyVector(normals[i]).normalized;
                if(tangents.Length==vertices.Length)
                {
                    var t=j.MultiplyVector(new Vector3(tangents[i].x,tangents[i].y,tangents[i].z)).normalized;
                    if(normals.Length==vertices.Length)t=(t-normals[i]*Vector3.Dot(t,normals[i])).normalized;
                    tangents[i]=new Vector4(t.x,t.y,t.z,tangents[i].w);
                }
            }
            clone.name=source.name+(published?" [OSYRN Curvy]":" [OSYRN "+Plugin.BodyShape.Value+"]");
            clone.vertices=vertices;
            if(normals.Length==vertices.Length)clone.normals=normals;
            if(tangents.Length==vertices.Length)clone.tangents=tangents;
            clone.RecalculateBounds();
            return clone;
        }
        static Frame MakeFrame(SkinnedMeshRenderer body,Mesh source)
        {
            Vector3 right=body.transform.InverseTransformDirection(body.transform.root.right).normalized;
            Vector3 up=body.transform.InverseTransformDirection(body.transform.root.up).normalized;
            Vector3 forward=body.transform.InverseTransformDirection(body.transform.root.forward).normalized;
            float min=float.MaxValue,max=float.MinValue;
            foreach(var v in source.vertices){float h=Vector3.Dot(v,up);min=Math.Min(min,h);max=Math.Max(max,h);}
            if(max-min<.00001f)throw new InvalidOperationException("Unexpected body height");
            return new Frame{Center=source.bounds.center,Right=right,Up=up,Forward=forward,Height=max-min,Min=min};
        }
        static Matrix4x4[] VertexMaps(SkinnedMeshRenderer r,Mesh source,SkinnedMeshRenderer body,Mesh bodySource)
        {
            var result=new Matrix4x4[source.vertexCount];
            if(r==body){for(int i=0;i<result.Length;i++)result[i]=Matrix4x4.identity;return result;}
            var rb=r.bones;var bb=body.bones;var rp=source.bindposes;var bp=bodySource.bindposes;
            if(rb.Length!=rp.Length||bb.Length!=bp.Length)throw new InvalidOperationException("Incomplete bind pose map");
            var maps=new Matrix4x4[rb.Length];var matched=new bool[rb.Length];
            for(int i=0;i<rb.Length;i++)for(int j=0;j<bb.Length;j++)
                if(rb[i]!=null&&bb[j]!=null&&rb[i].name==bb[j].name){maps[i]=bp[j].inverse*rp[i];matched[i]=true;break;}
            // Retain the established v0.4 map exactly for common-bind-pose meshes.
            bool found=false,uniform=true;var first=Matrix4x4.identity;
            for(int i=0;i<maps.Length;i++)if(matched[i])
            {
                if(!found){first=maps[i];found=true;}
                else for(int row=0;row<4;row++)for(int col=0;col<4;col++)if(Math.Abs(first[row,col]-maps[i][row,col])>.025f)uniform=false;
            }
            if(!found)throw new InvalidOperationException("No shared equipment bones");
            if(uniform){for(int i=0;i<result.Length;i++)result[i]=first;return result;}
            // The weighted equipment-bind -> body-bind map supports garments authored
            // in different rest poses without altering bones, weights or animations.
            using(var counts=source.GetBonesPerVertex())using(var weights=source.GetAllBoneWeights())
            {
                if(counts.Length!=result.Length)throw new InvalidOperationException("Incomplete equipment skin weights");
                int offset=0;
                for(int v=0;v<result.Length;v++)
                {
                    var map=Matrix4x4.zero;float sum=0;
                    for(int k=0;k<counts[v];k++)
                    {
                        var weight=weights[offset++];if(weight.weight<=0)continue;
                        if(weight.boneIndex>=matched.Length||!matched[weight.boneIndex])throw new InvalidOperationException("Equipment has an unmatched weighted bone: "+r.name);
                        var boneMap=maps[weight.boneIndex];sum+=weight.weight;
                        for(int row=0;row<4;row++)for(int col=0;col<4;col++)map[row,col]+=boneMap[row,col]*weight.weight;
                    }
                    if(sum<.99f||sum>1.01f)throw new InvalidOperationException("Invalid equipment weight sum");
                    for(int row=0;row<4;row++)for(int col=0;col<4;col++)map[row,col]/=sum;
                    if(Math.Abs(map.determinant)<1e-8f)throw new InvalidOperationException("Singular equipment bind map");
                    result[v]=map;
                }
            }
            return result;
        }
    }
}
