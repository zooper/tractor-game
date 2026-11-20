using System.Collections;
using System.IO;
using UnityEngine;

namespace Backlot
{
    // The one object in the scene. It makes the interface and starts the game: the start screen, or straight into
    // a map with -map NAME on the command line. -autotest NAME runs a scripted test (AutoTest.cs) and quits.
    public class Boot : MonoBehaviour
    {
        public static string Arg(string name, string def = null)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return def;
        }
        public static bool Flag(string name) { foreach (var a in System.Environment.GetCommandLineArgs()) if (a == name) return true; return false; }

        void Start()
        {
            Application.targetFrameRate = 120;
            Settings.Apply();
            Hud.Make();
            var test = Arg("-autotest");
            var map = Arg("-map") ?? (test != null ? "dirt" : null);
            if (map != null) StartMap(map);
            else Menu.Show();
            if (test != null) gameObject.AddComponent<AutoTest>().Run(test);
        }

        public static Game StartMap(string scn, bool cont = false)
        {
            if (Game.I) Destroy(Game.I.gameObject);
            var go = new GameObject("Game"); var g = go.AddComponent<Game>();
            g.Begin(scn, cont);
            return g;
        }
    }
}
