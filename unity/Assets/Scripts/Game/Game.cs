using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // One map being played: the web version's boot(SCN, ...) closure as a partial class over several files.
    // Game.cs has the start-up, the frame loop (tick) and what every machine shares; each system has its own file.
    public partial class Game : MonoBehaviour
    {
        public string SCN = "dirt";
        public bool PIT, SNOW, VILLAGE, RURAL, FOREST;
        public Transform world;
        public float time;
        public bool ready;
        public string active = "loader";
        public Inp lastInp;
        public static Game I;
        public System.Action OnReady;

        public bool continueSave;
        float lastSaveT;
        public async void Begin(string scn, bool cont = false,bool volvo=false)
        {
            continueSave = cont;
            I = this; SCN = scn;
            VILLAGE = scn == "village"; SNOW = scn == "snow" || VILLAGE; RURAL = scn == "rural"; FOREST = scn == "forest"; PIT = !SNOW && !RURAL && !FOREST;
            world = U.Node("World", transform); Hud.I?.ResetGame();
            InitPitData();
            MAT_COL = new Color[MATS.Length];
            for (int i = 0; i < MATS.Length; i++) MAT_COL[i] = MATS[i] != null ? Lin(MATS[i].col[0], MATS[i].col[1], MATS[i].col[2]) : Lin(0.4f, 0.3f, 0.2f);
            // the gravel pit: 130 m square on a 0.25 m grid (the web version's desktop grid is 520);
            // Skogsskiftet: 400 m on a 0.5 m grid
            if (FOREST) { AllocGrid(800, 400, 0.62f); genForest(); layoutForest(); active = "harv"; }
            else if (RURAL) { AllocGrid(1100, 550, 0.62f); genRural(); }
            else if (SNOW) { AllocGrid(560, 340, 0.85f); LoadSnowData(); genSnow(); }
            else { AllocGrid(520, 130, 0.62f); genPit(); }
            var S = cont && Save.Exists(scn) ? Save.Read(scn) : null;
            if (S != null && S.core.N == N) RestoreGround(S); else S = null;
            await Models.LoadAll(SNOW ? new[] { "loader", "excavator", "salttruck", "car_sedan", "car_suv", "snow_blower", "loader_blower", "plow_control", "salt_blade", "salt_bay", "railcar_cab", "railcar_centre", SnowTownModel } : RURAL ? new[] { "loader", "excavator", "lorry" } : FOREST ? new[] { "loader", "excavator", "harvester", "forwarder" } : new[] { "loader", "excavator", "dumptruck", "tipper_small", "tipper_big", "utility_trailer", "car_sedan", "car_suv" });
            wantsVolvoLoader=S!=null?(S.core.loaderModel==VolvoLoaderId||S.core.loaderModel==FalkenLoaderId):volvo;
            await Models.LoadAll(new[]{VolvoLoaderId,FalkenLoaderId,"volvo_gp_approved","volvo_gp_dimensioned","ignition_lock"});
            BuildEnv();
            BuildTerrain();
            if (!SNOW) BuildTufts();
            BuildClumps();
            if (!SNOW) BuildPitScene();
            await Models.LoadAll(VILLAGE ? new[] { "service_pump", "cab_hardware", "seated_driver", "loader_driver", "blower_driver", "ice_resurfacer", "rink_shed", "handheld_tablet", "rink_goal", "winter_person", "winter_walker", "winter_resident", "resident_shovel" } : new[] { "service_pump", "cab_hardware", "seated_driver", "loader_driver", "blower_driver" });
            if (FOREST) buildForest();
            if (RURAL) buildRural();
            if (SNOW) { buildCity(); BuildSnowStakes(); BuildTownLighting(); }
            if (FOREST) { BuildLoader(58, 126, Mathf.PI, 0.05f); BuildExcavator(34, 127, Mathf.PI / 2); }
            else if (RURAL) { BuildLoader(50, -31, 0, 0.05f); BuildExcavator(58.5f, -36, Mathf.PI); BuildLorry(); }
            else if (VILLAGE) { BuildLoader(155, 139.25f, -Mathf.PI / 2, -0.63f); BuildPlowStorage(); BuildExcavator(OFFX, OFFX, 0); SetSnowTool("plow"); BuildSaltTruck(155, 129.75f, -Mathf.PI / 2); }
            else if (SNOW) { float e = Mathf.Atan2(30.9f, 4.3f); BuildLoader(58, 134.17f, e, -0.63f); BuildPlowStorage(); BuildExcavator(OFFX, OFFX, 0); SetSnowTool("plow"); BuildSaltTruck(58 - Mathf.Sin(e) * 9, 134.17f - Mathf.Cos(e) * 9, e); }
            else { BuildLoader(-8, 28, Mathf.PI, 0.05f); BuildExcavator(EXC_HOME.x, EXC_HOME.y, EXC_HOME.z); }
            if(S?.core.loaderModel==FalkenLoaderId)FitFalkenLoader(loader);
            if (SNOW)
            {
                BuildLoaderBlower();
                if (VILLAGE) BuildBlower(155,148.75f,-Mathf.PI/2);
                else BuildBlower(70,135.9f,loader.yaw);
                BuildTrain();
                if (VILLAGE) { BuildCoworker(); BuildTownTraffic(); BuildResidents(); }
            }
            if (PIT) SetupPitTools();
            BuildParkedLoader(S?.core);BuildFalkenParking(S?.core);
            BuildCamera();
            BuildMachineLights();
            BuildCabKeys();MountParkedCabKeys();MountLoaderLever();
            BuildCabClimate();
            BuildBlenderDetails();
            BuildRink();
            if(SNOW)BuildSnowShelters(S?.core);
            BuildTownTablet();
            BuildSaltService();
            BuildFuelService();
            BindLoaderGlass();
            BuildOtherDashboards();
            if (RURAL) { if (S != null && S.core.rur != null) RestoreRural(S.core); else rurNewDay(); }
            if (S != null) {RestoreState(S);RestoreLoaderFleet(S.core);}
            Sfx.Init(this);
            Settings.Apply();
            ready = true;
            OnReady?.Invoke();
        }

        void Update()
        {
            if (!ready) return;
            float dt = Mathf.Min(0.05f, Time.deltaTime);
            time += dt;
            long probe=FrameProbe.Begin();
            Keys();
            clockDelta=Time.timeScale>0?Time.unscaledDeltaTime:0;
            if(!SNOW&&!PIT)freeClock+=(double)clockDelta*ClockSpeed/60;
            Tick(dt);RenderBucketBow();
            FrameProbe.End(FrameProbe.Slot.Tick,probe);
            probe=FrameProbe.Begin();UpdateTerrain();FrameProbe.End(FrameProbe.Slot.Terrain,probe);
            if (FOREST || RURAL) DrawForest();
            if(time-lastSaveT>45)
            {
                lastSaveT=time;probe=FrameProbe.Begin();Save.Write(this);FrameProbe.End(FrameProbe.Slot.Save,probe);
            }
            probe=FrameProbe.Begin();
            tufts?.Flush();
            Hud.I.UpdateMouseControls(this);
            UpdateCamera(dt);
            FrameProbe.End(FrameProbe.Slot.Camera,probe);
            probe=FrameProbe.Begin();
            UpdateClimate(dt);
            if(SNOW) UpdateSnowStakes(dt);
            UpdateTabletAppearance();
            UpdateFuel(dt);
            UpdateBlenderDetails(dt);
            UpdateEnv();
            FrameProbe.End(FrameProbe.Slot.Presentation,probe);
            probe=FrameProbe.Begin();HudTick();FrameProbe.End(FrameProbe.Slot.Hud,probe);
        }

        void Tick(float dt)
        {
            var inp = IgnitionOn(active) ? Inp.Read(this) : default; lastInp = inp;
            float thr = 0; bool hydOn = false, blocked = false;
            if(RinkService) TickRinkService(Inp.Read(this),dt);
            else if (active == "blower")
            {
                int steps = SnowToolSteps(blower.v, dt);
                for (int i=0;i<steps;i++) thr = UpdateBlower(inp, dt/steps, true);
                updateLoader(default, dt);
            }
            else if (active == "salt")
            {
                thr = updateSaltTruck(inp, dt, true); updateLoader(default, dt);
            }
            else if (active == "lorry")
            {
                thr = updateLorry(inp, dt, true); updateLoader(default, dt); updateExcavator(default, dt, false);
            }
            else if (FMc != null)
            {
                thr = updateForestMachine(FMc, inp, dt, true);
                updateForestMachine(FMc == harv ? fwd : harv, default, dt, false);
                updateLoader(default, dt); updateExcavator(default, dt, false);
            }
            else if (active == "loader")
            {
                if(UsingCampaignDryPlow) { thr=dryThrottle;hydOn=dryLift; }
                else
                {
                int steps = SNOW ? SnowToolSteps(loader.v, dt) : 1;
                float step = dt / steps;
                for (int i=0;i<steps;i++)
                {
                    float prevA = loader.a, prevB = loader.b;
                    thr = updateLoader(inp, step);
                    bool lifting = loader.a != prevA || loader.b != prevB;
                    hydOn |= lifting;
                    if (IsPlow(loader.tool)) plowWork(step, inp);
                    else if (loader.tool == "blower") LoaderBlowerWork(step, inp);
                    else if (loader.tool == "bucket") blocked = bucketWork(step, lifting, loader.b > prevB, inp);
                    else if (loader.tool == "forks") forkWork(step, prevA);
                    if (blocked) { loader.a = prevA; loader.b = prevB; setArm(); loader.prevEdge = loader.bucket.TransformPoint(new Vector3(0, -0.57f, 1.2f)); }
                }
                }
                updateExcavator(default, dt, false);
                if (FOREST) { updateForestMachine(harv, default, dt, false); updateForestMachine(fwd, default, dt, false); }
            }
            else
            {
                var E = exc; float sw = E.sw, bA = E.bA, sR = E.sR, bR = E.bR;
                thr = updateExcavator(inp, dt, true);
                hydOn = E.sw != sw || E.bA != bA || E.sR != sR || E.bR != bR;
                blocked = excDig(dt, hydOn, E.bR - bR, E.sR - sR); faceBoulders();
                if (blocked) { E.sw = sw; E.bA = bA; E.sR = sR; E.bR = bR; setExcPose(); E.prevTeeth = E.bucketG.TransformPoint(new Vector3(0, -0.05f, 1.25f)); }
                updateLoader(default, dt);
                if (FOREST) { updateForestMachine(harv, default, dt, false); updateForestMachine(fwd, default, dt, false); }
            }
            if (FOREST) updateForest(dt);
            if (RURAL) updateRural(dt);
            if (SNOW)
            {
                UpdateDepot(dt); updateShift(dt,clockDelta); updateSalt(dt);
                if (active != "salt") updateSaltTruck(default, dt, false);
                if (active != "blower") UpdateBlower(default, dt, false);
                UpdateTrain(dt);
                UpdateTownTraffic(dt);
                UpdateIce(dt); UpdateResidents(dt);
                UpdateDrivewayJob(dt);
                WorkSaltBlade(dt);
            }
            if (lorry != null && active != "lorry") updateLorry(default, dt, false);
            if (PIT) { updatePlants(dt); updateFleet(dt); updateDay(dt,clockDelta); }
            UpdateClumps(dt);
            var P = Me();
            var (a0, a1, b0, b1) = relaxBox(P.x, P.z, Mathf.RoundToInt((SNOW ? 27 : 16) / CS));
            relaxOnce(true, a0, a1, b0, b1); relaxOnce(true, a0, a1, b0, b1);
            Sfx.Update(this, dt, thr, hydOn && !blocked, blocked);
        }

        // what is being driven: its position, heading and speed (the web version's M())
        public struct Mover { public float x, z, y, yaw, v; }
        public Mover Me() => active == "blower" ? blower.Mover : active == "salt" ? new Mover { x = saltTruck.x, z = saltTruck.z, y = saltTruck.y, yaw = saltTruck.yaw, v = saltTruck.v } : active == "lorry" ? new Mover { x = lorry.x, z = lorry.z, y = lorry.y, yaw = lorry.yaw, v = lorry.v } : FMc != null ? new Mover { x = FMc.x, z = FMc.z, y = FMc.y, yaw = FMc.yaw, v = FMc.v } : active == "exc" ? new Mover { x = exc.x, z = exc.z, y = exc.y, yaw = exc.yaw, v = exc.v } : new Mover { x = loader.x, z = loader.z, y = loader.y, yaw = loader.yaw, v = loader.v };

        // ---- gears: four, each with its top speed (the number keys or the d-pad change them) ----
        public readonly Dictionary<string, int> gearOf = new Dictionary<string, int> { { "loader", 2 }, { "exc", 2 }, { "salt", 2 }, { "blower", 2 }, { "lorry", 2 }, { "harv", 2 }, { "fwd", 2 } };
        static readonly Dictionary<string, float[]> GEARS = new Dictionary<string, float[]> {
            { "loader", new[] { 1.8f, 3.2f, 5.5f, 7.5f } }, { "exc", new[] { 0.6f, 1.1f, 1.8f, 2.4f } }, { "salt", new[] { 3.5f, 6.5f, 10f, 14f } },
            { "blower", new[] { 1.0f, 1.8f, 2.8f, 4.2f } }, { "lorry", new[] { 3.5f, 6.5f, 10f, 14f } }, { "harv", new[] { 1.2f, 2.4f, 3.8f, 5.5f } }, { "fwd", new[] { 1.5f, 3f, 4.8f, 7f } } };
        public float gearTop(string m) => GEARS[m][gearOf[m] - 1];

        // ---- getting unstuck: a machine that keeps bumping into something while you push slowly shrinks its margin ----
        class Jam { public float t, f = 1, told = -99; }
        readonly Dictionary<string, Jam> jam = new Dictionary<string, Jam>();
        float jamR(string key) => jam.TryGetValue(key, out var j) ? j.f : 1;
        void jamTick(string key, bool hit, bool pressing, float dt)
        {
            if (!jam.TryGetValue(key, out var j)) jam[key] = j = new Jam();
            if (hit && pressing) j.t = Mathf.Min(4, j.t + dt * 1.6f); else j.t = Mathf.Max(0, j.t - dt * (pressing ? 0.12f : 0.7f));
            j.f = lerp(1, 0.5f, clamp((j.t - 0.8f) / 1.6f, 0, 1));
            if (j.t > 1.3f && time - j.told > 25) { j.told = time; Toast("Fast? Fortsätt köra och styra: maskinen vrider sig loss", 2.4f); }
        }

        // ---- obstacles: what a machine can't drive through ----
        public readonly List<Vector3> trees = new List<Vector3>(); // (x, z, radius)
        bool obstacleHit(float px, float pz, float r, string self,bool includeRinkBoards=true)
        {
            foreach (var t in trees) if ((t.x - px) * (t.x - px) + (t.y - pz) * (t.y - pz) < (t.z + r) * (t.z + r)) return true;
            if (PIT && pitHit(px, pz, r)) return true;
            if (FOREST && forestHit(px, pz, r)) return true;
            if (RURAL && ruralHit(px, pz, r)) return true;
            if(VILLAGE && ResidentHit(px,pz,r))return true;
            if (SNOW && (cityHit(px, pz, r,includeRinkBoards && !(self=="loader" && loader?.tool=="bucket")) || RailObstacle(px, pz, r))) return true;
            if(GoalCollision(px,pz,r)||ParkedLoaderHit(px,pz,r,self)) return true;
            if(TownTrafficHit(px,pz,r,self)) return true;
            if (self != "coworker" && coworker != null)
                foreach (var p in loaderPts(coworker.x,coworker.z,coworker.tF,coworker.tR))
                    if ((p-new Vector2(px,pz)).sqrMagnitude < (r+1.2f)*(r+1.2f)) return true;
            if (self != "blower" && blower != null) for (int i=0;i<3;i++)
            {
                var a=BlowerPoint(blower.x,blower.z,blower.yaw,i);
                if ((a-new Vector2(px,pz)).sqrMagnitude < (r+.72f)*(r+.72f)) return true;
            }
            if (self != "salt" && saltTruck != null) foreach (var p in saltPts(saltTruck.x, saltTruck.z, saltTruck.yaw)) if ((p.x - px) * (p.x - px) + (p.y - pz) * (p.y - pz) < (r + 1.25f) * (r + 1.25f)) return true;
            if (self != "lorry" && lorry != null) foreach (var p in lorryPts(lorry.x, lorry.z, lorry.yaw)) if ((p.x - px) * (p.x - px) + (p.y - pz) * (p.y - pz) < (r + 1.25f) * (r + 1.25f)) return true;
            if (harv != null) foreach (var Mc in new[] { harv, fwd }) if (self != Mc.kind) foreach (var p in fmPts(Mc, Mc.x, Mc.z, Mc.yaw, Mc.phi)) if ((p.x - px) * (p.x - px) + (p.y - pz) * (p.y - pz) < (r + 1.3f) * (r + 1.3f)) return true;
            if (PIT) foreach (var V in fleet) { var l = vLocal(V, px, pz); var C = V.body.col; if (Mathf.Abs(l.x) < C.hw + r && Mathf.Abs(l.y - C.cz) < C.hl + r) return true; }
            if (PIT && itemHit(px, pz, r)) return true;
            if (self != "loader" && loader != null) foreach (var p in loaderPts(loader.x, loader.z, loader.tF, loader.tR)) if ((p.x - px) * (p.x - px) + (p.y - pz) * (p.y - pz) < (r + 1.2f) * (r + 1.2f)) return true;
            if (self != "exc" && exc != null) foreach (var p in excPts(exc.x, exc.z, exc.yaw)) if ((p.x - px) * (p.x - px) + (p.y - pz) * (p.y - pz) < (r + 1.6f) * (r + 1.6f)) return true;
            float lim = HALF - 3;
            return Mathf.Abs(px) > lim || Mathf.Abs(pz) > lim;
        }

        const float OFFX = 5000; // the excavator is parked far off the map in the snow jobs
        internal void SetSnowTool(string t)
        {
            var L = loader;
            if (IsPlow(L.tool) && L.tool != t) DropBladeSnow();
            L.tool = t; L.plow.gameObject.SetActive(IsPlow(t));
            PosePlowSelection(); L.bucket.gameObject.SetActive(t == "bucket");
            if (loaderBlower) loaderBlower.gameObject.SetActive(t == "blower");
            L.bucketFloat = plowFloat = loaderBlowerFloat = false;
            BUCKET_CAP = 2.2f; L.cap = BUCKET_CAP; setArm(); L.prevEdge = L.bucket.TransformPoint(new Vector3(0, -0.57f, 1.2f));
        }
        public void Toast(string msg, float secs = 1.6f) => Hud.I?.Toast(msg, secs);
        void OnDestroy() { if(bowMesh)Destroy(bowMesh);if(loader?.volvoSnow.fillMesh)Destroy(loader.volvoSnow.fillMesh);if(parkedLoader?.volvoSnow.fillMesh)Destroy(parkedLoader.volvoSnow.fillMesh);if(dryMaterial)Destroy(dryMaterial); ReleaseLoaderGauges(); ReleaseCabRadio(); ReleaseRearViews(); ReleaseTablet(); }
        void OnApplicationQuit() { if (ready && !Boot.Flag("-autotest")) Save.Write(this); }
    }
}
