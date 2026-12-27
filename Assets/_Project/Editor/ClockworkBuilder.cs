using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using SevenDays.Presentation.Repair;

namespace SevenDays.EditorTools
{
    public static class ClockworkBuilder
    {
        const string Folder="Assets/_Project/ClockworkStages/";
        static readonly string[] Labels={"M01_Gears","M05_Controls","M02_Core","Frame"};
        static readonly Vector3[] Centers={new Vector3(1.14f,.2f,-1.76f),new Vector3(-1.42f,.2f,-1.43f),new Vector3(.13f,.2f,.34f)};

        static GameObject Child(Transform t,string name)
        {
            var go=new GameObject(name);
            go.transform.SetParent(t,false);
            return go;
        }

        static Material Surface(string id,Color color,Texture2D tex=null)
        {
            var path=Folder+id+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m) return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor",color);
            if(tex) m.SetTexture("_BaseMap",tex);
            m.SetFloat("_Smoothness",tex ? .22f:.38f);
            m.SetFloat("_Metallic",tex ? .04f:.35f);
            m.SetFloat("_Cull",0);
            AssetDatabase.CreateAsset(m,path);
            return m;
        }

        // Classify triangles in deck coordinates; retain the rails and the stair on the frame.
        static int Group(Vector3 v)
        {
            if(v.y<.243f || Mathf.Abs(v.x)>2.36f || v.z< -2.62f || Mathf.Abs(v.x)-v.z>3.82f) return 3;
            if(v.z<-.69f && v.x>.02f) return 0;
            if(v.x<=.02f && (v.z< -1.35f || (v.z<-.60f && v.x<-.74f)))return 1;
            if(v.z>-.64f && v.z<1.24f && v.x>-.91f && v.x<1.13f &&
                (v.x>=-.45f || v.z<.88f) && (v.x<.77f || v.z<.93f)) return 2;
            return 3;
        }

        static Mesh[] Split(string id,bool fixedUp,string level)
        {
            var src=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Project/HybridMeshes/"+id+"_"+level+".asset");
            var fbx=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/"+id+".fbx");
            if(!src||!fbx)throw new System.Exception("Missing source "+id+level);
            var tr=fbx.GetComponentInChildren<MeshFilter>().transform;
            var b=fbx.GetComponentInChildren<Renderer>().bounds;
            var verts=src.vertices;var ns=src.normals;var uv=src.uv;var indices=src.triangles;
            var turn=Quaternion.Euler(0,180,0);
            var floor=new Vector3(b.center.x,b.min.y,b.center.z);
            for(int i=0;i<verts.Length;i++)
            {
                verts[i]=turn*(tr.TransformPoint(verts[i])-floor)*(6f/b.size.x)
                         +new Vector3(0,fixedUp?-.16f:-.135f,fixedUp?-.33f:-.42f);
                ns[i]=turn*tr.TransformDirection(ns[i]);
            }
            var result=new Mesh[4];
            for(int group=0;group<4;group++)
            {
                var vs=new List<Vector3>();var normals=new List<Vector3>();var tex=new List<Vector2>();var tris=new List<int>();
                var map=new Dictionary<int,int>();
                for(int i=0;i<indices.Length;i+=3)
                {
                    if(Group((verts[indices[i]]+verts[indices[i+1]]+verts[indices[i+2]])/3f)!=group)continue;
                    for(int j=0;j<3;j++)
                    {
                        int a=indices[i+j];
                        if(!map.TryGetValue(a,out var dst))
                        {
                            dst=vs.Count;map.Add(a,dst);vs.Add(verts[a]);normals.Add(ns[a]);tex.Add(uv[a]);
                        }
                        tris.Add(dst);
                    }
                }
                if(tris.Count==0)throw new System.Exception("No triangles "+Labels[group]);
                var name=(fixedUp?"Restored_":"Damaged_")+Labels[group]+"_"+level;
                var path=Folder+name+".asset";
                var m=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool create=!m;
                if(create)m=new Mesh{name=name};else m.Clear();
                m.indexFormat=vs.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16;
                m.SetVertices(vs);m.SetNormals(normals);m.SetUVs(0,tex);m.SetTriangles(tris,0);m.RecalculateTangents();
                if(create)AssetDatabase.CreateAsset(m,path);
                else { EditorUtility.SetDirty(m);AssetDatabase.SaveAssetIfDirty(m); }
                result[group]=m;
            }
            return result;
        }

        static GameObject[] Parts(Transform parent,bool repaired)
        {
            var id=repaired?"SM_Machine":"SM_Block_Machine";
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+id+"_Color.jpg");
            if(!tex)throw new System.Exception(id+" color missing");
            var mat=Surface(id,Color.white,tex);
            var near=Split(id,repaired,"Near");var far=Split(id,repaired,"Far");
            var groups=new GameObject[4];
            for(int i=0;i<4;i++)
            {
                var go=groups[i]=Child(parent,(repaired?"Restored_":"Broken_")+Labels[i]);
                var lod=go.AddComponent<LODGroup>();
                var levels=new LOD[2];
                for(int k=0;k<2;k++)
                {
                    var g=Child(go.transform,k==0?"Detail":"Distance");
                    g.AddComponent<MeshFilter>().sharedMesh=k==0?near[i]:far[i];
                    var mr=g.AddComponent<MeshRenderer>();mr.sharedMaterial=mat;
                    if(k==1)mr.shadowCastingMode=ShadowCastingMode.Off;
                    levels[k]=new LOD(k==0?.20f:.001f,new Renderer[]{mr});
                }
                lod.SetLODs(levels);lod.localReferencePoint=new Vector3(0,1.8f,0);lod.size=6f;
            }
            return groups;
        }

        static void Bar(Transform p,Vector3 at,Vector3 size,Material m)
        {
            var g=Child(p,"Trim");
            g.transform.localPosition=at;g.transform.localScale=size;
            g.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            g.AddComponent<MeshRenderer>().sharedMaterial=m;
        }
        static Light Glow(Transform p,string name,Vector3 at,float range,float power)
        {
            var g=Child(p,name);g.transform.localPosition=at;
            var l=g.AddComponent<Light>();l.type=LightType.Point;l.range=range;l.intensity=power;
            l.color=new Color(1,.66f,.26f);l.shadows=LightShadows.None;l.enabled=false;return l;
        }

        public static void Attach(Transform root)
        {
            if(root.Find("ClockworkStages"))return;
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true)) r.enabled=false;
            foreach(var l in root.GetComponentsInChildren<Light>(true))l.enabled=false;
            foreach(var group in root.GetComponentsInChildren<LODGroup>(true))group.enabled=false;
            var t=Child(root,"ClockworkStages").transform;
            var s=t.gameObject.AddComponent<MachineStages>();
            s.damaged=Parts(t,false);s.restored=Parts(t,true);
            var brass=Surface("Brass",new Color(.84f,.49f,.16f));
            var inset=Surface("Copper",new Color(.62f,.33f,.15f));
            s.mounts=new GameObject[3];
            for(int i=0;i<3;i++)
            {
                var g=s.mounts[i]=Child(t,Labels[i]+"_Footing");
                g.transform.localPosition=Centers[i]+Vector3.up*.033f;
                var size=i==0?new Vector3(2.04f,.064f,1.12f):i==1?new Vector3(1.07f,.064f,1.12f):new Vector3(1.6f,.064f,1.52f);
                Bar(g.transform,Vector3.zero,size,brass);
                Bar(g.transform,Vector3.up*.031f,size-new Vector3(.06f,.034f,.06f),inset);
                if(i==1)Bar(g.transform,new Vector3(.92f,0,-.61f),new Vector3(1.04f,.09f,.61f),inset);
            }
            s.coreLight=Glow(t,"CoreGlow",new Vector3(.14f,1.24f,-.49f),1.9f,1.1f);
            s.flash=Glow(t,"Restoration",Vector3.zero,3.4f,0);
            s.secondHand=Child(t,"Seconds").transform;
            s.secondHand.localPosition=new Vector3(-1.12f,2.24f,1.005f);
            s.secondHand.localRotation=Quaternion.Euler(0,-28,0);
            Bar(s.secondHand,new Vector3(0,.39f,0),new Vector3(.027f,1.37f,.027f),brass);
            s.Show(0);
        }
    }
}
