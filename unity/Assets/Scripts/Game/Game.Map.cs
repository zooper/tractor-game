using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // The map: the terrain's own colours seen from above, redrawn now and then, with markers for the machines,
    // the customers' trucks and the cutting areas. A small one in the corner; P opens it large.
    public partial class Game
    {
        Texture2D mapTex; Color32[] mapPix; float mapT = -99; const int MAPN = 256;
        public struct Marker { public float x, z, yaw, size; public Color col; public bool arrow; public string label; }
        public readonly List<Marker> markers = new List<Marker>();

        public Texture2D MapTexture()
        {
            if (!mapTex) { mapTex = new Texture2D(MAPN, MAPN, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; mapPix = new Color32[MAPN * MAPN]; }
            if (time - mapT > 3)
            {
                mapT = time;
                for (int py = 0; py < MAPN; py++) for (int px = 0; px < MAPN; px++)
                    {
                        // as the web version's map: +x to the right, +z down (py counts rows from the top)
                        float x = -HALF + (px + 0.5f) / MAPN * SIZE, z = -HALF + (py + 0.5f) / MAPN * SIZE;
                        int i = clamp(Mathf.RoundToInt((x + HALF) / CS), 0, N), j = clamp(Mathf.RoundToInt((z + HALF) / CS), 0, N), k = j * ROW + i;
                        var c = tcol[k].gamma;
                        mapPix[(MAPN - 1 - py) * MAPN + px] = c;
                    }
                if (FOREST) foreach (var kv in ftGrid) foreach (var t in kv.Value) if (ft.alive[t] != 0)
                        {
                            int px = Mathf.FloorToInt((ft.x[t] + HALF) / SIZE * MAPN), py = Mathf.FloorToInt((ft.z[t] + HALF) / SIZE * MAPN);
                            if (px >= 0 && py >= 0 && px < MAPN && py < MAPN) mapPix[(MAPN - 1 - py) * MAPN + px] = new Color32(0x2a, 0x4a, 0x2a, 255);
                        }
                mapTex.SetPixels32(mapPix); mapTex.Apply(false);
            }
            return mapTex;
        }
        // where a world point falls on the map, 0..1 from the top left
        public Vector2 MapUV(float x, float z) => new Vector2((x + HALF) / SIZE, (z + HALF) / SIZE);

        void UpdateMarkers()
        {
            markers.Clear();
            var me = Me();
            if (RURAL) foreach (var J in rur.jobs) markers.Add(new Marker { x = J.x, z = J.z, col = Hex(0xff7a1a), size = 9, label = J.road });
            if (PIT) foreach (var V in fleet) markers.Add(new Marker { x = V.x, z = V.z, col = Hex(0xffd04a), size = 7 });
            if (FOREST)
            {
                foreach (var T in fst.trakts) markers.Add(new Marker { x = T.x, z = T.z, col = Hex(0xff7a1a), size = 10, label = T.name });
                foreach (var M in new[] { harv, fwd }) if (M != FMc) markers.Add(new Marker { x = M.x, z = M.z, col = M == harv ? Hex(0xd9a520) : Hex(0x3f6b3a), size = 8 });
            }
            if (active != "loader") markers.Add(new Marker { x = loader.x, z = loader.z, col = Hex(0xd9a21b), size = 7 });
            if (active != "exc" && exc != null) markers.Add(new Marker { x = exc.x, z = exc.z, col = Hex(0xb8860f), size = 7 });
            markers.Add(new Marker { x = me.x, z = me.z, yaw = me.yaw, col = Hex(0xff8a2a), size = 14, arrow = true });
        }
    }
}
