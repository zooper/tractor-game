using System.Linq;
using System.Collections.Generic;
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
            c.loaderModel=loader.falken!=null?FalkenLoaderId:HasVolvoLoader?VolvoLoaderId:null;
            c.shelteredSnowVersion=SNOW?1:0;
            StoreLoaderFleet(c);StoreWorldClock(c);
            SaveRink(c);
            StoreSaltService(c);
            c.climate=new List<CabClimate>(climate.Values).ToArray();
            SaveFuel(c);
            c.drivewayJob=drivewayJob;
            c.workLightsOff = machineLights.Where(e => !e.Value.work).Select(e => e.Key).ToArray();
            c.beaconsOff = machineLights.Where(e => !e.Value.beacon).Select(e => e.Key).ToArray();
            if (exc != null) { c.ex = exc.x; c.ez = exc.z; c.eyaw = exc.yaw; c.esw = exc.sw; c.ebA = exc.bA; c.esR = exc.sR; c.ebR = exc.bR; c.eload = exc.load; c.emix = exc.mix; }
            if (SNOW && blower != null)
            {
                StoreDrySnow(c);
                c.blower = SaveBlower(); c.loaderSnowTool = L.tool;
                c.snowShiftNumber=shift.n; c.snowShiftClock=shift.clock;
                c.hasShiftState=true;c.shiftStarted=shift.started;c.shiftOver=shift.over;
                c.shiftSnowRate=shift.snowRate;c.shiftEarned=shift.earned;c.savedClockRate=ClockSpeed;
                if (coworker != null)
                {
                    c.coworkerDistance = coworkerDistance; c.coworkerWork=coworkerWork;
                    c.coworkerPlanVersion=CoworkerPlanVersion;
                    c.coworkerServiced=new List<int>(servicedCoworkerCells).ToArray();
                    c.coworkerSnow = (float[])coworkerBlade.snow.Clone();
                    c.coworkerBladeDirection = coworkerBlade.direction;
                }
                c.loaderChuteAngle = loaderChuteAngle; c.loaderBlowerBuffer = loaderBlowerBuffer;
                c.bladeSnow = (float[])bladeSnow.Clone(); c.bladeDirection = bladeDirection; c.bladeAngle = plowAng; c.hasBladeAngle = true;
                foreach(var p in parts)if(p.loaderOwner==null||p.loaderOwner==L)
                {
                    if(p.snowMachine==3)c.loaderBlowerBuffer+=p.vol;
                    else if(p.snowMachine==2)c.lload+=p.vol;
                }
            }
            if (PIT)
            {
                c.pit = pit; c.plantLoad = PLANTS.Select(p => p.load).ToArray(); c.plantMix = PLANTS.Select(p => p.mix).ToArray();
                foreach (var it in pitItems) if (it.state == "ground") { var s = it.t.localScale; c.items.Add(new ItemSave { kind = it.kind, x = it.x, z = it.z, y = it.t.position.y, sx = s.x, sy = s.y, sz = s.z, yaw = it.t.eulerAngles.y * Mathf.Deg2Rad }); }
                foreach (var kv in tools) if (kv.Value.parked.HasValue) c.tools.Add(new ToolSave { key = kv.Key, x = kv.Value.parked.Value.x, z = kv.Value.parked.Value.y, yaw = kv.Value.parked.Value.z });
            }
            if (RURAL) c.rur = new RurSave { day = rur.day, nextId = rur.nextId, doneAll = rur.doneAll, seasonSeen = rur.seasonSeen, earned = rur.earned, choose = rur.choose, wx = rur.wx, wet = rur.wet,
                jobs = rur.jobs.Select(J => new JobSave { id = J.id, holes = J.holes, day = J.day, kind = J.kind, road = J.road, state = J.state, len = J.len, x = J.x, z = J.z, ux = J.ux, uz = J.uz, hw = J.hw, openWork = J.openWork, d0 = J.d0, prog = J.prog, pay = J.pay, c0 = J.conesOut[0], c1 = J.conesOut[1] }).ToList() };
            if (FOREST)
            {
                c.fAlive = ft.alive; c.fMark = ft.mark; c.fNextId = fst.nextId; c.fFelled = fst.felled; c.fEarned = fst.earned; c.fDelivered = fst.delivered; c.trakts = fst.trakts;
                foreach (var lg in FLOGS) c.logs.Add(new LogSave { x = lg.x, z = lg.z, y = lg.y, yaw = lg.yaw, len = lg.len, dia = lg.dia, kind = lg.kind, trakt = lg.trakt, state = lg.state == 1 ? 0 : lg.state, ax = lg.ax ?? float.NaN, az = lg.az ?? float.NaN, pyaw = lg.pyaw ?? float.NaN });
                c.bunk = fwd.load.Select(q => q.i).ToArray(); c.piles = FPILES.Select(P => P.n).ToArray();
                c.harvS = new[] { harv.x, harv.z, harv.yaw, harv.phi }; c.fwdS = new[] { fwd.x, fwd.z, fwd.yaw, fwd.phi };
            }
            return c;
        }
        [System.Serializable] public class RurSave { public int day, nextId, doneAll, seasonSeen; public float earned, wet; public bool choose; public string wx; public System.Collections.Generic.List<JobSave> jobs; }
        void RestoreRural(SaveCore c)
        {
            var d = c.rur; rur.day = d.day; rur.nextId = d.nextId; rur.doneAll = d.doneAll; rur.seasonSeen = d.seasonSeen; rur.earned = d.earned; rur.wx = d.wx ?? "cloudy"; rur.wet = d.wet; rur.choose = true;
            foreach (var s in d.jobs)
            {
                var J = new Job { id = s.id, holes = s.holes, day = s.day, kind = s.kind, road = s.road, state = s.state, len = s.len, x = s.x, z = s.z, ux = s.ux, uz = s.uz, hw = s.hw, openWork = s.openWork, d0 = s.d0, prog = s.prog, pay = s.pay };
                J.cells = jobCells(J); rur.jobs.Add(J); jobVisuals(J);
                if (s.c0) { J.conesOut[0] = true; placeCones(J, 0); } if (s.c1) { J.conesOut[1] = true; placeCones(J, 1); }
            }
            rebuildJobMask(); applySeason();
        }
        void RestoreForest(SaveCore c)
        {
            if (c.fAlive == null || c.fAlive.Length != ft.n) return;
            for (int i = 0; i < ft.n; i++) { ft.mark[i] = c.fMark[i]; if (c.fAlive[i] == 0 && ft.alive[i] != 0) { ft.alive[i] = 0; SetTree(i); addStump(i); } }
            fst.trakts = c.trakts ?? new System.Collections.Generic.List<Trakt>(); fst.nextId = c.fNextId; fst.felled = c.fFelled; fst.earned = c.fEarned; if (c.fDelivered != null) fst.delivered = c.fDelivered;
            FLOGS.Clear();
            foreach (var s in c.logs)
            {
                var L = newLog(s.x, s.z, s.yaw, s.len, s.dia, s.kind, s.trakt); if (L == null) break;
                L.y = s.y; L.state = s.state; if (!float.IsNaN(s.ax)) { L.ax = s.ax; L.az = s.az; L.pyaw = s.pyaw; }
                placeGroundLog(L);
            }
            if (c.piles != null) for (int p = 0; p < FPILES.Length && p < c.piles.Length; p++) FPILES[p].n = 0;
            foreach (var L in FLOGS) if (L.state == 3) L.m = pileMatrix(FPILES[L.kind], FPILES[L.kind].n++, L);
            fwd.load.Clear(); if (c.bunk != null) foreach (var i in c.bunk) if (i < FLOGS.Count) { FLOGS[i].state = 2; fwd.load.Add(FLOGS[i]); }
            void Pos(FM M, float[] a) { if (a == null) return; M.x = a[0]; M.z = a[1]; M.yaw = a[2]; M.phi = a[3]; M.y = heightAt(M.x, M.z); }
            Pos(harv, c.harvS); Pos(fwd, c.fwdS);
            refreshRings();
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
            if (FOREST) RestoreForest(c);
            if (SNOW)
            {
                RestoreDrySnow(c);
                if (c.blower != null) RestoreBlower(c.blower);
                if (c.snowShiftNumber>0) { shift.n=c.snowShiftNumber; shift.clock=c.snowShiftClock; }
                if(c.hasShiftState)
                {
                    shift.started=c.shiftStarted;shift.over=c.shiftOver;
                    shift.snowRate=Mathf.Max(0,c.shiftSnowRate);shift.earned=c.shiftEarned;
                    if(System.Array.IndexOf(ClockRates,c.savedClockRate)>=0)ClockSpeed=c.savedClockRate;
                }
                RestoreCoworker(c);
                RestoreRink(c);
                RestoreSaltService(c);
                drivewayJob=c.drivewayJob;
                System.Array.Clear(L.mix,0,L.mix.Length); // Old snow saves used the default gravel slot.
                if (c.loaderSnowTool != null)
                {
                    loaderChuteAngle = c.loaderChuteAngle; loaderBlowerBuffer = c.loaderBlowerBuffer;
                    if (c.hasBladeAngle) plowAng = c.bladeAngle;
                    SetSnowTool(c.loaderSnowTool);
                    if (c.bladeSnow?.Length == bladeSnow.Length && IsPlow(L.tool))
                    { System.Array.Copy(c.bladeSnow,bladeSnow,bladeSnow.Length); bladeDirection=c.bladeDirection; }
                }
                else if (L.load > .001f) SetSnowTool("bucket");
            }
            if (c.workLightsOff != null) foreach (var key in c.workLightsOff)
                if (machineLights.TryGetValue(key, out var rig)) { rig.work = false; rig.refresh = true; }
            if (c.beaconsOff != null) foreach (var key in c.beaconsOff)
                if (machineLights.TryGetValue(key, out var rig)) rig.beacon = false;
            if(c.climate!=null) foreach(var state in c.climate) if(state!=null && state.key!=null) climate[state.key]=state;
            RestoreFuel(c);
            LoadWorldClock(c);RestoreClockView(c.timeIdx);
            if (!string.IsNullOrEmpty(c.active) && (c.active != "harv" && c.active != "fwd" || FOREST)) active = c.active;
            PoseLoader();
        }
    }
}
