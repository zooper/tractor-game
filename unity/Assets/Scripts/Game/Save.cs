using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Backlot
{
    // Saved games, one per map (the web version's makeSave / start): the ground as compressed grids, plus a JSON block
    // with the machines, the tools and items, the plants and the working day. Written at the end of each day, every
    // 45 seconds while playing, and on quitting; read when the start screen's Continue is chosen.
    [System.Serializable]
    public class SaveCore
    {
        public float[] ice;
        public int drivewayJob;
        public Game.CabClimate[] climate;
        public string[] fuelKeys;
        public float[] fuelValues;
        public bool hasSaltService,saltBlade;
        public float saltLoad,saltStock,bucketSalt,saltYaw;
        public Vector3 saltPosition;
        public Vector3[] rinkGoals;
        public Vector3 resurfacerPosition;
        public float resurfacerYaw, pedestrianYaw;
        public int rinkOccupancy;
        public Vector3 pedestrianPosition;
        public bool resurfacerWater,resurfacerRunning;
        public bool hasShiftState, shiftStarted, shiftOver;
        public float shiftSnowRate, shiftEarned;
        public int savedClockRate;
        public bool hasWorldClock;
        public double worldClockOffset,freeWorldMinutes,preciseWorkMinutes;
        public int v = 1; public string scn; public int N; public int timeIdx; public float moved;
        public float lx, lz, ly, ltF, ltR, lphi, la, lb, lload; public float[] lmix; public string toolKey, active;
        public float ex, ez, eyaw, esw, ebA, esR, ebR, eload; public float[] emix;
        public Game.PitState pit; public float[] plantLoad; public float[][] plantMix;
        public List<ItemSave> items = new List<ItemSave>(); public List<ToolSave> tools = new List<ToolSave>();
        // Skogsskiftet: which trees are felled and marked, every log, the bunk, the piles, the cutting areas
        public byte[] fAlive, fMark; public List<LogSave> logs = new List<LogSave>(); public int[] bunk, piles; public List<Game.Trakt> trakts = new List<Game.Trakt>();
        public Game.RurSave rur;
        public Game.BlowerSave blower;
        public string loaderSnowTool,loaderModel;
        public ParkedLoaderSave parkedLoader,falkenParking;
        public string parkedLoaderModel,falkenParkingModel;
        public ItemSave loaderHeld;
        public int loaderSignal;
        public bool hasLoaderFleet,loaderRunning,loaderBucketFloat,loaderPlowFloat,loaderBlowerFloat;
        public float loaderSpin,loaderRpm,loaderPitch,loaderRollF,loaderRollR;
        public int shelteredSnowVersion;
        public float loaderChuteAngle, loaderBlowerBuffer;
        public float[] bladeSnow;
        public Vector2[] drySnowPacked;
        public DrySnow.SnowGridSimulation.Carry drySnowCarry,dryHelperCarry;
        public int bladeDirection;
        public int snowShiftNumber;
        public float snowShiftClock;
        public float coworkerDistance, coworkerWork;
        public float[] coworkerSnow;
        public int coworkerBladeDirection, coworkerPlanVersion;
        public int[] coworkerServiced;
        public string[] workLightsOff, beaconsOff;
        public float bladeAngle;
        public bool hasBladeAngle;
        public int fNextId, fFelled; public float fEarned; public float[] fDelivered; public float[] harvS, fwdS;
        public Dictionary<string, int> gears;
    }
    [System.Serializable] public class ItemSave { public string kind; public float x, z, y, sx, sy, sz, yaw; }
    [System.Serializable] public class LogSave { public float x, z, y, yaw, len, dia; public int kind, trakt, state; public float ax = float.NaN, az = float.NaN, pyaw = float.NaN; }
    [System.Serializable] public class ToolSave { public string key; public float x, z, yaw; }

    public static class Save
    {
        public static string PathFor(string scn)
        {
            string dir = Boot.Arg("-save-dir", Application.persistentDataPath);
            return Path.Combine(dir, $"save_{scn}.bin");
        }
        public static bool Exists(string scn) => File.Exists(PathFor(scn));
        public static void Delete(string scn) { if (Exists(scn)) File.Delete(PathFor(scn)); }

        public static void Write(Game G)
        {
            G.SettleBucketBow();
            if (!G || !G.ready) return;
            try
            {
                var c = G.MakeCore();
                string path = PathFor(G.SCN);
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                string temporary=path+".tmp";
                try
                {
                    using (var fs=File.Create(temporary))
                    {
                        using(var gz=new GZipStream(fs,System.IO.Compression.CompressionLevel.Fastest,true))
                        using(var w=new BinaryWriter(gz))
                        {
                            var json=JsonUtility.ToJson(new Wrap { core=c, plantMixFlat=Flat(c.plantMix), gearKeys=new List<string>(c.gears.Keys), gearVals=new List<int>(c.gears.Values) });
                            w.Write(json);
                            Arr(w,G.h);Arr(w,G.hMin);w.Write(G.mat.Length);w.Write(G.mat);Arr(w,G.dist);
                        }
                        fs.Flush(true);
                    }
                    if(File.Exists(path))File.Replace(temporary,path,null);
                    else File.Move(temporary,path);
                }
                finally { if(File.Exists(temporary))File.Delete(temporary); }
            }
            catch (System.Exception e) { Debug.LogWarning("save: " + e.Message); }
        }
        [System.Serializable] class Wrap { public SaveCore core; public float[] plantMixFlat; public List<string> gearKeys; public List<int> gearVals; }
        static float[] Flat(float[][] a) { if (a == null) return new float[0]; var l = new List<float>(); foreach (var r in a) l.AddRange(r); return l.ToArray(); }
        static void Arr(BinaryWriter w, float[] a) { w.Write(a.Length); var b = new byte[a.Length * 4]; System.Buffer.BlockCopy(a, 0, b, 0, b.Length); w.Write(b); }
        static float[] RArr(BinaryReader r) { int n = r.ReadInt32(); var b = r.ReadBytes(n * 4); var a = new float[n]; System.Buffer.BlockCopy(b, 0, a, 0, b.Length); return a; }

        public class Loaded { public SaveCore core; public float[] h, hMin, dist; public byte[] mat; }
        public static Loaded Read(string scn)
        {
            try
            {
                using var fs = File.OpenRead(PathFor(scn));
                using var gz = new GZipStream(fs, CompressionMode.Decompress);
                using var r = new BinaryReader(gz);
                var wrap = JsonUtility.FromJson<Wrap>(r.ReadString());
                var c = wrap.core; c.gears = new Dictionary<string, int>();
                for (int i = 0; i < wrap.gearKeys.Count; i++) c.gears[wrap.gearKeys[i]] = wrap.gearVals[i];
                int nm = Game.MATS.Length; if (wrap.plantMixFlat != null && wrap.plantMixFlat.Length > 0) { int np = wrap.plantMixFlat.Length / nm; c.plantMix = new float[np][]; for (int p = 0; p < np; p++) { c.plantMix[p] = new float[nm]; System.Array.Copy(wrap.plantMixFlat, p * nm, c.plantMix[p], 0, nm); } }
                var L = new Loaded { core = c, h = RArr(r), hMin = RArr(r) };
                int n = r.ReadInt32(); L.mat = r.ReadBytes(n); L.dist = RArr(r);
                return L;
            }
            catch (System.Exception e) { Debug.LogWarning("load: " + e.Message); return null; }
        }
    }
}
