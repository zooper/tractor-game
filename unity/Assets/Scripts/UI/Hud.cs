using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Backlot
{
    // The on-screen interface, built in code with UI Toolkit (the web version's HTML and CSS): the HUD over the
    // game (machine, load bar, stats, gears, toasts), and the panels (start screen, menus). Colours and type are
    // the web version's: Barlow Condensed in white with a soft shadow, the accent gold #e0b55a, dark panels.
    public partial class Hud : MonoBehaviour
    {
        public static Hud I;
        public UIDocument doc; public VisualElement root, hud;
        public static Font Bold, Semi, Medium, Regular;
        public static readonly Color Accent = (Color)new Color32(0xe0, 0xb5, 0x5a, 255), Ink = (Color)new Color32(0xf3, 0xea, 0xd6, 255), PanelBg = (Color)new Color32(0x2b, 0x26, 0x1d, 245);
        public bool Blocking => blockers > 0;
        public int blockers;
        Label machine, fillLbl, fillTxt, toast, fps, clock; VisualElement fillBar, gears, stats;
        float toastT;
        readonly float[] frameTimes=new float[2048], frameSort=new float[2048];
        bool showFps;
        int frameCount,frameNext,logFrames,logSlow;
        float logWorst;
        double lastFrame,nextFps,logStarted;
        internal bool FpsVisible=>showFps;
        internal string FpsText=>fps.text;
        readonly List<Label> gearCells = new List<Label>();
        readonly List<(Label k, Label v)> statRows = new List<(Label, Label)>();

        public static Hud Make()
        {
            var go = new GameObject("UI"); var h = go.AddComponent<Hud>(); return h;
        }

        void Awake()
        {
            I = this;
            Bold = Resources.Load<Font>("Fonts/BarlowCondensed-Bold"); Semi = Resources.Load<Font>("Fonts/BarlowCondensed-SemiBold");
            Medium = Resources.Load<Font>("Fonts/Barlow-Medium"); Regular = Resources.Load<Font>("Fonts/Barlow-Regular");
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize; ps.referenceResolution = new Vector2Int(1280, 720); ps.match = 0.5f; ps.sortingOrder = 10;
            ps.themeStyleSheet = ScriptableObject.CreateInstance<ThemeStyleSheet>();
            doc = gameObject.AddComponent<UIDocument>(); doc.panelSettings = ps;
            root = doc.rootVisualElement; root.style.flexGrow = 1;
            root.style.unityFontDefinition = FontDefinition.FromFont(Medium);
            BuildHud();
        }

        public static Label L(string text, Font f, int size, Color c, VisualElement parent = null, bool shadow = true)
        {
            var l = new Label(text);
            l.style.unityFontDefinition = FontDefinition.FromFont(f); l.style.fontSize = size; l.style.color = c;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            if (shadow) l.style.textShadow = new TextShadow { offset = new Vector2(0, 1), blurRadius = 3, color = new Color(0, 0, 0, 0.55f) };
            parent?.Add(l); return l;
        }
        public static VisualElement Box(VisualElement parent, FlexDirection dir = FlexDirection.Column)
        {
            var v = new VisualElement(); v.style.flexDirection = dir; parent?.Add(v); return v;
        }
        public static void Abs(VisualElement v, float? left = null, float? top = null, float? right = null, float? bottom = null)
        {
            v.style.position = Position.Absolute;
            if (left.HasValue) v.style.left = left.Value; if (top.HasValue) v.style.top = top.Value;
            if (right.HasValue) v.style.right = right.Value; if (bottom.HasValue) v.style.bottom = bottom.Value;
        }

        void BuildHud()
        {
            hud = Box(root); hud.style.flexGrow = 1; hud.pickingMode = PickingMode.Ignore;
            machine = L("HJULLASTARE", Bold, 20, Color.white, hud); Abs(machine, 18, 14);
            // the load: a label, a figure and a thin bar, top centre
            var fill = Box(hud); Abs(fill, null, 12); fill.style.left = new Length(50, LengthUnit.Percent); fill.style.width = 300; fill.style.marginLeft = -150;
            var row = Box(fill, FlexDirection.Row); row.style.justifyContent = Justify.SpaceBetween;
            fillLbl = L("SKOPAN", Bold, 15, Color.white, row); fillTxt = L("0,0 / 1,6 m³", Bold, 15, Color.white, row);
            var track = Box(fill); track.style.height = 3; track.style.marginTop = 5; track.style.backgroundColor = new Color(1, 1, 1, 0.35f);
            fillBar = Box(track); fillBar.style.height = 3; fillBar.style.backgroundColor = Color.white; fillBar.style.width = new Length(0, LengthUnit.Percent);
            stats = Box(hud); Abs(stats, null, 14, 18); stats.style.alignItems = Align.FlexEnd;
            gears = Box(hud, FlexDirection.Row); Abs(gears, 18, null, null, 16); gears.style.alignItems = Align.Center;
            L("VÄXEL", Bold, 13, Color.white, gears).style.marginRight = 8;
            for (int g = 1; g <= 4; g++)
            {
                var c = L(g.ToString(), Bold, 13, Color.white, gears, false);
                c.style.minWidth = 22; c.style.unityTextAlign = TextAnchor.MiddleCenter; c.style.marginRight = 4; c.style.paddingTop = c.style.paddingBottom = 1;
                c.style.borderTopWidth = c.style.borderBottomWidth = c.style.borderLeftWidth = c.style.borderRightWidth = 1;
                c.style.borderTopColor = c.style.borderBottomColor = c.style.borderLeftColor = c.style.borderRightColor = new Color(1, 1, 1, 0.45f);
                c.style.borderTopLeftRadius = c.style.borderTopRightRadius = c.style.borderBottomLeftRadius = c.style.borderBottomRightRadius = 3;
                c.style.backgroundColor = new Color(0.08f, 0.07f, 0.055f, 0.45f);
                gearCells.Add(c);
            }
            toast = L("", Bold, 18, Color.white, hud, false); Abs(toast, null, 150);
            toast.style.alignSelf = Align.Center; toast.style.left = new Length(50, LengthUnit.Percent); toast.style.translate = new Translate(new Length(-50, LengthUnit.Percent), 0);
            toast.style.backgroundColor = new Color(0.08f, 0.07f, 0.055f, 0.82f); toast.style.paddingLeft = toast.style.paddingRight = 14; toast.style.paddingTop = toast.style.paddingBottom = 7;
            toast.style.borderTopLeftRadius = toast.style.borderTopRightRadius = toast.style.borderBottomLeftRadius = toast.style.borderBottomRightRadius = 3;
            toast.style.display = DisplayStyle.None;
            fps = L("", Bold, 15, Color.white, root, false); Abs(fps, null, null, 18, 16);
            fps.pickingMode=PickingMode.Ignore;
            fps.style.backgroundColor=new Color(.055f,.065f,.075f,.88f);
            Pad(fps,10,6);Round(fps,4);
            SetFpsVisible(Boot.Flag("-fps"));
        }

        public void Toast(string msg, float secs) { toast.text = msg.ToUpperInvariant(); toast.style.display = DisplayStyle.Flex; toastT = secs; }
        public void SetMachine(string n) => machine.text = n.ToUpperInvariant();
        public void SetFill(string label, string txt, float frac) { fillLbl.text = label.ToUpperInvariant(); fillTxt.text = txt; fillBar.style.width = new Length(Mathf.Clamp01(frac) * 100, LengthUnit.Percent); }
        public void SetGear(int g) { for (int i = 0; i < gearCells.Count; i++) { bool on = i == g - 1; gearCells[i].style.backgroundColor = on ? Accent : new Color(0.08f, 0.07f, 0.055f, 0.45f); gearCells[i].style.color = on ? (Color)new Color32(0x24, 0x1a, 0x08, 255) : Color.white; } }
        public void SetStats(IList<(string, string)> rows)
        {
            while (statRows.Count < rows.Count)
            {
                var r = Box(stats, FlexDirection.Row); r.style.marginBottom = 3; r.style.alignItems = Align.Center;
                var k = L("", Bold, 13, new Color(1, 1, 1, 0.85f), r); k.style.marginRight = 8; var v = L("", Bold, 17, Color.white, r);
                statRows.Add((k, v));
            }
            for (int i = 0; i < statRows.Count; i++)
            {
                bool on = i < rows.Count; statRows[i].k.parent.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (on) { statRows[i].k.text = rows[i].Item1.ToUpperInvariant(); statRows[i].v.text = rows[i].Item2.ToUpperInvariant(); }
            }
        }

        void Update()
        {
            PanelKeys();
            if (toastT > 0) { toastT -= Time.unscaledDeltaTime; if (toastT <= 0) toast.style.display = DisplayStyle.None; }
            if(UnityEngine.InputSystem.Keyboard.current?.f7Key.wasPressedThisFrame==true)SetFpsVisible(!showFps);
            if(showFps)SampleFrameTiming();
        }

        void SetFpsVisible(bool on)
        {
            showFps=on;fps.style.display=on?DisplayStyle.Flex:DisplayStyle.None;
            if(!on)return;
            fps.BringToFront();fps.text="Mäter bildfrekvens…";
            frameCount=frameNext=logFrames=logSlow=0;logWorst=0;
            lastFrame=0;nextFps=0;logStarted=Time.realtimeSinceStartupAsDouble;
        }
        void SampleFrameTiming()
        {
            double now=Time.realtimeSinceStartupAsDouble;
            double previous=lastFrame;lastFrame=now;
            if(previous<=0||now<=previous)return;
            float ms=(float)((now-previous)*1000);
            frameTimes[frameNext]=ms;frameNext=(frameNext+1)%frameTimes.Length;
            frameCount=Mathf.Min(frameCount+1,frameTimes.Length);
            logFrames++;logWorst=Mathf.Max(ms,logWorst);if(ms>33.33f)logSlow++;
            if(now>=nextFps)
            {
                nextFps=now+.25;
                float sum=0;int count=0;
                while(count<frameCount&&sum<2000)
                {
                    float frame=frameTimes[(frameNext+frameTimes.Length-1-count)%frameTimes.Length];
                    frameSort[count++]=frame;sum+=frame;
                }
                System.Array.Sort(frameSort,0,count);
                float p95=frameSort[Mathf.CeilToInt(count*.95f)-1],worst=frameSort[count-1];
                fps.text=$"{1000*count/sum:0} FPS  ·  95 % inom {p95:0.0} ms  ·  max {worst:0.0} ms";
            }
            if(now-logStarted<5)return;
            var game=Game.I;
            Debug.Log($"FRAME TIMING: {(game?game.SCN:"menu")}/{(game?game.active:"-")} {Screen.width}x{Screen.height}, {logFrames/(now-logStarted):F1} FPS, peak {logWorst:F1} ms, {logSlow}/{logFrames} frames over 33.3 ms");
            logStarted=now;logFrames=logSlow=0;logWorst=0;
        }
    }

    static class ArgsExt { public static bool Contains(this string[] a, string s) { foreach (var x in a) if (x == s) return true; return false; } }
}
