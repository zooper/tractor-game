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
            ("village", "Kvarnby", "Snöröjning i en liten by: ploga gatorna innan folk ska till jobbet.", true),
            ("snow", "Paulus Hook", "Snöstorm i Jersey City: ploga gatorna innan rusningen.", true),
        };
        static VisualElement root; static string pickedMap = "dirt";

        public static void Show()
        {
            var H = Hud.I; if (H == null) return;
            Hide();
            if(Boot.Arg("-autotest")=="fleet-new"&&Boot.Flag("-silent-test"))pickedMap=Boot.Arg("-map","village");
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
            if(Boot.Arg("-autotest")=="fleet-new"&&Boot.Arg("-map")==pickedMap)nb.schedule.Execute(()=>{using var e=NavigationSubmitEvent.GetPooled();e.target=nb;nb.SendEvent(e);});
            if (Save.Exists(pickedMap)) { var cb = Hud.Btn("Fortsätt", () => Start(true), true, row); cb.style.minWidth = 160; }
            if (DrySnow.DrySnowYard.Available)
            {
                var yard = Hud.Btn("Snöprovbana", DrySnow.DrySnowYard.Enter, false, root);
                yard.name = "dry-snow-yard";
                yard.style.marginTop = 12;
                yard.style.minWidth = 160;
                if (Boot.Flag("-yard-menu-smoke")) yard.schedule.Execute(() => DrySnow.DrySnowYard.TestMenuButton(yard));
            }
            var keys = Hud.L("N tändning · W/S kör · A/D styr · I/K armen · J/L skopan · Q/E sväng · R/F sticka · X byt maskin · B redskap · H skicka iväg · C hytt · T tid · G materialvy · Esc meny\nKvarnby: Tab surfplatta · E kliv ur/i vid isbanan · F8 saltservice · F10 tanka\nHytt: M radio · Page Up kanal · F9 tidshastighet · O torkare · [ värme · ] fläkt · , / . blinkers · / varningsblinkers",
                Hud.Regular, 13, new Color(1, 1, 1, 0.6f), root, false);
            keys.style.marginTop = 26; keys.style.whiteSpace = WhiteSpace.Normal; keys.style.maxWidth = 900; keys.style.unityTextAlign = TextAnchor.MiddleCenter;
        }
        static void Start(bool cont)
        {
            Hide();
            if (!cont) Save.Delete(pickedMap);
            Boot.StartMap(pickedMap,cont);
        }
        public static void Hide() { if (root != null) { root.RemoveFromHierarchy(); root = null; Hud.I.blockers = Mathf.Max(0, Hud.I.blockers - 1); } }

        public static void Pause()
        {
            var G = Game.I; if (G == null || !G.ready || Hud.I.HasPanel("pause")) return;
            Time.timeScale = 0;
            var box = Hud.I.Panel("pause", "Paus", new[] { "Spelet sparas automatiskt." }, null,
                ("Fortsätt spela", () => { PlayerPrefs.Save(); Time.timeScale = 1; }, true),
                ($"Helskärm: {(Settings.Fullscreen ? "på" : "av")}", () => { Settings.Fullscreen = !Settings.Fullscreen; Time.timeScale = 1; Pause(); }, false),
                ($"Grafik: {(Settings.High ? "hög" : "låg")}", () => { Settings.High = !Settings.High; Time.timeScale = 1; Pause(); }, false),
                ("Spara och gå till start", () => { Time.timeScale = 1; Save.Write(G); Object.Destroy(G.gameObject); Game.I = null; Show(); }, false),
                ("Avsluta", () => { Save.Write(G); Application.Quit(); }, false));
            if(G.HasSimulationClock)
            {
                Button rate=null;
                rate=Hud.Btn($"Tidshastighet: {G.ClockSpeed}×",()=>{
                    G.CycleClockSpeed();rate.text=$"TIDSHASTIGHET: {G.ClockSpeed}×";
                },false,null);
                rate.name="clock-speed";box.Insert(2,rate);
            }
            pauseSliders = new[] {
                new PauseSlider("music-volume", "Musikvolym", Settings.MusicVolume, v => Settings.MusicVolume = v),
                new PauseSlider("effects-volume", "Ljudeffekter", Settings.EffectsVolume, v => Settings.EffectsVolume = v),
                new PauseSlider("cab-fov","Hyttens synfält",(Settings.CabViewOffset+10)/30f,v=>{Settings.CabViewOffset=v*30-10; G.RefreshCabFieldOfView();},v=>$"{v*.3f-10:+0.0;-0.0;0}°"),
            };
            for(int i=0;i<pauseSliders.Length;i++) box.Insert(2+i,pauseSliders[i]);
            selectedSlider = 0;
            draggingSlider = -1;
            pauseSliders[0].Highlight(true);
        }

        static PauseSlider[] pauseSliders;
        static int selectedSlider, draggingSlider;

        internal static void UpdatePauseSliders()
        {
            if (pauseSliders == null || pauseSliders[0].panel == null) return;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var point = mouse.position.ReadValue();
                point.y = Screen.height - point.y;
                point = RuntimePanelUtils.ScreenToPanel(pauseSliders[0].panel, point);
                if (mouse.leftButton.wasPressedThisFrame)
                    for (int i = 0; i < pauseSliders.Length; i++)
                        if (pauseSliders[i].PointerBounds.Contains(point)) { selectedSlider = draggingSlider = i; break; }
                if (draggingSlider >= 0)
                {
                    if (mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame)
                        pauseSliders[draggingSlider].MovePointer(point.x);
                    if (!mouse.leftButton.isPressed) draggingSlider = -1;
                }
            }
            else draggingSlider = -1;
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if (draggingSlider < 0)
            {
                if (kb?.upArrowKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true) selectedSlider = Mathf.Max(0,selectedSlider-1);
                if (kb?.downArrowKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true) selectedSlider = Mathf.Min(pauseSliders.Length-1,selectedSlider+1);
                if (kb?.leftArrowKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true) pauseSliders[selectedSlider].Step(-5);
                if (kb?.rightArrowKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true) pauseSliders[selectedSlider].Step(5);
            }
            for (int i = 0; i < pauseSliders.Length; i++) pauseSliders[i].Highlight(i == selectedSlider);
        }

        // Panels use a bare runtime theme. Draw the track and thumb explicitly and route pointer
        // and directional input through the same unscaled pause update as the existing menu shortcuts.
        sealed class PauseSlider : VisualElement
        {
            readonly Label caption;
            readonly VisualElement hit, track, fill, thumb;
            readonly string title;
            readonly System.Action<float> apply;
            readonly System.Func<int,string> format;
            int value;
            public Rect PointerBounds => hit.worldBound;

            public PauseSlider(string id, string title, float initial, System.Action<float> apply, System.Func<int,string> format=null)
            {
                this.title = title; this.apply = apply; this.format=format;
                style.marginBottom = 8;
                caption = Hud.L("", Hud.Medium, 15, Hud.Ink, this, false);
                hit = Hud.Box(this); hit.name = id; hit.style.height = 28;
                track = Hud.Box(hit); Hud.Abs(track, 8, 11); track.style.right = 8; track.style.height = 6;
                track.style.backgroundColor = new Color(.32f, .29f, .25f);
                Hud.Round(track, 3);
                fill = Hud.Box(track); fill.style.height = 6; fill.style.backgroundColor = Hud.Accent; Hud.Round(fill, 3);
                thumb = Hud.Box(track); Hud.Abs(thumb, null, -5); thumb.style.width = thumb.style.height = 16;
                thumb.style.marginLeft = -8; thumb.style.backgroundColor = Hud.Ink; Hud.Round(thumb, 8);
                value = Mathf.RoundToInt(initial * 100); Refresh();
            }

            void Refresh()
            {
                caption.text = $"{title}: {format?.Invoke(value) ?? $"{value} %"}";
                fill.style.width = thumb.style.left = Length.Percent(value);
            }
            public void Highlight(bool selected) => caption.style.color = selected ? Hud.Accent : Hud.Ink;
            public void Step(int delta) => Set(value + delta);
            public void MovePointer(float x)
            {
                var bounds = track.worldBound;
                Set(Mathf.RoundToInt(Mathf.InverseLerp(bounds.xMin, bounds.xMax, x) * 100));
            }
            void Set(int next)
            {
                next = Mathf.Clamp(next, 0, 100);
                if (value == next) return;
                value = next; Refresh(); apply(value / 100f);
            }
        }
    }
}
