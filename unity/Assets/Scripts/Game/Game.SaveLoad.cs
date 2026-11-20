using System.Linq;
using UnityEngine;

namespace Backlot
{
    // What a save holds for this map (stateCore in the web version), and putting it back.
    public partial class Game
    {
        public SaveCore MakeCore()
        {
            var L = loader;
            var c = new SaveCore { scn = SCN, N = N, timeIdx = timeIdx, moved = moved, lx = L.x, lz = L.z, ly = L.y, ltF = L.tF, ltR = L.tR, lphi = L.phi, la = L.a, lb = L.b, lload = L.load, lmix = L.mix, toolKey = toolKey, active = active,
                gears = new System.Collections.Generic.Dictionary<string, int>(gearOf) };
            if (exc != null) { c.ex = exc.x; c.ez = exc.z; c.eyaw = exc.yaw; c.esw = exc.sw; c.ebA = exc.bA; c.esR = exc.sR; c.ebR = exc.bR; c.eload = exc.load; c.emix = exc.mix; }
            if (PIT)
            {
                c.pit = pit; c.plantLoad = PLANTS.Select(p => p.load).ToArray(); c.plantMix = PLANTS.Select(p => p.mix).ToArray();
                foreach (var it in pitItems) if (it.state == "ground") { var s = it.t.localScale; c.items.Add(new ItemSave { kind = it.kind, x = it.x, z = it.z, y = it.t.position.y, sx = s.x, sy = s.y, sz = s.z, yaw = it.t.eulerAngles.y * Mathf.Deg2Rad }); }
                foreach (var kv in tools) if (kv.Value.parked.HasValue) c.tools.Add(new ToolSave { key = kv.Key, x = kv.Value.parked.Value.x, z = kv.Value.parked.Value.y, yaw = kv.Value.parked.Value.z });
            }
            return c;
        }

        // the ground comes back before anything is built on it; the rest after
        void RestoreGround(Save.Loaded S) { System.Array.Copy(S.h, h, NV); System.Array.Copy(S.hMin, hMin, NV); System.Array.Copy(S.mat, mat, NV); System.Array.Copy(S.dist, dist, NV); }
        void RestoreState(Save.Loaded S)
        {
            var c = S.core; var L = loader;
            L.x = c.lx; L.z = c.lz; L.y = c.ly; L.tF = c.ltF; L.tR = c.ltR; L.phi = c.lphi; L.yaw = c.ltF; L.a = c.la; L.b = c.lb; L.load = c.lload; if (c.lmix != null && c.lmix.Length == L.mix.Length) L.mix = c.lmix;
            moved = c.moved; if (c.gears != null) foreach (var kv in c.gears) gearOf[kv.Key] = kv.Value;
            if (exc != null) { exc.x = c.ex; exc.z = c.ez; exc.yaw = c.eyaw; exc.sw = c.esw; exc.bA = c.ebA; exc.sR = c.esR; exc.bR = c.ebR; exc.load = c.eload; if (c.emix != null && c.emix.Length == exc.mix.Length) exc.mix = c.emix; exc.y = heightAt(exc.x, exc.z); setExcPose(); }
            if (PIT && c.pit != null)
            {
                pit = c.pit; pit.choose = true; pit.summaryShown = false;
                if (c.plantLoad != null) for (int i = 0; i < PLANTS.Length && i < c.plantLoad.Length; i++) { PLANTS[i].load = c.plantLoad[i]; if (c.plantMix != null && i < c.plantMix.Length) PLANTS[i].mix = c.plantMix[i]; }
                foreach (var it in pitItems.ToArray()) { Destroy(it.t.gameObject); pitItems.Remove(it); }
                foreach (var s in c.items)
                {
                    var it = s.kind == "bag" ? addBag(s.x, s.z) : addBoulder(s.x, s.z, s.sy);
                    it.t.position = new Vector3(s.x, s.y, s.z); it.t.rotation = U.Yaw(s.yaw); if (s.kind != "bag") it.t.localScale = new Vector3(s.sx, s.sy, s.sz);
                }
                if (!string.IsNullOrEmpty(c.toolKey) && tools.ContainsKey(c.toolKey) && c.toolKey != toolKey) couple(c.toolKey);
                foreach (var t in c.tools) if (tools.ContainsKey(t.key) && t.key != toolKey) parkTool(t.key, t.x, t.z, t.yaw);
            }
            ApplyTime(c.timeIdx);
            if (c.active == "exc" && exc != null) active = "exc";
            PoseLoader();
        }
    }
}
