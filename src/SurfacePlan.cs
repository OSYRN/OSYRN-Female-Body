using System;
using System.Collections.Generic;
namespace Astra.FemaleOverhaul
{
    // Conforming edge splits, including every face adjacent to a split edge. No T junctions.
    public sealed class SurfacePlan
    {
        public readonly List<int[]> Edges=new List<int[]>();
        public readonly List<int[]> Submeshes=new List<int[]>();
        public SurfacePlan(Point[] positions,int[][] submeshes)
        {
            var split=new Dictionary<long,int>();
            foreach(var tris in submeshes)for(int i=0;i<tris.Length;i+=3)for(int e=0;e<3;e++)
            {
                int a=tris[i+e],b=tris[i+(e+1)%3];long key=Key(a,b);
                if(!split.ContainsKey(key)&&Shape.RefineEdge(positions[a],positions[b]))
                {split[key]=positions.Length+Edges.Count;Edges.Add(new[]{a,b});}
            }
            foreach(var tris in submeshes)
            {
                var output=new List<int>();
                for(int i=0;i<tris.Length;i+=3)
                {
                    int a=tris[i],b=tris[i+1],c=tris[i+2],ab,bc,ca;
                    bool x=split.TryGetValue(Key(a,b),out ab),y=split.TryGetValue(Key(b,c),out bc),z=split.TryGetValue(Key(c,a),out ca);
                    int n=(x?1:0)+(y?1:0)+(z?1:0);
                    if(n==0)Add(output,a,b,c);
                    else if(n==3){Add(output,a,ab,ca);Add(output,ab,b,bc);Add(output,ca,bc,c);Add(output,ab,bc,ca);}
                    else if(n==1)
                    {
                        if(y){int t=a;a=b;b=c;c=t;ab=bc;}else if(z){int t=c;c=b;b=a;a=t;ab=ca;}
                        Add(output,a,ab,c);Add(output,ab,b,c);
                    }
                    else
                    {
                        // Rotate so AB and BC are the two split edges.
                        if(!x){int t=a;a=b;b=c;c=t;ab=bc;bc=ca;}else if(!y){int t=c;c=b;b=a;a=t;bc=ab;ab=ca;}
                        Add(output,a,ab,c);Add(output,ab,bc,c);Add(output,ab,b,bc);
                    }
                }
                Submeshes.Add(output.ToArray());
            }
        }
        static long Key(int a,int b){return ((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);}
        static void Add(List<int> list,int a,int b,int c){list.Add(a);list.Add(b);list.Add(c);}
    }
}
