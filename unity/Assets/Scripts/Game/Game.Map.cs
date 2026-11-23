using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // The map: the terrain's own colours seen from above, redrawn now and then, with markers for the machines,
    // the customers' trucks and the cutting areas. A small one in the corner; P opens it large.
    public partial class Game
    {
        Texture2D mapTex; Color32[] mapPix; int[] mapColumns; float mapT = -99; const int MAPN = 768;
        public struct Marker { public float x, z, yaw, size; public Color col; public bool arrow; public string label; }
        public readonly List<Marker> markers = new List<Marker>();

        public Texture2D MapTexture()
        {
            if(!mapTex)
            {
                mapTex=new Texture2D(MAPN,MAPN,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                mapPix=new Color32[MAPN*MAPN];mapColumns=new int[MAPN];
                for(int p=0;p<MAPN;p++)
                {
                    float x=-HALF+(p+.5f)/MAPN*SIZE;
                    mapColumns[p]=clamp(Mathf.RoundToInt((x+HALF)/CS),0,N);
                }
            }
            if (time - mapT > 3)
            {
                long probe=FrameProbe.Begin();
                mapT = time;
                // +x right and +z down. Reuse the colour and grid coordinates
                // instead of repeating three gamma conversions per map pixel.
                for(int py=0;py<MAPN;py++)
                {
                    int row=mapColumns[py]*ROW,dst=(MAPN-1-py)*MAPN;
                    for(int px=0;px<MAPN;px++)mapPix[dst+px]=mapGround[row+mapColumns[px]];
                }
                if (FOREST) foreach (var kv in ftGrid) foreach (var t in kv.Value) if (ft.alive[t] != 0)
                        {
                            int px = Mathf.FloorToInt((ft.x[t] + HALF) / SIZE * MAPN), py = Mathf.FloorToInt((ft.z[t] + HALF) / SIZE * MAPN);
                            if (px >= 0 && py >= 0 && px < MAPN && py < MAPN) mapPix[(MAPN - 1 - py) * MAPN + px] = new Color32(0x2a, 0x4a, 0x2a, 255);
                        }
                mapTex.SetPixels32(mapPix); mapTex.Apply(false);
                FrameProbe.End(FrameProbe.Slot.Minimap,probe);
            }
            return mapTex;
        }
        // where a world point falls on the map, 0..1 from the top left
        public Vector2 MapUV(float x, float z) => new Vector2((x + HALF) / SIZE, (z + HALF) / SIZE);

        internal bool CheckTownMapAndTablet()
        {
            if(!VILLAGE || !CoworkerBody)return false;
            var color=Hex(0x54d4e9);
            bool MarkerTracks()
            {
                UpdateMarkers();var m=markers.Find(q=>q.col==color);
                return m.arrow && Vector2.Distance(MapUV(m.x,m.z),MapUV(coworker.x,coworker.z))<.00001f;
            }
            var texture=MapTexture();
            bool map=texture.width==768 && texture.height==768 && texture.filterMode==FilterMode.Bilinear && MarkerTracks();
            for(int i=0;i<140;i++)UpdateCoworker(.05f);
            map &= coworkerDistance>10 && MarkerTracks() && texture==MapTexture();
            bool forecast=true;
            for(int pass=1;pass<=8;pass++)
            {
                shift.n=pass;shift.snowRate=.01f;var f=SnowForecast(pass);
                shift.clock=f.start-1;forecast &= !ActiveSnowfall;
                shift.clock=f.start+1;forecast &= ActiveSnowfall==(f.intensity>0);
                shift.clock=f.end;forecast &= !ActiveSnowfall;
            }
            OpenTablet();UpdateTabletAppearance();
            bool tablet=playerTablet && tabletScreen && tabletTexture;
            TabletWeather();UpdateTabletAppearance();tablet &= tabletRendered.StartsWith("Väder");
            Hud.I.Default();UpdateTabletAppearance();tablet &= tabletRendered.StartsWith("Kvarnby");
            Hud.I.ClosePanel(TabletPanel);UpdateTabletAppearance();tablet &= !playerTablet.gameObject.activeSelf;
            walking=true;OpenTablet();UpdateTabletAppearance();tablet &= playerTablet.gameObject.activeSelf;
            Hud.I.ClosePanel(TabletPanel);walking=false;
            Debug.Log($"TEST town map: raster {texture.width}, current marker {map}; two forecast cycles {forecast}; live tablet and navigation {tablet}");
            return map && forecast && tablet;
        }

        void UpdateMarkers()
        {
            markers.Clear();
            if(VILLAGE && drivewayJob==1) markers.Add(new Marker{x=drivewayEnd.x,z=drivewayEnd.y,col=Hex(0xed72b1),size=10,label=drivewayAddress});
            var me = Me();
            if (RURAL) foreach (var J in rur.jobs) markers.Add(new Marker { x = J.x, z = J.z, col = Hex(0xff7a1a), size = 9, label = J.road });
            if (PIT) foreach (var V in fleet) markers.Add(new Marker { x = V.x, z = V.z, col = Hex(0xffd04a), size = 7 });
            if (FOREST)
            {
                foreach (var T in fst.trakts) markers.Add(new Marker { x = T.x, z = T.z, col = Hex(0xff7a1a), size = 10, label = T.name });
                foreach (var M in new[] { harv, fwd }) if (M != FMc) markers.Add(new Marker { x = M.x, z = M.z, col = M == harv ? Hex(0xd9a520) : Hex(0x3f6b3a), size = 8 });
            }
            if(parkedLoader!=null)markers.Add(new Marker{x=parkedLoader.x,z=parkedLoader.z,col=Hex(0xd9a21b),size=7,label=parkedLoader.volvo?"Volvo L70H":"Hjullastare"});
            if (active != "loader") markers.Add(new Marker { x = loader.x, z = loader.z, col = Hex(0xd9a21b), size = 7 });
            if (active != "exc" && exc != null) markers.Add(new Marker { x = exc.x, z = exc.z, col = Hex(0xb8860f), size = 7 });
            if(CoworkerBody) markers.Add(new Marker { x=CoworkerBody.position.x,z=CoworkerBody.position.z, yaw=coworker.yaw, col=Hex(0x54d4e9), size=10, arrow=true });
            markers.Add(new Marker { x = me.x, z = me.z, yaw = me.yaw, col = Hex(0xff8a2a), size = 14, arrow = true });
        }
    }
}
