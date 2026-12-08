using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Collections;
namespace Astra.FemaleOverhaul
{
    internal static class SurfaceRefiner
    {
        internal static Mesh Refine(Mesh source,Point[] normalized)
        {
            if(source.blendShapeCount!=0)throw new InvalidOperationException("Unexpected blend shapes; refuse topology change");
            int[][] tris=new int[source.subMeshCount][];
            for(int i=0;i<tris.Length;i++)tris[i]=source.GetTriangles(i);
            var plan=new SurfacePlan(normalized,tris);
            // A fresh vertex buffer avoids converting the game's compressed weight layout in place.
            var mesh=new Mesh{name=source.name,indexFormat=source.indexFormat,subMeshCount=source.subMeshCount,bindposes=source.bindposes};
            int count=source.vertexCount+plan.Edges.Count;
            var vertices=new List<Vector3>(source.vertices);
            var normals=new List<Vector3>(source.normals);
            var tangents=new List<Vector4>(source.tangents);
            var weights=new List<List<BoneWeight1>>();
            using(var counts=source.GetBonesPerVertex())using(var all=source.GetAllBoneWeights())
            {
                int cursor=0;for(int i=0;i<source.vertexCount;i++){var list=new List<BoneWeight1>();for(int j=0;j<counts[i];j++)list.Add(all[cursor++]);weights.Add(list);}
            }
            var colors=new List<Color>(source.colors);
            foreach(var e in plan.Edges)
            {
                int a=e[0],b=e[1];vertices.Add((vertices[a]+vertices[b])*.5f);
                if(normals.Count>0)normals.Add((normals[a]+normals[b]).normalized);
                if(tangents.Count>0){var t=(tangents[a]+tangents[b])*.5f;t.w=tangents[a].w;tangents.Add(t);}
                weights.Add(Blend(weights[a],weights[b]));
                if(colors.Count>0)colors.Add((colors[a]+colors[b])*.5f);
            }
            mesh.vertices=vertices.ToArray();
            if(normals.Count==count)mesh.normals=normals.ToArray();
            if(tangents.Count==count)mesh.tangents=tangents.ToArray();
            var skinCounts=new byte[count];var skinWeights=new List<BoneWeight1>();
            for(int i=0;i<count;i++){skinCounts[i]=(byte)weights[i].Count;skinWeights.AddRange(weights[i]);}
            using(var counts=new NativeArray<byte>(skinCounts,Allocator.Temp))
            using(var all=new NativeArray<BoneWeight1>(skinWeights.ToArray(),Allocator.Temp))mesh.SetBoneWeights(counts,all);
            if(colors.Count==count)mesh.colors=colors.ToArray();
            for(int channel=0;channel<8;channel++)
            {
                var uv=new List<Vector4>();source.GetUVs(channel,uv);if(uv.Count==0)continue;
                foreach(var e in plan.Edges)uv.Add((uv[e[0]]+uv[e[1]])*.5f);
                mesh.SetUVs(channel,uv);
            }
            for(int i=0;i<tris.Length;i++)mesh.SetTriangles(plan.Submeshes[i],i,false);
            mesh.RecalculateBounds();return mesh;
        }
        static List<BoneWeight1> Blend(List<BoneWeight1> a,List<BoneWeight1> b)
        {
            var w=new Dictionary<int,float>();
            foreach(var list in new[]{a,b})foreach(var influence in list)
            {if(influence.weight<=0)continue;if(!w.ContainsKey(influence.boneIndex))w[influence.boneIndex]=0;w[influence.boneIndex]+=influence.weight*.5f;}
            var pairs=new List<KeyValuePair<int,float>>(w);pairs.Sort((x,y)=>y.Value.CompareTo(x.Value));
            var result=new List<BoneWeight1>();foreach(var pair in pairs)result.Add(new BoneWeight1{boneIndex=pair.Key,weight=pair.Value});return result;
        }
    }
}
