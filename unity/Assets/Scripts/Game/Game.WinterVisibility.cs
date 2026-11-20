using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        internal int SnowStakeCount { get; private set; }

        void BuildSnowStakes()
        {
            var groups = new Dictionary<Vector2Int, MB>();
            var placed = new HashSet<Vector2Int>();
            foreach (var road in sroads)
            {
                if (road.walk || road.off != 0 || road.w < 4) continue;
                float toNext = 5;
                for (int i=0; i+3<road.p.Length; i+=2)
                {
                    var a=new Vector2(road.p[i],road.p[i+1]);
                    var b=new Vector2(road.p[i+2],road.p[i+3]);
                    float length=Vector2.Distance(a,b);
                    if(length<.01f) continue;
                    var dir=(b-a)/length;
                    var across=new Vector2(-dir.y,dir.x);
                    for(; toNext<length; toNext+=13)
                        for(int side=-1; side<=1; side+=2)
                        {
                            var p=a+dir*toNext+across*(side*(road.w*.5f+.48f));
                            if(Mathf.Abs(p.x)>HALF-3 || Mathf.Abs(p.y)>HALF-3) continue;
                            int k=idx(Mathf.RoundToInt((p.x+HALF)/CS),Mathf.RoundToInt((p.y+HALF)/CS));
                            if(kind[k]==1 || kind[k]>=7 || markS[k]==2) continue;
                            var slot=new Vector2Int(Mathf.FloorToInt(p.x/2),Mathf.FloorToInt(p.y/2));
                            if(!placed.Add(slot)) continue;
                            var tile=new Vector2Int(Mathf.FloorToInt(p.x/48),Mathf.FloorToInt(p.y/48));
                            if(!groups.TryGetValue(tile,out var mesh)) groups.Add(tile,mesh=new MB());
                            float y=sampleAt(gnd,p.x,p.y);
                            mesh.At(p.x,y+.64f,p.y).Tint(Hex(0xf56e1d).linear).Cyl(.025f,.027f,1.28f,6);
                            mesh.At(p.x,y+1.11f,p.y).Tint(Hex(0xf6f7eb).linear).Cyl(.028f,.028f,.135f,6);
                            SnowStakeCount++;
                        }
                    toNext-=length;
                }
            }
            var material=Mats.Std(0xffffff,.78f,vcol:true);
            foreach(var tile in groups.Values) MB.Obj(tile.Mesh("Snow stakes"),material,world,"Snow stakes",false);
        }

        readonly List<(Renderer renderer,int slot,Color outside)> loaderGlass = new();
        readonly MaterialPropertyBlock glassProps = new();
        bool loaderGlassClear;
        void BindLoaderGlass()
        {
            foreach(var r in loader.g.GetComponentsInChildren<Renderer>(true))
            {
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++)
                    if(mats[i] && mats[i].name.ToLowerInvariant().Contains("glass") && mats[i].HasProperty("_BaseColor"))
                        loaderGlass.Add((r,i,mats[i].GetColor("_BaseColor")));
            }
        }
        void UpdateLoaderGlass(bool clear)
        {
            if(clear==loaderGlassClear) return;
            loaderGlassClear=clear;
            foreach(var (r,slot,outside) in loaderGlass)
            {
                r.GetPropertyBlock(glassProps,slot);
                glassProps.SetColor("_BaseColor",clear?new Color(.63f,.75f,.82f,.042f):outside);
                r.SetPropertyBlock(glassProps,slot);
            }
        }
        internal bool LoaderCabGlassClear => loaderGlassClear && loaderGlass.Count>0;
    }
}
