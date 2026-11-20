using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Backlot
{
    // The start screen: the game's name, a card for each map, New game and Continue, and the controls.
    // In game, Escape opens the pause menu (back to the start screen, or quit).
    public static class Menu
    {
        public static readonly (string id, string name, string desc, bool ready)[] MAPS = {
            ("dirt", "Grustaget", "Björkåsens grustag. Lasta kundernas bilar med rätt grus, mata krossen och sorteringsverket, gaffla stenblock och storsäckar.", true),
            ("rural", "Granbacka", "Grusvägar på landet: laga potthål och hjulspår åt kommunen, med koner, vägrus och årstider.", true),
            ("forest", "Skogsskiftet", "Skogsbruk med skördare och skotare. Fäll och kapa i trakterna, skota virket till avlägget.", true),
            ("village", "Kvarnby", "Snöröjning i en liten by: gator, trottoarer och isbanan, med saltbil och snöslunga.", false),
            ("snow", "Paulus Hook", "Snöstorm i Jersey City: ploga gatorna innan rusningen, salta och lasta bort snön.", false),
        };
        static VisualElement root; static string pickedMap = "dirt";

        public static void Show()
        {
            var H = Hud.I; if (H == null) return;
            Hide();
            root = new VisualElement(); root.style.position = Position.Absolute; root.style.left = root.style.right = root.style.top = root.style.bottom = 0;
            root.style.backgroundColor = (Color)new Color32(0x1b, 0x19, 0x14, 255); root.style.alignItems = Align.Center; root.style.justifyContent = Justify.Center;
            H.root.Add(root); H.blockers++;
            var title = Hud.L("BACKLOT LOADER", Hud.Bold, 54, Hud.Accent, root, false); title.style.letterSpacing = 3; title.style.marginBottom = 4;
            Hud.L("Välj ett jobb", Hud.Medium, 16, Hud.Ink, root, false).style.marginBottom = 18;
            var cards = Hud.Box(root, FlexDirection.Row); cards.style.flexWrap = Wrap.Wrap; cards.style.justifyContent = Justify.Center; cards.style.maxWidth = 1120;
            foreach (var m in MAPS)
            {
                var c = new Button(); c.style.width = 210; c.style.height = 168; c.style.flexDirection = FlexDirection.Column; c.style.alignItems = Align.FlexStart; c.style.justifyContent = Justify.FlexStart;
                c.style.marginLeft = c.style.marginRight = 6; c.style.marginBottom = 12; Hud.Pad(c, 14, 14); Hud.Round(c, 6);
                bool on = m.id == pickedMap;
                c.style.backgroundColor = m.id == "snow" || m.id == "village" ? (Color)new Color32(0x26, 0x30, 0x3a, 255) : m.id == "rural" || m.id == "forest" ? (Color)new Color32(0x25, 0x30, 0x1f, 255) : (Color)new Color32(0x2b, 0x26, 0x1d, 255);
                Hud.Border(c, on ? 2 : 1, on ? Hud.Accent : (Color)new Color32(0x5a, 0x50, 0x3d, 255)); c.style.borderBottomWidth = 4;
                var n = Hud.L(m.name.ToUpperInvariant(), Hud.Bold, 21, Hud.Accent, c, false); n.style.marginBottom = 6;
                var d = Hud.L(m.desc, Hud.Regular, 13, Hud.Ink, c, false); d.style.whiteSpace = WhiteSpace.Normal;
                if (!m.ready) { var s = Hud.L("KOMMER I UNITY-VERSIONEN", Hud.Bold, 11, new Color(1, 1, 1, 0.5f), c, false); s.style.marginTop = 8; c.SetEnabled(false); c.style.opacity = 0.55f; }
                else if (Save.Exists(m.id)) { var s = Hud.L("SPARAT SPEL", Hud.Bold, 11, Hud.Accent, c, false); s.style.marginTop = 8; }
                var id = m.id; c.clicked += () => { pickedMap = id; Show(); };
                cards.Add(c);
            }
            var row = Hud.Box(root, FlexDirection.Row); row.style.marginTop = 10;
            var nb = Hud.Btn("Nytt spel", () => Start(false), !Save.Exists(pickedMap), row); nb.style.marginRight = 10; nb.style.minWidth = 160;
            if (Save.Exists(pickedMap)) { var cb = Hud.Btn("Fortsätt", () => Start(true), true, row); cb.style.minWidth = 160; }
            var keys = Hud.L("W/S kör · A/D styr · I/K armen · J/L skopan · Q/E sväng · R/F sticka · X byt maskin · B redskap · H skicka iväg · C hytt · T tid · G materialvy · Esc meny",
                Hud.Regular, 13, new Color(1, 1, 1, 0.6f), root, false);
            keys.style.marginTop = 26; keys.style.whiteSpace = WhiteSpace.Normal; keys.style.maxWidth = 900; keys.style.unityTextAlign = TextAnchor.MiddleCenter;
        }
        static void Start(bool cont)
        {
            Hide();
            if (!cont) Save.Delete(pickedMap);
            Boot.StartMap(pickedMap, cont);
        }
        public static void Hide() { if (root != null) { root.RemoveFromHierarchy(); root = null; Hud.I.blockers = Mathf.Max(0, Hud.I.blockers - 1); } }

        public static void Pause()
        {
            var G = Game.I; if (G == null || !G.ready || Hud.I.HasPanel("pause")) return;
            Time.timeScale = 0;
            Hud.I.Panel("pause", "Paus", new[] { "Spelet sparas automatiskt." }, null,
                ("Fortsätt spela", () => { Time.timeScale = 1; }, true),
                ($"Helskärm: {(Settings.Fullscreen ? "på" : "av")}", () => { Settings.Fullscreen = !Settings.Fullscreen; Time.timeScale = 1; Pause(); }, false),
                ($"Grafik: {(Settings.High ? "hög" : "låg")}", () => { Settings.High = !Settings.High; Time.timeScale = 1; Pause(); }, false),
                ($"Ljud: {Mathf.RoundToInt(Settings.Volume * 100)} %", () => { Settings.Volume = Settings.Volume > 0.9f ? 0.5f : Settings.Volume > 0.4f ? 0 : 1; Time.timeScale = 1; Pause(); }, false),
                ("Spara och gå till start", () => { Time.timeScale = 1; Save.Write(G); Object.Destroy(G.gameObject); Game.I = null; Show(); }, false),
                ("Avsluta", () => { Save.Write(G); Application.Quit(); }, false));
        }
    }
}
