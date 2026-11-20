using System.Collections;
using System.IO;
using UnityEngine;

namespace Backlot
{
    // Scripted runs for checking a build from the command line (the Playwright tests of the web version):
    //   BacklotLoader.app/Contents/MacOS/BacklotLoader -autotest dig -shots /tmp/u -logFile /tmp/u/log.txt
    // Each test drives the game through Inp.Override, takes screenshots and logs numbers, then quits.
    public class AutoTest : MonoBehaviour
    {
        string dir;
        public void Run(string name) { dir = Boot.Arg("-shots", "/tmp/backlot"); Directory.CreateDirectory(dir); StartCoroutine(Main(name)); }

        IEnumerator Shot(string n) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(Path.Combine(dir, n + ".png")); yield return null; Debug.Log($"TEST shot {n}"); }
        IEnumerator Hold(Inp i, float secs) { Inp.Override = i; float t = 0; while (t < secs) { t += Time.deltaTime; yield return null; } Inp.Override = null; }
        static void Log(string s) => Debug.Log("TEST " + s);

        IEnumerator Main(string name)
        {
            float t0 = Time.realtimeSinceStartup;
            while (!Game.I || !Game.I.ready) { if (Time.realtimeSinceStartup - t0 > 120) { Log("FAIL: never ready"); Application.Quit(1); yield break; } yield return null; }
            var G = Game.I;
            Log($"ready in {Time.realtimeSinceStartup - t0:F1} s");
            yield return new WaitForSeconds(1.5f);
            yield return Shot("start");
            if (name == "loader-gauges")
            {
                if (!G.VILLAGE) { Log("FAIL: requires Kvarnby"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0; G.camMode="cab";
                var L=G.loader;
                L.x=122; L.z=139.25f; L.y=L.v=L.vy=L.phi=L.pitch=L.rollF=L.rollR=0;
                L.tF=L.tR=L.yaw=-Mathf.PI/2; L.a=-.63f;
                G.SetSnowTool("plow");
                for(int j=0;j<=G.N;j++) for(int i=0;i<=G.N;i++)
                {
                    float x=G.wx(i),z=G.wz(j);
                    if(x<94 || x>132 || Mathf.Abs(z-L.z)>7) continue;
                    int k=G.idx(i,j); if(G.kind[k]>=7) continue;
                    G.gnd[k]=G.hMin[k]=0; G.h[k]=x<108?.66f:0;
                    G.dirtyCell(k);
                }
                yield return Hold(new Inp{down=1},.6f);
                yield return new WaitForSeconds(.8f);
                float idle=L.engineRpm;
                Inp.Override=new Inp{fwd=1,down=1};
                float free=0, loaded=0, effort=0;
                for(float t=0;t<7;t+=Time.deltaTime)
                {
                    yield return null;
                    if(L.x>113 && L.x<117) free=Mathf.Max(free,L.engineRpm);
                    if(L.engineEffort>effort) { effort=L.engineEffort; loaded=L.engineRpm; }
                }
                var mix=Sfx.Output.LastMix;
                Inp.Override=null;
                Log($"gauges: idle {idle:F0}, free {free:F0}, plowing {loaded:F0} rpm, effort {effort:F2}, instruments {G.LoaderGaugesLive}");
                if(idle>750 || free<1500 || loaded>free-100 || effort<.4f || !G.LoaderGaugesLive || Mathf.Abs(mix.rpm-L.engineRpm)>.01f)
                { Log("FAIL: loader load or gauges"); Application.Quit(1); yield break; }
                yield return Shot("loader_gauges");
            }
            if (name == "cab-switches")
            {
                Hud.I.Default(); G.camMode="cab";
                var machines=G.SNOW ? new[] {"loader","blower","salt"} : G.FOREST ? new[] {"loader","exc","harv","fwd"} : G.RURAL ? new[] {"loader","exc","lorry"} : new[] {"loader","exc"};
                foreach (string machine in machines)
                {
                    G.active=machine;
                    yield return new WaitForSeconds(.3f);
                    bool ok=G.TestCabRadio();
                    if(machine=="loader") ok &= G.LoaderCabGlassClear;
                    else
                    {
                        var p=G.DashboardScreenPoint;
                        ok &= G.DashboardLive && p.z>0 && p.x>0 && p.x<Screen.width && p.y>0 && p.y<Screen.height;
                        string idle=G.DashboardReadout;
                        yield return Hold(new Inp { fwd=1 },.45f);
                        ok &= idle!=G.DashboardReadout;
                        Log($"dashboard {machine}: {idle} -> {G.DashboardReadout}, visible {p}");
                    }
                    if(G.SNOW) ok &= G.SnowStakeCount>0;
                    Log($"cab switches {machine}: {ok}, stakes {G.SnowStakeCount}");
                    yield return Shot($"dash_{machine}");
                    if(!ok) { Application.Quit(1); yield break; }
                }
            }
            if (name == "audio")
            {
                Hud.I.Default();
                var audio = Sfx.Output;
                var machines = G.SNOW ? new[] { "loader", "salt", "blower" } : G.FOREST ? new[] { "loader", "harv", "fwd", "exc" } : G.RURAL ? new[] { "loader", "lorry", "exc" } : new[] { "loader", "exc" };
                foreach (string machine in machines)
                {
                    G.active = machine;
                    G.camMode = "cab";
                    if (machine == "salt") { G.saltTruck.on = true; G.saltTruck.v = 1; }
                    if (machine == "blower") G.blower.on = true;
                    if (machine == "lorry") { G.lorry.spread = true; G.lorry.load = 2; G.lorry.v = 1; }
                    yield return Hold(new Inp { up = 1, fwd = 1 }, .55f);
                    var m = audio.LastMix;
                    bool tool = machine == "blower" ? m.auger > 0 : machine == "lorry" ? m.spreader > 0 : machine == "salt" ? m.spinner > 0 : m.hydraulic > 0;
                    Log($"audio {machine}: {m.motor}, tool {tool}, cab {m.cab:F0}, peak {audio.Peak:F3}, buffers {audio.RenderedBlocks}");
                    if (!tool || m.cab != 1 || audio.RenderedBlocks == 0 || !m.recorded || !Sfx.PlaysRecording(m.motor))
                    { Log("FAIL: audio mixing"); Application.Quit(1); yield break; }
                }
            }
            if (name == "dig" || name == "all")
            {
                var L = G.loader;
                // put the loader facing the naturgrus pile 9 m off, lower the bucket, drive in, curl up, lift, back off and dump
                var pile = Game.PIT_PILES[5];
                L.x = pile.x + 9; L.z = pile.z; L.tF = L.tR = L.yaw = -Mathf.PI / 2; L.phi = 0; L.y = G.heightAt(L.x, L.z);
                float x0 = L.x, z0 = L.z;
                yield return Hold(new Inp { down = 1 }, 1.4f);
                yield return Hold(new Inp { fwd = 1 }, 3.0f);
                Log($"drove {Vector2.Distance(new Vector2(x0, z0), new Vector2(L.x, L.z)):F1} m, v {L.v:F2}");
                yield return Hold(new Inp { fwd = 1 }, 1.5f);
                yield return Hold(new Inp { curl = 1 }, 1.2f);
                yield return Hold(new Inp { up = 1 }, 1.5f);
                Log($"bucket load {L.load:F2} m3 a {L.a:F2} b {L.b:F2}");
                yield return Shot("loaded");
                yield return Hold(new Inp { back = 1, left = 1 }, 2.5f);
                yield return Hold(new Inp { dump = 1 }, 1.6f);
                yield return new WaitForSeconds(1.5f);
                Log($"after dump load {L.load:F2}, moved {G.moved:F2} m3");
                yield return Shot("dumped");
                G.camMode = "cab"; yield return new WaitForSeconds(0.6f); yield return Shot("cab"); G.camMode = "chase";
                G.ApplyTime(2); yield return new WaitForSeconds(0.6f); yield return Shot("night"); G.ApplyTime(0);
                G.camOff = 2.2f; G.camPitch = 0.35f; G.camDist = 11; yield return new WaitForSeconds(1.5f); yield return Shot("side");
            }
            if (name == "fleet")
            {
                if (!G.PIT) { Log("FAIL: requires Grustaget"); Application.Quit(1); yield break; }
                Hud.I.Default();
                var L = G.loader;
                L.x = -8; L.z = 28; L.tF = L.tR = L.yaw = Mathf.PI; L.phi = 0;
                G.camOff = 1.15f; G.camDist = 12; G.camPitch = .35f;
                foreach (var (key, wheels) in new[] { ("tipper", 6), ("small", 4), ("big", 8), ("car", 2) })
                {
                    var truck = G.TestCustomerBody(key);
                    bool rigged = truck.wheels.Count == wheels && truck.wheels.TrueForAll(w => w.childCount > 0);
                    Log($"customer {key}: {truck.wheels.Count} rigged wheels, {truck.g.GetComponentsInChildren<MeshRenderer>().Length} renderers");
                    if (!rigged) { Log("FAIL: customer wheel rig"); Application.Quit(1); yield break; }
                    truck.SetCabColor(key == "car" ? 0x416782 : 0xBD7050);
                    truck.Pose(-10, G.heightAt(-10, 23), 23, .8f, 0, .2f, Color.gray);
                    yield return new WaitForSeconds(.75f);
                    yield return Shot($"vehicle_{key}");
                    truck.g.gameObject.SetActive(false);
                }
            }
            if (name == "pit" || name == "all")
            {
                // the morning: open the gate
                float w0 = Time.realtimeSinceStartup; while (!Hud.I.HasPanel("day") && Time.realtimeSinceStartup - w0 < 10) yield return null;
                yield return Shot("daychoice");
                Hud.I.Default(); Log($"gate open: choose {G.pit.choose} closed {G.pit.closed}");
                // the first customer: a gravel order (so the test can pour it)
                Game.Order O0 = null; for (int t = 0; t < 30 && (O0 == null || O0.item != null); t++) O0 = G.TestOrder();
                if (O0 != null) G.TestSpawn(O0);
                G.pit.spawnT = 0.5f; Time.timeScale = 4;
                w0 = Time.realtimeSinceStartup;
                Game.Veh V = null;
                while (Time.realtimeSinceStartup - w0 < 60) { V = G.fleet.Find(x => x.state == "parked"); if (V != null) break; yield return null; }
                Time.timeScale = 1;
                if (V == null) { Log("FAIL: no customer parked"); }
                else
                {
                    var O = V.order; Log($"parked: {O.cust} wants {(O.item ?? Game.MATS[O.m].shortName)} {(O.item != null ? O.count + " st" : O.t + " t")} with {O.v}");
                    G.camOff = 0.6f; G.camDist = 22; G.camPitch = 0.7f;
                    // stand the loader by the truck so the camera looks at it
                    G.loader.x = V.x - Mathf.Cos(V.yaw) * 6; G.loader.z = V.z + Mathf.Sin(V.yaw) * 6; G.loader.y = G.heightAt(G.loader.x, G.loader.z);
                    yield return new WaitForSeconds(1); yield return Shot("parked");
                    if (O.item == null)
                    {
                        // pour the ordered tonnes into the bed as clumps from above
                        float vol = O.t / Game.rhoOf(O.m); var B = V.body.bed; int n = 400;
                        for (int q = 0; q < n; q++) { float lx = (Random.value - 0.5f) * B.hw, lz = Mathf.Lerp(B.z0 + 0.3f, B.z1 - 0.3f, Random.value); float c = Mathf.Cos(V.yaw), s = Mathf.Sin(V.yaw);
                            G.parts.Add(new Game.Clump { p = new Vector3(V.x + lx * c + lz * s, B.floor + 2.5f + Random.value, V.z - lx * s + lz * c), v = Vector3.zero, vol = vol / n, m = O.m, r = 0 }); }
                        yield return new WaitForSeconds(1.0f); Log($"on the bed {V.load:F2} m3"); yield return Shot("loadedtruck");
                        float e0 = G.pit.earned; w0 = Time.realtimeSinceStartup;
                        while (V.state == "parked" && Time.realtimeSinceStartup - w0 < 10) yield return null;
                        Log($"state {V.state}, earned {G.pit.earned - e0} kr, served {G.pit.served}");
                    }
                }
                Hud.I.Panel("x", "x", null, null); Hud.I.ClosePanel("x");
            }
            if (name == "forest")
            {
                Log($"trees {G.ft.n}, trakts {string.Join(", ", G.fst.trakts.ConvertAll(t => t.type + ":" + t.total))}");
                yield return Shot("forest_start");
                // the harvester beside the nearest trees to the landing, facing them
                var H = G.harv; int best = -1; float bd = 1e9f;
                for (int i = 0; i < G.ft.n; i++) if (G.ft.alive[i] != 0) { float d = Vector2.Distance(new Vector2(G.ft.x[i], G.ft.z[i]), new Vector2(40, 104)); if (d < bd) { bd = d; best = i; } }
                float yaw = Mathf.Atan2(G.ft.x[best] - 40, G.ft.z[best] - 104); H.x = G.ft.x[best] - Mathf.Sin(yaw) * 8; H.z = G.ft.z[best] - Mathf.Cos(yaw) * 8; H.yaw = yaw; H.phi = 0; H.y = G.heightAt(H.x, H.z);
                G.camOff = 1.9f; G.camPitch = 0.35f; G.camDist = 16;
                for (int k = 0; k < 4; k++) { G.TestPress("harv"); for (float t = 0; t < 9 && H.task != null; t += Time.deltaTime) { if (k == 0 && t > 3.0f && t < 3.05f) yield return Shot("felling"); yield return null; } }
                int nt = G.FLOGS.FindAll(L => L.kind == 0).Count, p0 = G.FLOGS.Count - nt;
                Log($"felled {G.fst.felled}, logs {G.FLOGS.Count} ({nt} timber, {p0} pulp)");
                yield return Shot("piles");
                // the forwarder next to the logs
                G.active = "fwd"; var F = G.fwd; var L0 = G.FLOGS[0]; F.yaw = L0.yaw + Mathf.PI / 2; F.phi = 0; F.x = L0.x - Mathf.Sin(F.yaw) * 5; F.z = L0.z - Mathf.Cos(F.yaw) * 5; F.y = G.heightAt(F.x, F.z);
                for (int k = 0; k < 3; k++) { G.TestPress("fwd"); yield return null; Log($"press {k}: task {(F.task != null ? F.task.phase : "none")} bundle {(F.task?.bundle?.Count ?? 0)}"); string ph = ""; for (float t = 0; t < 20 && F.task != null; t += Time.deltaTime) { if (F.task.phase != ph) { ph = F.task.phase; Log($"  {t:F1}s {ph} slew {F.crane.slew:F2}/{F.crane.tSlew:F2} reach {F.crane.reach:F1}/{F.crane.tReach:F1} hy {F.crane.hy:F1}/{F.crane.tHy:F1}"); } yield return null; } Log($"  load {F.load.Count}"); }
                Log($"forwarder load {F.load.Count} logs, {G.FLOGS.FindAll(L => L.state == 0).Count} on the ground");
                yield return Shot("forwarder");
            }
            if (name == "rural")
            {
                yield return Shot("rural_morning");
                Hud.I.Default();
                Log($"day {G.rur.day}, jobs {G.rur.jobs.Count}: {string.Join("; ", G.rur.jobs.ConvertAll(j => $"{j.kind} {j.road} {j.pay} kr, defect {j.d0:F2}"))}");
                var J = G.rur.jobs.Count > 0 ? G.rur.jobs[0] : null;
                if (J != null)
                {
                    var L = G.loader;
                    for (int c = 0; c < 2; c++)
                    {
                        var s = Game.TestConeSpot(J, c); L.tF = L.tR = L.yaw = Mathf.Atan2(J.ux, J.uz); L.x = s.x - Mathf.Sin(L.yaw) * 2; L.z = s.y - Mathf.Cos(L.yaw) * 2; L.y = G.heightAt(L.x, L.z);
                        G.TestCone(); yield return null;
                    }
                    G.camOff = 0.4f; G.camDist = 18; G.camPitch = 0.6f; yield return new WaitForSeconds(1); yield return Shot("rural_cones");
                    foreach (var k in J.cells) { if (G.h[k] < G.orig[k]) G.h[k] = G.orig[k]; G.dirtyCell(k); } // the repair, done by hand here
                    yield return new WaitForSeconds(1.2f);
                    Log($"job state {J.state}, progress {J.prog:F2}");
                    float e0 = G.rur.earned;
                    for (int c = 0; c < 2; c++) { var s = Game.TestConeSpot(J, c); L.x = s.x - Mathf.Sin(L.yaw) * 2; L.z = s.y - Mathf.Cos(L.yaw) * 2; G.TestCone(); yield return null; }
                    Log($"earned {G.rur.earned - e0} kr, jobs left {G.rur.jobs.Count}");
                }
                G.camOff = 2.4f; G.camDist = 26; G.camPitch = 0.5f; G.loader.x = 50; G.loader.z = -20; yield return new WaitForSeconds(1.2f); yield return Shot("rural_hall");
                // the lorry: load it, spread along a job and see it fill
                var R0 = G.rur.jobs.Find(j => j.kind == "ruts") ?? (G.rur.jobs.Count > 0 ? G.rur.jobs[0] : null);
                if (R0 != null)
                {
                    var Lo = G.lorry; G.active = "lorry"; Lo.load = 6; Lo.mix[Game.GRAVEL] = 6; Lo.spread = true;
                    Lo.yaw = Mathf.Atan2(R0.ux, R0.uz); Lo.x = R0.x - R0.ux * (R0.len / 2 + 9); Lo.z = R0.z - R0.uz * (R0.len / 2 + 9); Lo.y = G.heightAt(Lo.x, Lo.z);
                    float p0 = R0.prog; yield return Hold(new Inp { fwd = 0.5f }, 7); yield return new WaitForSeconds(0.6f);
                    Log($"lorry spread over {R0.kind} {R0.road}: progress {p0:F2} -> {R0.prog:F2}, load left {Lo.load:F2}");
                    yield return Shot("lorry");
                }
            }
            if (name == "snow")
            {
                yield return Shot("snow_start"); Hud.I.Default();
                float c0 = G.streetsCleared(); var L = G.loader;
                yield return Hold(new Inp { down = 1 }, 1.0f);
                yield return Hold(new Inp { fwd = 1 }, 6f);
                G.TestClearedReset(); float c1 = G.streetsCleared();
                Log($"plowed: cleared {c0:P1} -> {c1:P1}, loader at {L.x:F0},{L.z:F0} v {L.v:F1}, rest {G.TestPlowRest()}");
                G.camOff = 2.3f; G.camPitch = 0.45f; G.camDist = 14; yield return new WaitForSeconds(1); yield return Shot("snow_plowed");
                G.camOff = 0.5f; G.camPitch = 1.0f; G.camDist = 60; yield return new WaitForSeconds(1.5f); yield return Shot("snow_city");
                // the salt truck down the plowed strip
                var S = G.saltTruck; G.active = "salt"; S.on = true; S.x = L.x - Mathf.Sin(L.yaw) * 30; S.z = L.z - Mathf.Cos(L.yaw) * 30; S.yaw = L.yaw; S.y = G.heightAt(S.x, S.z);
                yield return Hold(new Inp { fwd = 1 }, 5); G.camOff = 2.3f; G.camPitch = 0.45f; G.camDist = 16; yield return new WaitForSeconds(2);
                Log($"salt truck: load {S.load:F2} t, cleared {G.streetsCleared():P1}"); yield return Shot("salt");
            }
            if (name == "snow-support")
            {
                if (!G.SNOW) { Log("FAIL: requires a snow map"); Application.Quit(1); yield break; }
                var L = G.loader;
                Hud.I.Default(); G.shift.started = true; G.shift.snowRate = 0;
                float PeakRoll() => Mathf.Max(Mathf.Abs(L.rollF), Mathf.Abs(L.rollR)) * Mathf.Rad2Deg;
                float x0 = L.x, z0 = L.z;
                // Flat pavement with one side cleared and 65 cm of snow under the other set of wheels.
                void LayStrip(bool solid)
                {
                    for (int j = 0; j <= G.N; j++) for (int i = 0; i <= G.N; i++)
                    {
                        float x = G.wx(i) - x0, z = G.wz(j) - z0;
                        if (Mathf.Abs(x) > 24 || Mathf.Abs(z) > 6) continue;
                        int k = G.idx(i, j); float depth = z < 0 ? .65f : 0;
                        G.gnd[k] = G.hMin[k] = solid ? depth : 0;
                        G.h[k] = depth; G.dirtyCell(k);
                    }
                    L.x = x0; L.z = z0; L.v = 0;
                    L.tF = L.tR = L.yaw = -Mathf.PI / 2; L.phi = 0;
                }
                LayStrip(false);
                yield return new WaitForSeconds(.5f);
                float roll = PeakRoll();
                Inp.Override = new Inp { fwd = 1, down = 1 };
                for (float t = 0; t < 2; t += Time.deltaTime) { yield return null; roll = Mathf.Max(roll, PeakRoll()); }
                Inp.Override = null;
                bool plowed = G.moved > .1f;
                yield return Shot("snow_support");
                LayStrip(true);
                yield return new WaitForSeconds(.65f);
                float solidRoll = PeakRoll();
                Log($"loader roll: {roll:F1}° peak plowing across a snow edge; {solidRoll:F1}° at the same height difference on solid ground; plowed {plowed}");
                if (!plowed || roll >= 5 || solidRoll <= 10) { Log("FAIL: loader snow support"); Application.Quit(1); yield break; }
            }
            if (name == "windrow-lights")
            {
                if (!G.VILLAGE) { Log("FAIL: requires Kvarnby"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                var L=G.loader;
                L.x=122; L.z=139.25f; L.y=L.v=L.vy=L.phi=L.pitch=L.rollF=L.rollR=0;
                L.tF=L.tR=L.yaw=-Mathf.PI/2; L.a=-.63f;
                G.SetSnowTool("plow"); G.plowAng=-.60f; G.gearOf["loader"]=3;
                for(int j=0;j<=G.N;j++) for(int i=0;i<=G.N;i++)
                {
                    float x=G.wx(i),z=G.wz(j);
                    if(x<85 || x>133 || Mathf.Abs(z-L.z)>10) continue;
                    int k=G.idx(i,j); if(G.kind[k]>=7) continue;
                    G.gnd[k]=G.hMin[k]=0; G.h[k]=.30f; G.dirtyCell(k);
                }
                float start=L.x, moved=G.moved;
                yield return Hold(new Inp{down=1,fwd=1},4.4f);
                float peak=0, clear=0;
                for(int j=0;j<=G.N;j++) for(int i=0;i<=G.N;i++)
                {
                    float x=G.wx(i),z=G.wz(j);
                    // Exclude the snow behind the blade's initial position.
                    if(x<L.x+1 || x>start-5.5f || Mathf.Abs(z-L.z)>5) continue;
                    float d=G.h[G.idx(i,j)]; peak=Mathf.Max(peak,d);
                    if(Mathf.Abs(z-L.z)<.5f) clear=Mathf.Max(clear,d);
                }
                Log($"one plow pass: {start-L.x:F1} m travelled, {G.moved-moved:F1} m3 cut, max depth {peak:F2} m, centre {clear:F2} m");
                if(peak>.95f || clear>.10f || G.moved-moved>(start-L.x)*1.35f+8 || start-L.x<12)
                { Log("FAIL: single-pass windrow"); Application.Quit(1); yield break; }
                G.ApplyTime(2);
                var rotation=G.ActiveBeaconRotation;
                yield return new WaitForSeconds(.25f);
                if(!G.CheckMachineLights(true,true) || G.ActiveRampSlots==0 || Quaternion.Angle(rotation,G.ActiveBeaconRotation)<30)
                { Log("FAIL: work lights or beacon rotation"); Application.Quit(1); yield break; }
                yield return Shot("night_work_lights");
                G.TestToggleLight(false); G.TestToggleLight(true);
                if(!G.CheckMachineLights(false,false)) { Log("FAIL: light toggles"); Application.Quit(1); yield break; }
                yield return Shot("night_lights_off");
                yield return Hold(new Inp {back=1},.7f);
                if(!G.ActiveReverseLight) { Log("FAIL: reverse lights"); Application.Quit(1); yield break; }
                G.camMode="cab";
                yield return new WaitForSeconds(.25f);
                if(!G.TestCabRadio()) { Log("FAIL: cab radio click"); Application.Quit(1); yield break; }
                yield return Shot("cab_switches");
                yield return new WaitForSeconds(1.7f);
                if(G.ActiveReverseLight) { Log("FAIL: reverse lights remain on"); Application.Quit(1); yield break; }
                Log("work lights, imported ramp, reversing lights and radio passed");
            }
            if (name == "one-pass")
            {
                if (!G.VILLAGE) { Log("FAIL: requires Kvarnby"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                const float start=118, centre=139.25f;
                foreach (bool compact in new[] { false,true })
                {
                    for(int j=0;j<=G.N;j++) for(int i=0;i<=G.N;i++)
                    {
                        float x=G.wx(i), z=G.wz(j);
                        if(x<91 || x>127 || Mathf.Abs(z-centre)>11) continue;
                        int k=G.idx(i,j); if(G.kind[k]>=7) continue;
                        G.gnd[k]=G.hMin[k]=0; G.h[k]=1.80f; G.dirtyCell(k);
                    }
                    G.parts.Clear();
                    var L=G.loader; var B=G.blower;
                    L.x=compact?155:start; L.z=centre; L.y=L.v=L.vy=L.phi=L.pitch=L.rollF=L.rollR=0;
                    L.tF=L.tR=L.yaw=-Mathf.PI/2; L.a=-.63f;
                    B.x=compact?start:155; B.z=compact?centre:148.75f; B.y=B.v=B.pitch=B.roll=B.steer=B.buffer=0; B.yaw=-Mathf.PI/2; B.on=compact;
                    G.SetSnowTool(compact?"plow":"blower"); G.active=compact?"blower":"loader"; G.gearOf[G.active]=1;
                    Inp.Override=new Inp { fwd=1, down=1 };
                    float minSpeed=float.PositiveInfinity;
                    for(float t=0;t<16 && G.Me().x>106;t+=Time.deltaTime)
                    {
                        yield return null;
                        if(t>1.5f) minSpeed=Mathf.Min(minSpeed, G.Me().v);
                    }
                    Inp.Override=null;
                    float max=0; int count=0, clear=0;
                    for(int j=0;j<=G.N;j++) for(int i=0;i<=G.N;i++)
                    {
                        if(G.wx(i)<106 || G.wx(i)>113 || Mathf.Abs(G.wz(j)-centre)>(compact?.59f:1.19f)) continue;
                        max=Mathf.Max(max,G.h[G.idx(i,j)]); count++;
                        if(G.h[G.idx(i,j)]<.06f) clear++;
                    }
                    Log($"one pass {G.active}: {clear}/{count} cleared, max {max:F3} m, end {G.Me().x:F2}, minimum speed {minSpeed:F2} m/s after acceleration");
                    if(G.Me().x>106.2f || clear!=count || count==0 || minSpeed<G.gearTop(G.active)*.97f) { Log("FAIL: first gear did not clear in one pass"); Application.Quit(1); yield break; }
                }
            }
            if (name == "snow-flow")
            {
                if (!G.VILLAGE) { Log("FAIL: requires Kvarnby"); Application.Quit(1); yield break; }
                var thin=G.TestSnowDischarge(.15f,60);
                var deep=G.TestSnowDischarge(2.4f,60);
                var thin30=G.TestSnowDischarge(.15f,30);
                Log($"discharge: {thin.count} clumps / {thin.emitted:F3} m3 thin, {deep.count} / {deep.emitted:F3} m3 deep; {thin30.count} thin at 30 Hz");
                if(deep.count<10*thin.count || Mathf.Abs(thin.count-thin30.count)>1 ||
                   Mathf.Abs(thin.emitted-.15f)>.001f || Mathf.Abs(deep.emitted-2.4f)>.001f ||
                   !G.TestWindrow())
                { Log("FAIL: snow discharge or windrow"); Application.Quit(1); yield break; }
            }
            if (name == "fast-snow")
            {
                if (!G.VILLAGE) { Log("FAIL: requires Kvarnby"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                var L=G.loader; var B=G.blower;
                const float x0=114, z0=139.25f;
                G.camMode="cab";
                yield return null;
                if (G.cam.fieldOfView < 64) { Log("FAIL: cab FOV"); Application.Quit(1); yield break; }
                foreach (string tool in new[] { "bucket", "plow", "blower", "compact" })
                {
                    bool compact=tool=="compact", rotary=compact || tool=="blower";
                    for(int j=0;j<=G.N;j++) for(int i=0;i<=G.N;i++)
                    {
                        float x=G.wx(i),z=G.wz(j);
                        if(x<87 || x>126 || Mathf.Abs(z-z0)>8) continue;
                        int k=G.idx(i,j); if(G.kind[k]>=7) continue;
                        G.gnd[k]=G.hMin[k]=0; G.h[k]=x<110?.72f:0; G.dirtyCell(k);
                    }
                    G.parts.Clear();
                    G.active=compact?"blower":"loader";
                    G.gearOf[G.active]=4;
                    L.x=compact?150:x0; L.z=z0; L.y=L.vy=L.phi=L.pitch=L.rollF=L.rollR=0;
                    L.tF=L.tR=L.yaw=-Mathf.PI/2; L.v=compact?0:7.5f; L.a=-.62f; L.b=.02f;
                    G.SetSnowTool(compact?"plow":tool); L.load=tool=="bucket"?L.cap:0;
                    B.x=compact?110:155; B.z=compact?z0:148.75f; B.y=0; B.yaw=-Mathf.PI/2; B.v=compact?4.2f:0;
                    B.steer=B.buffer=0; B.on=compact;
                    float origin=compact?B.x:L.x, first=origin;
                    Inp.Override=new Inp { fwd=1, down=1 };
                    for (float t=0;t<(rotary?2.5f:1.45f);t+=Time.deltaTime)
                    {
                        yield return null;
                        if(t < .17f) first=compact?B.x:L.x;
                    }
                    Inp.Override=null;
                    float end=compact?B.x:L.x, depth=0;
                    // The compact starts inside the drift; don't sample the snow behind its starting intake.
                    float last = compact ? origin - 2.4f : 109.4f;
                    for (float x=end+.3f;x<Mathf.Min(last,end+2.1f);x+=.22f) depth=Mathf.Max(depth,G.heightAt(x,z0));
                    Log($"{tool}: {origin-end:F2} m travel, {origin-first:F2} m in first 0.17 s, {depth:F2} m residual snow behind machine");
                    if (end>108.6f || depth>.27f) { Log($"FAIL: fast snow contact ({tool})"); Application.Quit(1); yield break; }
                    yield return Shot($"fast_{tool}");
                }
            }
            if (name == "loader-snow")
            {
                if (!G.SNOW) { Log("FAIL: requires a snow map"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started = true; G.shift.snowRate = 0;
                var L = G.loader;
                float x0 = G.VILLAGE ? 114 : 65, z0 = G.VILLAGE ? 139.25f : 135;
                void Stage(float depth)
                {
                    for (int j=0;j<=G.N;j++) for (int i=0;i<=G.N;i++)
                    {
                        if (Mathf.Abs(G.wx(i)-x0)>26 || Mathf.Abs(G.wz(j)-z0)>6) continue;
                        int k=G.idx(i,j);
                        if (G.kind[k]>=7) continue;
                        G.hMin[k]=G.gnd[k]=0; G.h[k]=depth; G.dirtyCell(k);
                    }
                    L.x=x0; L.z=z0; L.y=0; L.v=L.vy=L.phi=L.pitch=L.rollF=L.rollR=0;
                    L.tF=L.tR=L.yaw=G.VILLAGE?-Mathf.PI/2:Mathf.PI/2;
                    L.b=.02f; L.a=-.62f;
                }
                Stage(.65f); G.SetSnowTool("bucket");
                yield return Hold(new Inp { fwd=1, down=1 },4);
                float speed=L.v, filled=L.load;
                bool white=L.fillMat.GetColor("_BaseColor").b > .9f;
                G.camOff=1.8f; G.camDist=10; G.camPitch=.34f;
                yield return Hold(new Inp { up=1 },.9f); yield return Shot("snow_bucket");
                float before=G.moved;
                yield return Hold(new Inp { dump=1 },3.2f);
                yield return new WaitForSeconds(.65f);
                float dumped=G.moved-before;
                Log($"snow bucket: {filled:F2} m3 filled, {speed:F2} m/s driving full, white {white}, {dumped:F2} m3 dumped");
                if (filled<2 || speed<2.7f || !white || L.load>.02f || dumped<1.8f) { Log("FAIL: snow bucket"); Application.Quit(1); yield break; }
                Stage(.44f); G.SetSnowTool("blower");
                before=G.moved;
                yield return Hold(new Inp { curl=1 },.32f);
                yield return Hold(new Inp { fwd=1,down=1 },3.5f);
                yield return Shot("loader_blower");
                yield return new WaitForSeconds(2);
                float thrown=G.moved-before;
                var saved=G.MakeCore();
                Log($"loader blower: {thrown:F2} m3 thrown, save {saved.loaderSnowTool}, chute {saved.loaderChuteAngle:F2}");
                if(thrown<.4f || saved.loaderSnowTool!="blower" || saved.loaderChuteAngle<=-1.2f) { Log("FAIL: loader blower"); Application.Quit(1); yield break; }
            }
            if (name == "snow-machines")
            {
                if (!G.SNOW || G.TrainDistance < 0) { Log("FAIL: snow machines not loaded"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started=true; G.shift.snowRate=0;
                var B=G.blower; G.active="blower";
                B.x=G.VILLAGE?114:66; B.z=G.VILLAGE?139.25f:135; B.yaw=G.VILLAGE?-Mathf.PI/2:Mathf.PI/2;
                float x0=B.x, angle=B.chuteAngle, moved=G.moved;
                G.camOff=1.2f; G.camPitch=.34f; G.camDist=8.5f;
                yield return Hold(new Inp { fwd=1,curl=1 },.65f);
                Inp.Override=new Inp { fwd=1 };
                int air=0;
                for(float elapsed=0;elapsed<4;elapsed+=Time.deltaTime) { yield return null; air=Mathf.Max(air,G.parts.Count); }
                yield return Shot("blower");
                Inp.Override=null;
                yield return new WaitForSeconds(1.5f);
                float travel=Mathf.Abs(x0-B.x), thrown=G.moved-moved;
                bool rig=B.auger.childCount>0 && B.chute.childCount>0 && B.wheels.TrueForAll(w=>w.childCount>0);
                Log($"blower: travel {travel:F1} m, thrown {thrown:F2} m3, {air} airborne clumps, rig {rig}");
                if(travel<2 || thrown<.2f || air==0 || !rig || B.chuteAngle<=angle) { Log("FAIL: blower work"); Application.Quit(1); yield break; }
                var saved=G.MakeCore().blower;
                if(saved==null || Mathf.Abs(saved.x-B.x)>.01f || saved.chute!=B.chuteAngle) { Log("FAIL: blower save data"); Application.Quit(1); yield break; }

                B.on=false; B.v=0; G.active="loader";
                var target=G.StageTrainTest(G.VILLAGE); float start=G.TrainDistance;
                var L=G.loader;
                L.x=target.x+3.6f; L.z=target.y-13; L.y=G.heightAt(L.x,L.z);
                L.tF=L.tR=L.yaw=.08f; L.phi=L.v=0;
                G.camOff=.05f; G.camPitch=.24f; G.camDist=11;
                yield return new WaitForSeconds(2.3f);
                yield return Shot("train");
                bool passed=G.TrainDistance>start+8 && (!G.VILLAGE || G.CrossingDown);
                if(G.VILLAGE)
                {
                    for(float t=0;t<11 && !G.CrossingClear;t+=Time.deltaTime) yield return null;
                    passed &= G.CrossingClear;
                }
                else
                {
                    for(float t=0;t<10 && G.TrainPhase!=1;t+=Time.deltaTime) yield return null;
                    passed &= G.TrainPhase==1;
                }
                Log($"train: moved {G.TrainDistance-start:F1} m, phase {G.TrainPhase}, crossing reopened {G.CrossingClear}");
                if(!passed) { Log("FAIL: train run"); Application.Quit(1); yield break; }
            }
            if (name == "winter-art")
            {
                if (!G.SNOW) { Log("FAIL: requires a snow map"); Application.Quit(1); yield break; }
                Hud.I.Default(); G.shift.started = true;
                var L = G.loader;
                if (G.VILLAGE)
                {
                    yield return new WaitForSeconds(1.0f);
                    if (!G.TestDepotAndBoards()) { Log("FAIL: depot doors or rink board collision"); Application.Quit(1); yield break; }
                    yield return Hold(new Inp { fwd = 1 }, 6f);
                    if (L.x >= 144) { Log("FAIL: loader could not leave depot"); Application.Quit(1); yield break; }
                    Log("passed depot exit and rink board checks");
                    G.camOff = 1.58f; G.camPitch = .30f; G.camDist = 16;
                    yield return new WaitForSeconds(1.3f); yield return Shot("depot");
                }
                Vector3[] views = G.VILLAGE ? new[] { new Vector3(9,-2,1.25f), new Vector3(100,79,-Mathf.PI/2), new Vector3(-102,-129,-Mathf.PI/2) }
                    : new[] { new Vector3(48,-122,1.6f), new Vector3(-123,-43,1.4f), new Vector3(79,120,0) };
                for (int i = 0; i < views.Length; i++)
                {
                    var a = views[i]; L.x = a.x; L.z = a.y; L.tF = L.tR = L.yaw = a.z; L.phi = L.v = 0;
                    G.camOff = i == 0 ? .15f : .48f; G.camPitch = .22f; G.camDist = 12;
                    yield return new WaitForSeconds(2.4f); yield return Shot($"town_{i}");
                    Log($"town view {i}: {1f / Time.smoothDeltaTime:F0} fps");
                }
            }
            if (name == "save")
            {
                Hud.I.Default();
                var L = G.loader; L.x += 3; L.z -= 2; L.y = G.heightAt(L.x, L.z);
                int k0 = G.idx(G.N / 2, G.N / 2); G.h[k0] += 0.5f; float hk = G.h[k0];
                if (G.FOREST) { G.TestPress("harv"); for (float t = 0; t < 20 && G.harv.task != null; t += Time.deltaTime) yield return null; }
                int logs = G.FOREST ? G.FLOGS.Count : 0, felled = G.FOREST ? G.fst.felled : 0; string scn = G.SCN;
                Save.Write(G); Log($"saved {scn}: loader {L.x:F1},{L.z:F1} h {hk:F2} logs {logs} felled {felled}");
                var G2 = Boot.StartMap(scn, true); float w0 = Time.realtimeSinceStartup;
                while (!G2.ready && Time.realtimeSinceStartup - w0 < 60) yield return null;
                Log($"continued: loader {G2.loader.x:F1},{G2.loader.z:F1} h {G2.h[k0]:F2} logs {(G2.FOREST ? G2.FLOGS.Count : 0)} felled {(G2.FOREST ? G2.fst.felled : 0)}");
                yield return Shot("continued");
                Save.Delete(scn);
            }
            Log($"fps {1f / Time.smoothDeltaTime:F0}");
            Log("DONE");
            Application.Quit(0);
        }
    }
}
