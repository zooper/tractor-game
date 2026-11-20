using System.Collections.Generic;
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
            if (kb.escapeKey.wasPressedThisFrame) { Menu.Pause(); return; }
            if (kb.cKey.wasPressedThisFrame) camMode = camMode == "chase" ? "cab" : "chase";
            for (int g = 1; g <= 4; g++) if (kb[(Key)((int)Key.Digit1 + g - 1)].wasPressedThisFrame) gearOf[active] = g;
            if (kb.tKey.wasPressedThisFrame) { ApplyTime((timeIdx + 1) % 3); pit.manualLight = true; }
            if (kb.xKey.wasPressedThisFrame) SwitchMachine();
            if (kb.bKey.wasPressedThisFrame && active == "loader" && PIT) toolAction();
            if (kb.hKey.wasPressedThisFrame && PIT) { if (canEndDay) showSummary(); else sendOff(); }
            if (kb.gKey.wasPressedThisFrame) { gradeView = !gradeView; dirtyAll(); Toast(gradeView ? "Visar material: grönt rätt, rött blandat" : "Vanlig vy", 1.4f); }
            var p = Gamepad.current;
            if (p != null)
            {
                if (p.rightStickButton.wasPressedThisFrame) camMode = camMode == "chase" ? "cab" : "chase";
                if (p.buttonNorth.wasPressedThisFrame) SwitchMachine();
                if (p.buttonSouth.wasPressedThisFrame && active == "loader" && PIT && !Hud.I.Blocking) toolAction();
                if (p.buttonWest.wasPressedThisFrame && PIT) { if (canEndDay) showSummary(); else sendOff(); }
                if (p.dpad.up.wasPressedThisFrame) gearOf[active] = Mathf.Min(4, gearOf[active] + 1);
                if (p.dpad.down.wasPressedThisFrame) gearOf[active] = Mathf.Max(1, gearOf[active] - 1);
            }
        }
        void SwitchMachine()
        {
            active = active == "loader" ? "exc" : "loader"; camYaw = null;
            Toast(active == "exc" ? "Grävmaskin" : "Hjullastare", 1.0f);
        }
        void HudTick()
        {
            var H = Hud.I; if (H == null) return;
            if (PIT) foreach (var V in fleet)
                {
                    if (V.state == "leaving") { H.HideTag(V); continue; }
                    string t = V.order.item != null ? $"{V.order.cust} · {vCount(V)}/{V.order.count} {ITEMS[V.order.item].n.ToLower()}" : $"{V.order.cust} · {vTonnes(V):0.0} / {V.order.t:0.0} t {MATS[V.order.m].shortName}";
                    H.Tag(V, t, new Vector3(V.x, heightAt(V.x, V.z) + 4.2f, V.z), cam);
                }
            foreach (var V in tagged) if (!fleet.Contains(V)) H.Untag(V);
            tagged.Clear(); tagged.AddRange(fleet);
            if (++hudFrame % 6 != 0) return;
            if (active == "loader")
            {
                var T = tools != null ? tools[toolKey] : null;
                H.SetMachine("Hjullastare" + (T != null && toolKey != "bucket" ? " · " + T.name.ToLower() : ""));
                if (loader.tool == "forks") H.SetFill("Gafflarna", held != null ? $"{(held.kind == "bag" ? "Storsäck" : "Stenblock")} · {held.w:0.0} t" : "tomma", held != null ? 1 : 0);
                else H.SetFill("Skopan", $"{loader.load:0.00} m³ · {tonnesOf(loader.mix):0.0} t", loader.load / loader.cap);
            }
            else { H.SetMachine("Grävmaskin"); H.SetFill("Skopan", $"{exc.load:0.00} m³ · {tonnesOf(exc.mix):0.0} t", exc.load / EXC_CAP); }
            H.SetGear(gearOf[active]);
            if (PIT)
            {
                var F = pitFocus();
                H.SetStats(new[] { ($"Dag {pit.day}", $"{clockText()} · {TIMES_DIRT[timeIdx].name}"), ("Order", F != null ? orderShort(F.order) : pit.closed ? "produktionsdag" : "nästa kund..."), ("Kunder", pit.served.ToString()),
                    ("På flaket", F != null && F.state == "parked" ? (F.order.item != null ? $"{vCount(F)} / {F.order.count}" : $"{vTonnes(F):0.0} / {F.order.t:0.0} t") : "—"), ("Intjänat", kr(pit.earned)) });
                if (hudFrame % 30 == 0)
                {
                    var st = stockByMat(true); string[] sub = { "", "sorteringen", "sorteringen", "krossen", "krossen", "sorteringen", "brytväggen" };
                    var rows = new List<(string, string, float, string)>();
                    foreach (var m in new[] { 1, 2, 3, 4, 5, 6 }) { float t = st[m] * rhoOf(m); rows.Add((MATS[m].shortName, sub[m], t / (m == 6 ? 560 : 250), $"{Mathf.RoundToInt(t)} t")); }
                    H.Stock(rows);
                }
            }
        }
        readonly List<Veh> tagged = new List<Veh>();
    }
}
