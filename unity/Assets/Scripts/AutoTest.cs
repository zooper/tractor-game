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
            Log($"fps {1f / Time.smoothDeltaTime:F0}");
            Log("DONE");
            Application.Quit(0);
        }
    }
}
