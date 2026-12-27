using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace SevenDays.EditorTools
{
    public static class HybridBake
    {
        const string Root = "Assets/_Project/HybridMeshes";
        static Queue<string> queue;
        static string source;
        static int[] parent;
        static int Find(int a)
        {
            while(parent[a]!=a) { parent[a]=parent[parent[a]]; a=parent[a]; }
            return a;
        }

        // Contract actual edges only. UV seams retain separate attributes and share cell positions.
        static Mesh Reduce(Mesh src, Vector3[] vs, Vector3[] normals, Vector2[] uv, int[] idx, int resolution)
        {
            int n=vs.Length;
            var origin=src.bounds.min;
            var size=src.bounds.size;
            float scale=resolution/Mathf.Max(size.x, size.y, size.z);
            var cells=new Dictionary<int,int>();
            int[] cell=new int[n];
            var sums=new List<Vector3>();
            var count=new List<int>();
            parent=new int[n];
            for(int i=0;i<n;i++)
            {
                parent[i]=i;
                var p=(vs[i]-origin)*scale;
                int hash=(int)p.x+((int)p.y<<10)+((int)p.z<<20);
                if(!cells.TryGetValue(hash,out var k))
                {
                    k=sums.Count; cells.Add(hash,k); sums.Add(Vector3.zero); count.Add(0);
                }
                cell[i]=k; sums[k]+=vs[i]; count[k]++;
            }
            for(int i=0;i<idx.Length;i++)
            {
                int a=idx[i],b=idx[i%3==2?i-2:i+1];
                if(cell[a]==cell[b]) parent[Find(a)]=Find(b);
            }
            var verts=new List<Vector3>(); var ns=new List<Vector3>(); var tex=new List<Vector2>();
            var weights=new List<int>(); var faces=new List<int>();
            var map=new int[n];
            for(int i=0;i<n;i++)
            {
                int root=Find(i);
                if(map[root]==0)
                {
                    map[root]=verts.Count+1;
                    verts.Add(sums[cell[i]]/count[cell[i]]);
                    ns.Add(Vector3.zero); tex.Add(Vector2.zero); weights.Add(0);
                }
                int k=map[root]-1; ns[k]+=normals[i]; tex[k]+=uv[i]; weights[k]++;
            }
            for(int i=0;i<ns.Count;i++){ns[i]=ns[i].normalized;tex[i]/=weights[i];}
            for(int i=0;i<idx.Length;i+=3)
            {
                int a=idx[i],b=idx[i+1],c=idx[i+2];
                if(cell[a]==cell[b]||cell[a]==cell[c]||cell[b]==cell[c])continue;
                faces.Add(map[Find(a)]-1);faces.Add(map[Find(b)]-1);faces.Add(map[Find(c)]-1);
            }
            parent=null;
            var mesh=new Mesh {name=src.name+"_Grid"+resolution, indexFormat=verts.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(verts);mesh.SetNormals(ns);mesh.SetUVs(0,tex);mesh.SetTriangles(faces,0);
            mesh.bounds=src.bounds;mesh.RecalculateTangents();
            return mesh;
        }

        static void Bake(Mesh src)
        {
            if(src.vertexCount<40000||src.subMeshCount!=1||!src.HasVertexAttribute(VertexAttribute.TexCoord0))return;
            var key=Root+"/"+Path.GetFileNameWithoutExtension(source);
            if(File.Exists(key+"_Near.asset")&&File.Exists(key+"_Far.asset"))return;
            int n=src.vertexCount;
            using(var data=MeshUtility.AcquireReadOnlyMeshData(src))
            using(var vp=new NativeArray<Vector3>(n,Allocator.TempJob))
            using(var np=new NativeArray<Vector3>(n,Allocator.TempJob))
            using(var tp=new NativeArray<Vector2>(n,Allocator.TempJob))
            using(var ip=new NativeArray<int>((int)src.GetIndexCount(0),Allocator.TempJob))
            {
                var m=data[0];m.GetVertices(vp);m.GetNormals(np);m.GetUVs(0,tp);m.GetIndices(ip,0);
                var vs=vp.ToArray();var normals=np.ToArray();var uv=tp.ToArray();var idx=ip.ToArray();
                bool env=key.Contains("SM_ENV"),machine=key.Contains("SM_MACHINE");
                int detail=env?90:machine?174:128;
                foreach(bool far in new[]{false,true})
                {
                    string path=key+(far?"_Far.asset":"_Near.asset");
                    if(File.Exists(path))continue;
                    var reduced=Reduce(src,vs,normals,uv,idx,far?detail/3:detail);
                    if(reduced.GetIndexCount(0)<60)throw new System.Exception("Empty "+path);
                    AssetDatabase.CreateAsset(reduced,path);
                }
            }
        }

        public static string StartBake()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||queue!=null)return "busy";
            if(!AssetDatabase.IsValidFolder(Root))AssetDatabase.CreateFolder("Assets/_Project","HybridMeshes");
            queue=new Queue<string>(Directory.GetFiles("Assets/Art/Models","SM_*.fbx").OrderBy(p=>p.Contains("SM_ENV")?0:1));
            EditorApplication.update+=Step;
            return "baking "+queue.Count;
        }
        static void Step()
        {
            if(queue.Count==0||EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.update-=Step;queue=null;
                Debug.Log("[Hybrid] Finished "+Directory.GetFiles(Root,"*.asset").Length);
                return;
            }
            source=queue.Dequeue().Replace('\\','/');
            try
            {
                var meshes=AssetDatabase.LoadAllAssetsAtPath(source).OfType<Mesh>().ToArray();
                if(meshes.Length==1)Bake(meshes[0]);
                else Debug.LogWarning("[Hybrid] Check "+source+" "+meshes.Length);
            }
            catch(System.Exception e){Debug.LogError(source+" "+e);}
        }
    }
}
