using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // The gravel pit's business (Björkåsens grustag): customers come in over the weighbridge with an order (so many
    // tonnes of one product, or a few boulders or big bags), drive to that pile and wait; you load them, and they pay
    // by the weight that left, if the load is clean. Two plants turn naturgrus into products. The day runs 07:00 to
    // 16:00 with a morning rush and a summary. Ported from index.html's gravel pit sections.
    public partial class Game
    {
        public class Cust { public string n; public int[] m; public string[] v, it; }
        static readonly Cust[] CUSTOMERS = {
            new Cust { n = "Åkeri Lindqvist", m = new[] { 3, 4, 5 }, v = new[] { "tipper", "big" } }, new Cust { n = "Bergströms Mark", m = new[] { 3, 6, 2 }, v = new[] { "small", "tipper" } },
            new Cust { n = "Holm & Son Bygg", m = new[] { 1, 2, 4 }, v = new[] { "small", "tipper" } }, new Cust { n = "Sjöbergs Trädgård", m = new[] { 1, 2 }, v = new[] { "small" }, it = new[] { "boulder", "bag" } },
            new Cust { n = "Anläggning Väst", m = new[] { 3, 5, 6 }, v = new[] { "tipper", "big" } }, new Cust { n = "Kommunens gatukontor", m = new[] { 2, 3, 4 }, v = new[] { "small", "tipper" } },
            new Cust { n = "Dahlbergs Schakt", m = new[] { 6, 3 }, v = new[] { "big", "tipper" } }, new Cust { n = "Ängens ridklubb", m = new[] { 1 }, v = new[] { "small" } }, new Cust { n = "Nordgrus Transport", m = new[] { 4, 5, 3 }, v = new[] { "big" } },
        };
        static readonly Cust[] PRIVATE = {
            new Cust { n = "Familjen Nilsson", m = new[] { 1, 4 }, it = new[] { "bag" } }, new Cust { n = "Grannen Bosse", m = new[] { 2, 1 } }, new Cust { n = "Kolonilotten Solbacken", m = new[] { 1, 2 }, it = new[] { "bag" } },
            new Cust { n = "Villa Ekbacken", m = new[] { 4, 1 }, it = new[] { "boulder", "bag" } }, new Cust { n = "Sommarstugan vid sjön", m = new[] { 1, 6 } }, new Cust { n = "Lisa Ek, ny uppfart", m = new[] { 4, 3, 2 } },
            new Cust { n = "Pelle i Backa", m = new[] { 6, 1 }, it = new[] { "boulder" } },
        };
        class VehDef { public float lo, hi, fill, step; public string what; }
        static readonly Dictionary<string, VehDef> VEH = new Dictionary<string, VehDef> {
            { "car", new VehDef { lo = 0.4f, hi = 1.6f, fill = 0.45f, step = 0.1f, what = "bil med släp" } }, { "small", new VehDef { lo = 3.5f, hi = 8, fill = 1, step = 0.5f, what = "liten tippbil" } },
            { "tipper", new VehDef { lo = 7, hi = 13, fill = 1, step = 0.5f, what = "tippbil" } }, { "big", new VehDef { lo = 12, hi = 17, fill = 1, step = 0.5f, what = "fyraxlig tippbil" } } };
        static readonly int[] CAB_COLORS = { 0xa9472f, 0xe6e3da, 0x2f5b8f, 0x3f6b3a, 0xd9a520, 0x2a2c2f, 0xc2581f };
        static readonly int[] CAR_COLORS = { 0x8a9aa6, 0x2f4e7a, 0x7a2626, 0x2b2d30, 0xd8d8d2, 0x4d6b4a };
        class ItemDef { public string n, one, many; public int price; }
        static readonly Dictionary<string, ItemDef> ITEMS = new Dictionary<string, ItemDef> {
            { "boulder", new ItemDef { n = "Stenblock", price = 450, one = "stenblock", many = "stenblock" } }, { "bag", new ItemDef { n = "Storsäck sand", price = 520, one = "storsäck sand", many = "storsäckar sand" } } };

        public class Order { public string cust, v, item; public int m, count, col; public float t; }
        [System.Serializable] public class DayStats { public int served, items, refused, gaveUp, nAcc, spills, boulders; public float tonnes, tips, earned, err, made; public bool closed; }
        [System.Serializable] public class PitState
        {
            public float earned; public int served, refused, gaveUp, day = 1, paidDay; public string lastCust = "";
            public float clock = 7 * 60, spawnT = 3; public DayStats dayStats = new DayStats();
            public bool summaryShown, manualLight, choose = true, closed, closedToast, eveningToast;
        }
        public PitState pit = new PitState();

        static string kr(float v) => $"{Mathf.RoundToInt(v):N0} kr".Replace(",", " ").Replace("\u00a0", " ");
        string orderText(Order O) => O.item != null ? $"{O.cust}: {O.count} {(O.count > 1 ? ITEMS[O.item].many : ITEMS[O.item].one)}" : $"{O.cust}: {O.t:0.0} t {MATS[O.m].n}";
        string orderShort(Order O) => O.item != null ? $"{O.count} × {ITEMS[O.item].n}" : $"{O.t:0.0} t {MATS[O.m].shortName}";
        static Pile yardPile() => PIT_PILES.First(p => p.item);
        static Pile pileOf(int m) => PIT_PILES.First(p => !p.item && p.m == m);
        static Pile orderPile(Order O) => O.item != null ? yardPile() : pileOf(O.m);
        float tonnesOf(float[] mix) { float t = 0; for (int i = 1; i < mix.Length; i++) t += mix[i] * rhoOf(i); return t; }

        // what is in the yard, by material; noFace leaves out the pit face itself (naturgrus still in the ground)
        public float[] stockByMat(bool noFace = false)
        {
            var s = new float[MATS.Length];
            for (int k = 0; k < NV; k++) { float d = h[k] - hMin[k]; if (d > 0.02f && !(noFace && mat[k] == 6 && orig[k] - hMin[k] > 1)) s[mat[k]] += d * A; }
            return s;
        }

        T pick<T>(T[] a) => a[Mathf.Min(a.Length - 1, (int)(rnd() * a.Length))];
        Order newOrder()
        {
            var busy = new HashSet<Pile>(fleet.Select(V => orderPile(V.order)));
            var stock = stockByMat();
            int free(string kind) => pitItems.Count(i => i.kind == kind && i.state == "ground");
            for (int tries = 0; tries < 12; tries++)
            {
                bool priv = rnd() < 0.35f; var C = pick(priv ? PRIVATE : CUSTOMERS);
                if (C.n == pit.lastCust || fleet.Any(V => V.order.cust == C.n)) continue;
                string v = priv ? "car" : pick(C.v); var Vh = VEH[v]; var bed = bodyBed(v);
                int col = v == "car" ? pick(CAR_COLORS) : pick(CAB_COLORS);
                if (C.it != null && rnd() < 0.45f && !busy.Contains(yardPile()))
                {
                    string item = pick(C.it); int max = v == "car" ? 1 : item == "bag" ? 3 : 4, have = free(item);
                    if (have >= 1) { pit.lastCust = C.n; return new Order { cust = C.n, v = v, item = item, count = Mathf.Max(1, Mathf.Min(have, 1 + (int)(rnd() * max))), col = col }; }
                }
                float cap(int m) => Mathf.Min(Vh.hi, bed.area * Vh.fill * MATS[m].rho);
                var options = C.m.Where(m => stock[m] > cap(m) / MATS[m].rho * 1.2f && !busy.Contains(pileOf(m))).ToArray();
                if (options.Length == 0) options = new[] { 1, 2, 3, 4, 5, 6 }.Where(m => stock[m] > 4 && !busy.Contains(pileOf(m))).ToArray();
                if (options.Length == 0) continue;
                int mm = pick(options);
                float t = Mathf.Max(Vh.lo, Mathf.Round((Vh.lo + rnd() * (cap(mm) - Vh.lo)) / Vh.step) * Vh.step);
                pit.lastCust = C.n;
                return new Order { cust = C.n, m = mm, t = Mathf.Round(t * 10) / 10, col = col, v = v };
            }
            return null;
        }

        // ---- the fleet: up to three customers at a time, each at its own pile ----
        public class Veh
        {
            public Body body; public Order order; public float[] cargo = new float[MATS.Length]; public List<Item> items = new List<Item>();
            public float load, v = 8, yaw = Mathf.PI, x, z, lastHit = -99; public string state = "arriving"; public List<Vector2> path; public int seg;
            public bool warned, sendOff; public float? waitFrom;
        }
        public readonly List<Veh> fleet = new List<Veh>();
        static Vector2 vLocal(Veh V, float x, float z) { float dx = x - V.x, dz = z - V.z, c = Mathf.Cos(V.yaw), s = Mathf.Sin(V.yaw); return new Vector2(dx * c - dz * s, dx * s + dz * c); }
        float vTonnes(Veh V) => tonnesOf(V.cargo);
        int vCount(Veh V) => V.items.Count(i => i.kind == V.order.item);

        public Order TestOrder() { pit.lastCust = ""; return newOrder(); }
        public void TestSpawn(Order O) => spawnVehicle(O);
        Veh spawnVehicle(Order keep = null)
        {
            var O = keep ?? newOrder(); if (O == null) return null;
            var body = getBody(O.v); var p = orderPile(O);
            var V = new Veh { body = body, order = O, path = pitRoute(p, false) };
            V.x = V.path[0].x; V.z = V.path[0].y;
            body.SetCabColor(O.col);
            fleet.Add(V);
            bool small = O.v == "car" && O.item == null;
            Toast($"{orderText(O)} ({VEH[O.v].what}). På väg till {(p.item ? "sten- och säckupplaget" : $"högen med {MATS[O.m].shortName}")}, {p.where}{(small ? ". Tippa försiktigt: en skopa grus väger långt över 2 t" : "")}", 5);
            return V;
        }
        float lastWaitHorn;
        bool vehBlocked(Veh V)
        {
            float fx = Mathf.Sin(V.yaw), fz = Mathf.Cos(V.yaw);
            bool hit(float ox, float oz, float r) { float dx = ox - V.x, dz = oz - V.z, ahead = dx * fx + dz * fz, side = Mathf.Abs(dx * fz - dz * fx); return ahead > 0 && ahead < 9 + r && side < 2.6f + r; }
            if (hit(loader.x, loader.z, 0.6f) || (exc != null && hit(exc.x, exc.z, 0.6f))) { if (time - lastWaitHorn > 5) { lastWaitHorn = time; Sfx.Clang(0.05f); } return true; }
            foreach (var W in fleet) if (W != V && hit(W.x, W.z, 0) && (W.state == "parked" || W.state == "tipping" || Mathf.Cos(W.yaw - V.yaw) > 0.5f)) return true;
            return false;
        }
        float lastSpillToast = -99;
        bool spillAhead(Veh V)
        {
            foreach (var d in new[] { 2.5f, 5f })
            {
                float x = V.x + Mathf.Sin(V.yaw) * d, z = V.z + Mathf.Cos(V.yaw) * d;
                if (Mathf.Abs(x) > HALF - 1 || Mathf.Abs(z) > HALF - 1) continue;
                int k = Mathf.RoundToInt((z + HALF) / CS) * ROW + Mathf.RoundToInt((x + HALF) / CS);
                if (kind[k] == 1 && h[k] - hMin[k] > 0.12f)
                {
                    if (time - lastSpillToast > 40) { lastSpillToast = time; Toast("Spillt grus på transportvägen bromsar bilarna. Skrapa bort det", 3.2f); pit.dayStats.spills++; }
                    return true;
                }
            }
            return false;
        }

        // the order is done (or sent off with H): check, pay, drive off
        void finishOrder(Veh V, bool gaveUp = false)
        {
            var O = V.order; var D = pit.dayStats; V.sendOff = false;
            float pay = 0; string msg;
            if (O.item != null)
            {
                int n = Mathf.Min(vCount(V), O.count); pay = n * ITEMS[O.item].price;
                msg = gaveUp ? $"{O.cust} tröttnade på att vänta och åkte med {n} av {O.count}" : n < O.count ? $"{n} av {O.count} lastade" : "Allt lastat";
                D.items += n;
            }
            else
            {
                float W = vTonnes(V), good = V.cargo[O.m] * rhoOf(O.m), purity = W > 0 ? good / W : 0;
                if (W > 0 && purity < 0.95f && !gaveUp)
                {
                    pit.refused++; D.refused++;
                    Toast($"{O.cust} tar inte emot det: {Mathf.RoundToInt((1 - purity) * 100)}% av lasset är inte {MATS[O.m].shortName}. Tippar ur", 4.2f);
                    V.state = "tipping"; return;
                }
                float paid = purity >= 0.95f ? Mathf.Min(W, O.t) : 0;
                pay = Mathf.Round(paid * MATS[O.m].price * (purity >= 0.99f ? 1 : 0.9f));
                float diff = W - O.t;
                msg = gaveUp ? $"{O.cust} tröttnade på att vänta och åkte med {W:0.0} av {O.t:0.0} t"
                    : diff > O.t * 0.05f ? $"Överlastat med {diff.ToString(diff < 1 ? "0.00" : "0.0")} t, betalt för {O.t:0.0} t" : diff < -O.t * 0.03f ? $"{(-diff).ToString(diff > -1 ? "0.00" : "0.0")} t för lite" : "Mitt i prick";
                D.tonnes += paid; if (!gaveUp && W > 0) { D.err += Mathf.Abs(diff) / O.t; D.nAcc++; }
            }
            float tip = 0;
            if (!gaveUp && pay > 0 && (O.item != null ? vCount(V) >= O.count : Mathf.Abs(vTonnes(V) - O.t) <= O.t * 0.03f)) tip = Mathf.Max(50, Mathf.Round(pay * 0.1f / 10) * 10);
            pit.earned += pay + tip; D.earned += pay + tip; D.tips += tip;
            if (gaveUp) { pit.gaveUp++; D.gaveUp++; } else if (pay > 0) { pit.served++; D.served++; }
            Toast($"{msg}{(pay > 0 ? $" · +{kr(pay)}" : "")}{(tip > 0 ? $" · dricks {tip:0} kr" : "")}", 3.8f);
            V.state = "leaving"; V.path = pitRoute(orderPile(O), true); V.seg = 0; V.v = 0;
        }

        // move along the current route; returns the distance still to go
        static float driveRoute(ref float x, ref float z, ref float yaw, ref int seg, List<Vector2> path, float v, float dt)
        {
            float step = v * dt;
            while (step > 0 && seg < path.Count - 1)
            {
                var b = path[seg + 1]; float dx = b.x - x, dz = b.y - z, d = hypot(dx, dz);
                if (d < 1e-3f) { seg++; continue; }
                float want = Mathf.Atan2(dx, dz); yaw += wrap(want - yaw) * Mathf.Min(1, dt * 3);
                if (step >= d) { x = b.x; z = b.y; step -= d; seg++; } else { x += dx / d * step; z += dz / d * step; step = 0; }
            }
            float rem = 0, px = x, pz = z;
            for (int k = seg + 1; k < path.Count; k++) { rem += hypot(path[k].x - px, path[k].y - pz); px = path[k].x; pz = path[k].y; }
            return rem;
        }

        void updateFleet(float dt)
        {
            foreach (var V in fleet.ToArray())
            {
                var B = V.body; var O = V.order;
                if (V.state == "arriving" || V.state == "leaving")
                {
                    float top = B.speed;
                    if (spillAhead(V)) top = Mathf.Min(top, 2.5f);
                    if (vehBlocked(V)) V.v = 0; else V.v = Mathf.Min(top, V.v + 2.4f * dt);
                    if (V.state == "arriving" && V.seg >= V.path.Count - 2) { var t = V.path[V.path.Count - 1]; V.v = Mathf.Min(V.v, Mathf.Max(0.8f, hypot(t.x - V.x, t.y - V.z) * 0.45f)); }
                    float rem = driveRoute(ref V.x, ref V.z, ref V.yaw, ref V.seg, V.path, V.v, dt);
                    if (V.state == "arriving" && rem < 0.05f)
                    {
                        var p = orderPile(O); V.x = p.sx; V.z = p.sz; V.yaw = p.yaw; V.v = 0; V.state = "parked"; if (!V.waitFrom.HasValue) V.waitFrom = pit.clock;
                        Toast($"{O.cust} väntar {(p.item ? "vid sten- och säckupplaget" : $"vid högen med {MATS[O.m].shortName}")}", 2.6f);
                    }
                    else if (V.state == "leaving" && rem < 0.1f) { freeBody(V); fleet.Remove(V); continue; }
                }
                else if (V.state == "parked")
                {
                    bool settled = time - V.lastHit > 1.2f;
                    if (O.item != null ? settled && (vCount(V) >= O.count || (V.sendOff && V.items.Count > 0)) : settled && (vTonnes(V) >= O.t * 0.97f || (V.sendOff && vTonnes(V) > 0))) finishOrder(V);
                    else if (V.sendOff) { V.sendOff = false; Toast("Inget lastat än", 1.4f); }
                }
                else if (V.state == "tipping")
                {
                    // side-tip the refused load next to the pile
                    float vol = Mathf.Min(V.load, 1.8f * dt); var pk = drawMix(V.cargo, V.load, vol);
                    V.load -= vol;
                    int n = Mathf.Max(1, Mathf.RoundToInt(vol / 0.006f)); float c = Mathf.Cos(V.yaw), s = Mathf.Sin(V.yaw); var bd = B.bed;
                    for (int q = 0; q < n && parts.Count < MAXP; q++)
                    {
                        float lz = bd.z0 + 0.2f + rnd() * (bd.z1 - bd.z0 - 0.4f), lx = bd.hw + 0.1f;
                        parts.Add(new Clump { p = new Vector3(V.x + lx * c + lz * s, bd.floor + 0.6f + rnd() * 0.3f, V.z - lx * s + lz * c), v = new Vector3(c * (1.2f + rnd()), 0, -s * (1.2f + rnd())), vol = vol / n, r = rnd() * 6, m = pk() });
                    }
                    var (a0, a1, b0, b1) = relaxBox(V.x, V.z, 40); relaxOnce(true, a0, a1, b0, b1);
                    if (V.load <= 0.001f) { V.load = 0; System.Array.Clear(V.cargo, 0, V.cargo.Length); V.state = "parked"; V.warned = false; Toast($"Tomt igen. {orderText(O)}", 3.6f); }
                }
                B.Pose(V.x, heightAt(V.x, V.z) * 0.5f, V.z, V.yaw, V.v * dt, V.load, mixColor(V.cargo));
            }
            drawScale();
        }

        // a clump caught by something before it lands: a plant's hopper, a parked customer's bed
        bool CatchClump(Clump P)
        {
            if (lorry != null && P.vol > 0 && lorryCatch(P)) return true;
            if (!PIT) return false;
            if (crusherCatch(P)) { Sfx.hopper += P.vol; return true; }
            foreach (var V in fleet)
            {
                if (V.state != "parked") continue;
                var l = vLocal(V, P.p.x, P.p.z); var Bd = V.body.bed;
                if (Mathf.Abs(l.x) < Bd.hw && l.y > Bd.z0 && l.y < Bd.z1 && P.p.y <= Bd.floor + V.load / Bd.area * 0.85f)
                {
                    V.load += P.vol; moved += P.vol; Sfx.truck += P.vol;
                    V.cargo[P.m] += P.vol; V.lastHit = time;
                    var O = V.order;
                    if (!V.warned && (O.item != null || P.m != O.m)) { V.warned = true; Toast(O.item != null ? $"{O.cust} kom för {ITEMS[O.item].many}, inte grus" : $"Det där är {MATS[P.m].shortName}! {O.cust} vill bara ha {MATS[O.m].shortName}", 3.2f); }
                    return true;
                }
            }
            return false;
        }

        // the customer the HUD talks about: the waiting one nearest the loader, else the next to arrive
        Veh pitFocus()
        {
            Veh best = null; float bd = 1e9f;
            foreach (var V in fleet) if (V.state == "parked" || V.state == "tipping") { float d = hypot(V.x - loader.x, V.z - loader.z); if (d < bd) { bd = d; best = V; } }
            return best ?? fleet.FirstOrDefault(V => V.state == "arriving");
        }
        // H sends the waiting customer off with what they have
        void sendOff()
        {
            var V = pitFocus();
            if (V == null || V.state != "parked") { Toast("Ingen kund väntar", 1.4f); return; }
            V.sendOff = true;
        }

        // ---- the working day: 07:00 to 16:00, a morning rush, and a summary at closing ----
        const float DAY_RATE = 0.5f; // game minutes per real second
        string clockText() { int c = Mathf.FloorToInt(pit.clock); return $"{(c / 60) % 24:00}:{c % 60:00}"; }
        void updateDay(float dt)
        {
            if (pit.choose) { if (!Hud.I.HasPanel("day")) showDayChoice(); return; }
            pit.clock += dt * DAY_RATE;
            if (!pit.manualLight)
            {
                float c0 = pit.clock; int ix = c0 < 8 * 60 ? 1 : c0 < 15 * 60 + 15 ? 0 : c0 < 17 * 60 + 30 ? 1 : 2;
                if (ix != timeIdx) ApplyTime(ix);
            }
            float c = pit.clock; bool open = !pit.closed && c < 15 * 60 + 30;
            if (open)
            {
                pit.spawnT -= dt;
                if (pit.spawnT <= 0)
                {
                    float gap = (c < 8.5f * 60 ? 16 + rnd() * 12 : c < 14 * 60 ? 32 + rnd() * 26 : 26 + rnd() * 18) * Mathf.Sqrt(1 / DAY_RATE);
                    pit.spawnT = fleet.Count < 3 && spawnVehicle() != null ? gap : 6;
                }
            }
            else if (!pit.closedToast && !pit.closed) { pit.closedToast = true; Toast("15:30: grinden är stängd för nya kunder. Gör klart dem som är på gården", 3.6f); }
            bool evening = !open && fleet.Count == 0 && (pit.closed || c >= 16 * 60) && !pit.summaryShown;
            if (evening && !pit.eveningToast && !pit.closed) { pit.eveningToast = true; Toast("Gården är tom. Kvällen är din: städa, kör krossen och avsluta sedan dagen (H)", 4.2f); }
            canEndDay = evening;
            if (evening && c >= 22 * 60) showSummary();
        }
        bool canEndDay;
        void showDayChoice()
        {
            var st = stockByMat(true);
            var low = new[] { 1, 2, 3, 4, 5, 6 }.Where(m => st[m] * rhoOf(m) < 40).Select(m => MATS[m].shortName).ToArray();
            Hud.I.Panel("day", $"Dag {pit.day} · {clockText()}", new[] { low.Length > 0 ? $"Snart slut: {string.Join(", ", low)}." : "Alla högar har lager." }, null,
                ("Öppna för kunder", () => { pit.choose = false; pit.closed = false; pit.dayStats.closed = false; Toast($"Dag {pit.day}. Grinden är öppen", 2.4f); }, true),
                ("Produktionsdag (grinden stängd)", () => { pit.choose = false; pit.closed = true; pit.dayStats.closed = true; Toast("Produktionsdag: grinden hålls stängd. Gräv naturgrus i brytväggen, mata krossen och sorteringsverket, och avsluta dagen när du är klar", 5.2f); }, false));
        }
        void showSummary()
        {
            pit.summaryShown = true; canEndDay = false;
            var D = pit.dayStats; string acc = D.nAcc > 0 ? $"{100 - D.err / D.nAcc * 100:0.0}%" : "—";
            float profit = Mathf.Round(D.earned * 0.3f);
            if (pit.paidDay != pit.day) { pit.paidDay = pit.day; Profile.AddMoney(profit); }
            var st = stockByMat(true);
            var rows = new List<(string, string)>();
            if (!D.closed) rows.AddRange(new[] { ("Kunder", D.served.ToString()), ("Sålt grus", $"{D.tonnes:0.0} t"), ("Stenblock och säckar", D.items.ToString()), ("Lastningsprecision", acc), ("Avvisade lass", D.refused.ToString()), ("Dricks", kr(D.tips)), ("Intjänat i dag", kr(D.earned)), ("Vinst till kontot", kr(profit)) });
            rows.Add(("Genom verken", $"{D.made:0.0} m³"));
            foreach (var m in new[] { 1, 2, 3, 4, 5, 6 }) rows.Add((MATS[m].shortName, $"{Mathf.RoundToInt(st[m] * rhoOf(m))} t"));
            rows.Add(("Kontot", kr(Profile.Wallet)));
            Hud.I.Panel("summary", $"{(D.closed ? "Produktionsdag" : "Dag")} {pit.day} · Björkåsens grustag", null, rows, ("Nästa dag", nextDay, true));
            Save.Write(this);
        }
        void nextDay()
        {
            pit.day++; pit.clock = 7 * 60; pit.dayStats = new DayStats(); pit.spawnT = 2; pit.summaryShown = pit.manualLight = pit.closedToast = pit.eveningToast = pit.closed = false; pit.choose = true;
            // overnight the bag supplier tops the yard back up to six big bags of sand
            var Y = yardPile(); int bags = pitItems.Count(i => i.kind == "bag");
            for (int k = bags; k < 6; k++) addBag(Y.x - 3.5f + (k % 3) * 1.5f, Y.z + 3.2f + (k / 3) * 1.5f);
        }
    }
}
