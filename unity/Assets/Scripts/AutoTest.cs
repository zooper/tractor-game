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
                G.camOff = 2.2f; G.camPitch = 0.35f; G.camDist = 11; yield return new WaitForSeconds(1.5f); yield return Shot("side");
            }
            if (name == "pit" || name == "all")
            {
                // the morning: open the gate
                float w0 = Time.realtimeSinceStartup; while (!Hud.I.HasPanel("day") && Time.realtimeSinceStartup - w0 < 10) yield return null;
                yield return Shot("daychoice");
                Hud.I.Default(); Log($"gate open: choose {G.pit.choose} closed {G.pit.closed}");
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
            Log($"fps {1f / Time.smoothDeltaTime:F0}");
            Log("DONE");
            Application.Quit(0);
        }
    }
}
