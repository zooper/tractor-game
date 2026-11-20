using UnityEngine;
using UnityEngine.InputSystem;

namespace Backlot
{
    // One-press actions (the web version's press()): camera, gears, time of day; and the HUD refresh.
    public partial class Game
    {
        int hudFrame;
        void Keys()
        {
            var kb = Keyboard.current; if (kb == null || (Hud.I != null && Hud.I.Blocking)) return;
            if (kb.cKey.wasPressedThisFrame) camMode = camMode == "chase" ? "cab" : "chase";
            for (int g = 1; g <= 4; g++) if (kb[(Key)((int)Key.Digit1 + g - 1)].wasPressedThisFrame) gearOf[active] = g;
            if (kb.tKey.wasPressedThisFrame) ApplyTime((timeIdx + 1) % 3);
            var p = Gamepad.current;
            if (p != null)
            {
                if (p.rightStickButton.wasPressedThisFrame) camMode = camMode == "chase" ? "cab" : "chase";
                if (p.dpad.up.wasPressedThisFrame) gearOf[active] = Mathf.Min(4, gearOf[active] + 1);
                if (p.dpad.down.wasPressedThisFrame) gearOf[active] = Mathf.Max(1, gearOf[active] - 1);
            }
        }
        void HudTick()
        {
            var H = Hud.I; if (H == null || ++hudFrame % 6 != 0) return;
            H.SetMachine("Hjullastare");
            H.SetFill("Skopan", $"{loader.load:0.0} / {loader.cap:0.0} m³", loader.load / loader.cap);
            H.SetGear(gearOf[active]);
            H.SetStats(new[] { ("Grustaget", TIMES_DIRT[timeIdx].name), ("Flyttat", $"{moved:0.0} m³") });
        }
    }
}
