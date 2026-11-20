using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Backlot.U;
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
            if (kb.mKey.wasPressedThisFrame) ToggleCabRadio();
            if (kb.uKey.wasPressedThisFrame) ToggleMachineLight(false);
            if (kb.yKey.wasPressedThisFrame || (SNOW && kb.fKey.wasPressedThisFrame)) ToggleMachineLight(true);
            if (kb.bKey.wasPressedThisFrame && active == "loader" && PIT) toolAction();
            if (kb.bKey.wasPressedThisFrame && active == "harv") harvAction();
            if (kb.bKey.wasPressedThisFrame && active == "loader" && RURAL) coneAction();
            if (kb.bKey.wasPressedThisFrame && active == "blower") ToggleBlower();
            if (kb.bKey.wasPressedThisFrame && active == "salt") { saltTruck.on = !saltTruck.on; Toast(saltTruck.on ? "Spridaren på" : "Spridaren av", 1.1f); }
            if (kb.bKey.wasPressedThisFrame && active == "loader" && SNOW) CycleSnowTool();
            if (kb.hKey.wasPressedThisFrame && SNOW && shift.started && !shift.over) endShift();
            if (kb.bKey.wasPressedThisFrame && active == "lorry") { lorry.spread = !lorry.spread; Toast(lorry.spread ? $"Spridaren på · fyller till {Mathf.RoundToInt(lorry.layer * 100)} cm över vägen" : "Spridaren av", 1.5f); }
            if (kb.bKey.wasPressedThisFrame && active == "fwd") fwdAction();
            if (kb.hKey.wasPressedThisFrame && PIT) { if (canEndDay) showSummary(); else sendOff(); }
            if (kb.pKey.wasPressedThisFrame) Hud.I.bigMapOpen = !Hud.I.bigMapOpen;
            if (kb.gKey.wasPressedThisFrame) { gradeView = !gradeView; dirtyAll(); Toast(gradeView ? "Visar material: grönt rätt, rött blandat" : "Vanlig vy", 1.4f); }
            var p = Gamepad.current;
            if (p != null)
            {
                if (p.rightStickButton.wasPressedThisFrame) camMode = camMode == "chase" ? "cab" : "chase";
                if (p.buttonNorth.wasPressedThisFrame) SwitchMachine();
                if (p.buttonSouth.wasPressedThisFrame && active == "loader" && PIT && !Hud.I.Blocking) toolAction();
                if (p.buttonSouth.wasPressedThisFrame && !Hud.I.Blocking && RURAL && active == "loader") coneAction();
                if (p.buttonSouth.wasPressedThisFrame && !Hud.I.Blocking) { if (active == "harv") harvAction(); else if (active == "fwd") fwdAction(); else if (active == "blower") ToggleBlower(); else if (SNOW && active == "loader") CycleSnowTool(); }
                if (p.buttonWest.wasPressedThisFrame && PIT) { if (canEndDay) showSummary(); else sendOff(); }
                if (p.dpad.up.wasPressedThisFrame) gearOf[active] = Mathf.Min(4, gearOf[active] + 1);
                if (p.dpad.down.wasPressedThisFrame) gearOf[active] = Mathf.Max(1, gearOf[active] - 1);
            }
        }
        void SwitchMachine()
        {
            var order = SNOW ? new[] { "loader", "salt", "blower" } : FOREST ? new[] { "harv", "fwd", "loader", "exc" } : RURAL ? new[] { "loader", "lorry", "exc" } : new[] { "loader", "exc" };
            active = order[(System.Array.IndexOf(order, active) + 1) % order.Length]; camYaw = null;
            Toast(MachineName(), 1.0f);
        }
        void CycleSnowTool()
        {
            if (loader.tool == "bucket" && loader.load > .001f) { Toast("Töm skopan först", 1.2f); return; }
            SetSnowTool(loader.tool == "plow" ? "bucket" : loader.tool == "bucket" ? "blower" : "plow");
            Toast(loader.tool == "plow" ? "Plogblad" : loader.tool == "bucket" ? "Skopa" : "Monterad snöslunga", 1.2f);
        }
        void ToggleBlower() { blower.on = !blower.on; Toast(blower.on ? "Snöslungan på" : "Snöslungan av", 1.1f); }
        string MachineName() => active == "blower" ? "Snöslunga" : active == "salt" ? "Saltbil" : active == "lorry" ? "Lastbil med spridare" : active == "harv" ? "Skördare" : active == "fwd" ? "Skotare" : active == "exc" ? "Grävmaskin" : "Hjullastare";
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
            UpdateMarkers(); H.UpdateMap(this);
            if (active == "blower") { H.SetMachine(MachineName()); H.SetFill("Utkastet", $"{Mathf.RoundToInt(blower.chuteAngle * Mathf.Rad2Deg)}° · {(blower.on ? "på" : "av")}", blower.buffer / .75f); }
            else if (active == "salt") { H.SetMachine(MachineName()); H.SetFill("Saltet", $"{saltTruck.load:0.0} / {SALT_CAP:0} t · bredd {saltTruck.width:0} m{(saltTruck.on ? " · sprider" : "")}", saltTruck.load / SALT_CAP); }
            else if (active == "lorry") { H.SetMachine(MachineName()); H.SetFill("Flaket", $"{lorry.load:0.0} / {LORRY_CAP:0} m³ · lager {Mathf.RoundToInt(lorry.layer * 100)} cm{(lorry.spread ? " · sprider" : "")}", lorryFill()); }
            else if (FMc != null)
            {
                H.SetMachine(MachineName());
                if (active == "harv") H.SetFill("Skördaraggregat", $"Kran {harv.crane.reach:0.0} m", harv.crane.reach / (harv.crane.L1 + harv.crane.L2));
                else H.SetFill("Lasset", $"{fwdLoadVol():0.0} m³ · {fwd.load.Count} stockar · {Mathf.RoundToInt(bunkFill() * 100)} %", bunkFill());
            }
            else if (active == "loader")
            {
                var T = tools != null ? tools[toolKey] : null;
                H.SetMachine("Hjullastare" + (T != null && toolKey != "bucket" ? " · " + T.name.ToLower() : ""));
                if (loader.tool == "plow") H.SetFill("Plogbladet", $"vinkel {Mathf.RoundToInt(plowAng * 57.3f)}° · {(plowRest ? "på vägen" : "lyft")}", plowRest ? 1 : 0);
                else if (loader.tool == "blower") H.SetFill("Snöslungan", $"utkast {Mathf.RoundToInt(loaderChuteAngle * Mathf.Rad2Deg)}°", loaderBlowerBuffer / LoaderBlowerCapacity);
                else if (SNOW) H.SetFill("Snö i skopan", $"{loader.load:0.00} m³", loader.load / loader.cap);
                else if (loader.tool == "forks") H.SetFill("Gafflarna", held != null ? $"{(held.kind == "bag" ? "Storsäck" : "Stenblock")} · {held.w:0.0} t" : "tomma", held != null ? 1 : 0);
                else H.SetFill("Skopan", $"{loader.load:0.00} m³ · {tonnesOf(loader.mix):0.0} t", loader.load / loader.cap);
            }
            else { H.SetMachine("Grävmaskin"); H.SetFill("Skopan", $"{exc.load:0.00} m³ · {tonnesOf(exc.mix):0.0} t", exc.load / EXC_CAP); }
            H.SetGear(gearOf[active]);
            if (SNOW)
            {
                int c = Mathf.FloorToInt(shift.clock);
                H.SetStats(new[] { (VILLAGE ? "Kvarnby" : "Paulus Hook", $"pass {shift.n} · {c / 60 % 24:00}:{c % 60:00}"), ("Plogat", $"{Mathf.RoundToInt(streetsCleared() * 100)} % av gatorna"), ("Flyttat", $"{moved:0} m³"), ("Intjänat", kr(shift.earned)) });
            }
            if (RURAL)
            {
                var J = nearestJob(); var S = season();
                H.SetStats(new[] { ("Granbacka", $"Dag {rur.day} · {S.n} {dayInSeason()}/{SEASON_DAYS} · {WXN[rur.wx]}"), ("Jobb", J != null ? $"{jobName(J)} · {Mathf.RoundToInt(J.prog * 100)} % · {jobNext(J)}" : "inga"), ("Klara", rur.doneAll.ToString()), ("Intjänat", kr(rur.earned)) });
                if (hudFrame % 30 == 0)
                {
                    var rows = new List<(string, string, float, string)>();
                    foreach (var j in rur.jobs.OrderBy(j => hypot(j.x - loader.x, j.z - loader.z))) rows.Add((jobName(j), "", j.prog, $"{kr(j.pay)} · {hypot(j.x - loader.x, j.z - loader.z):0} m"));
                    H.Stock(rows, "Jobb");
                }
                foreach (var j in rur.jobs) H.Tag(j, $"{jobName(j)} · {Mathf.RoundToInt(j.prog * 100)} %", new Vector3(j.x, heightAt(j.x, j.z) + 3, j.z), cam, true);
                foreach (var j in taggedJobs) if (!rur.jobs.Contains(j)) H.Untag(j);
                taggedJobs.Clear(); taggedJobs.AddRange(rur.jobs);
            }
            if (FOREST)
            {
                var Tk = traktOf(Me().x, Me().z);
                H.SetStats(new[] { ("Skogsskiftet", $"{fst.felled} fällda"), ("Trakt", Tk != null ? traktName(Tk) : "—"), ("På avlägget", $"{fst.delivered[0]:0.0} m³ timmer · {fst.delivered[1]:0.0} m³ massa"), ("Intjänat", kr(fst.earned)) });
                if (hudFrame % 30 == 0)
                {
                    var rows = new List<(string, string, float, string)>();
                    foreach (var T in fst.trakts) rows.Add((traktName(T), "", T.total > 0 ? 1 - (float)T.left / T.total : 0, $"{T.left} kvar · {hypot(T.x - Me().x, T.z - Me().z):0} m"));
                    H.Stock(rows, "Trakter");
                }
            }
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
        readonly List<Job> taggedJobs = new List<Job>();
    }
}
