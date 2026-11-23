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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void SilenceLocalTests()
        {
            if(Flag("-silent-test")) AudioListener.volume=0;
        }

        void Start()
        {
            Application.targetFrameRate = 120;
            Settings.Apply();
            Hud.Make();
            if(Flag("-frame-probe"))gameObject.AddComponent<FrameProbe>();
            var test = Arg("-autotest");
            var map = test=="fleet-new"?null:Arg("-map") ?? (test != null ? "dirt" : null);
            if (map != null) StartMap(map, test is "winter-continue-read" or "winter-continue-result" or "volvo-continue" or "fleet-continue" or "fleet-migrate" or "literal-clock-continue" or "falken-continue",Flag("-volvo"));
            else Menu.Show();
            if (test != null) gameObject.AddComponent<AutoTest>().Run(test);
        }

        public static Game StartMap(string scn, bool cont = false,bool volvo=false)
        {
            if (Game.I) Destroy(Game.I.gameObject);
            var go = new GameObject("Game"); var g = go.AddComponent<Game>();
            g.Begin(scn,cont,volvo);
            return g;
        }
    }
}
