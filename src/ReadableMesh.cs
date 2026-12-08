using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Astra.FemaleOverhaul
{
    // Read-only GPU buffer access; the imported mesh and its readability flag are never changed.
    internal static class ReadableMesh
    {
        static readonly Dictionary<int,Mesh> cache=new Dictionary<int,Mesh>();
        internal static Mesh Get(Mesh source)
        {
            if(source.isReadable)return source;
            Mesh result;if(cache.TryGetValue(source.GetInstanceID(),out result))return result;
            if(source.blendShapeCount!=0)throw new InvalidOperationException("GPU copy with blend shapes requires separate validation: "+source.name);
            var copy=new Mesh();copy.name=source.name;
            try
            {
                copy.SetVertexBufferParams(source.vertexCount,source.GetVertexAttributes());
                for(int stream=0;stream<source.vertexBufferCount;stream++)
                using(var buffer=source.GetVertexBuffer(stream))
                {
                    var data=new byte[buffer.count*buffer.stride];buffer.GetData(data);
                    copy.SetVertexBufferData(data,0,0,data.Length,stream,MeshUpdateFlags.DontRecalculateBounds);
                }
                using(var buffer=source.GetIndexBuffer())
                {
                    int size=source.indexFormat==IndexFormat.UInt16?2:4;
                    var data=new byte[buffer.count*buffer.stride];buffer.GetData(data);
                    copy.SetIndexBufferParams(data.Length/size,source.indexFormat);
                    copy.SetIndexBufferData(data,0,0,data.Length,MeshUpdateFlags.DontRecalculateBounds);
                }
                copy.subMeshCount=source.subMeshCount;
                for(int i=0;i<source.subMeshCount;i++)copy.SetSubMesh(i,source.GetSubMesh(i),MeshUpdateFlags.DontRecalculateBounds);
                copy.bindposes=source.bindposes;
                using(var counts=source.GetBonesPerVertex())using(var weights=source.GetAllBoneWeights())
                {
                    if(source.bindposes.Length>0&&counts.Length!=source.vertexCount)throw new InvalidOperationException("Original skin weights unavailable for "+source.name);
                    if(counts.Length>0)copy.SetBoneWeights(counts,weights);
                }
                copy.RecalculateBounds();
                if(copy.vertexCount!=source.vertexCount||copy.bindposes.Length!=source.bindposes.Length)throw new InvalidOperationException("GPU copy invariant failed");
                cache.Add(source.GetInstanceID(),copy);Plugin.Info("Read-only GPU mesh copy: "+source.name+" vertices="+copy.vertexCount);return copy;
            }
            catch(Exception e){UnityEngine.Object.Destroy(copy);cache.Add(source.GetInstanceID(),null);Plugin.Warn("GPU mesh left original: "+source.name+" / "+e.Message);return null;}
        }
        internal static void Clear(){foreach(var mesh in cache.Values)UnityEngine.Object.Destroy(mesh);cache.Clear();}
    }
}
