using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Backlot
{
    // Panels over the game: the morning's choice and the day's summary (the web version's .summary boxes), the stock
    // card, and the labels that hover over the customers' trucks.
    public partial class Hud
    {
        readonly Dictionary<string, VisualElement> panels = new Dictionary<string, VisualElement>();
        readonly List<(Button b, System.Action act)> panelButtons = new List<(Button, System.Action)>();
        public bool HasPanel(string id) => panels.ContainsKey(id);

        public static void Round(VisualElement v, float r) { v.style.borderTopLeftRadius = v.style.borderTopRightRadius = v.style.borderBottomLeftRadius = v.style.borderBottomRightRadius = r; }
        public static void Border(VisualElement v, float w, Color c) { v.style.borderTopWidth = v.style.borderBottomWidth = v.style.borderLeftWidth = v.style.borderRightWidth = w; v.style.borderTopColor = v.style.borderBottomColor = v.style.borderLeftColor = v.style.borderRightColor = c; }
        public static void Pad(VisualElement v, float y, float x) { v.style.paddingTop = v.style.paddingBottom = y; v.style.paddingLeft = v.style.paddingRight = x; }

        public static Button Btn(string text, System.Action act, bool primary, VisualElement parent)
        {
            var b = new Button(() => act()) { text = text.ToUpperInvariant() };
            b.style.unityFontDefinition = FontDefinition.FromFont(Bold); b.style.fontSize = 15; b.style.letterSpacing = 1;
            b.style.color = primary ? (Color)new Color32(0x24, 0x1a, 0x08, 255) : Ink;
            b.style.backgroundColor = primary ? Accent : (Color)new Color32(0x1f, 0x1b, 0x15, 255);
            Border(b, 1, primary ? (Color)new Color32(0xa9, 0x82, 0x3a, 255) : new Color(1, 1, 1, 0.5f)); b.style.borderBottomWidth = 3;
            Round(b, 5); Pad(b, 9, 16); b.style.marginTop = 8; b.style.marginLeft = b.style.marginRight = 0;
            parent?.Add(b); return b;
        }

        // a box in the middle of the screen: a title, lines of text, rows of figures, and buttons (the first is the default)
        public VisualElement Panel(string id, string title, string[] lines, IList<(string, string)> rows, params (string label, System.Action act, bool primary)[] buttons)
        {
            ClosePanel(id);
            var shade = Box(root); shade.style.position = Position.Absolute; shade.style.left = shade.style.right = shade.style.top = shade.style.bottom = 0;
            shade.style.alignItems = Align.Center; shade.style.justifyContent = Justify.Center;
            var box = Box(shade); box.style.width = 420; box.style.backgroundColor = new Color(0.08f, 0.075f, 0.06f, 0.94f); Round(box, 6); Pad(box, 20, 24);
            L(title, Bold, 22, Color.white, box, false).style.marginBottom = 10;
            if (lines != null) foreach (var t in lines) { var l = L(t, Medium, 14, Ink, box, false); l.style.whiteSpace = WhiteSpace.Normal; l.style.marginBottom = 6; }
            if (rows != null) foreach (var (a, b) in rows)
                {
                    var r = Box(box, FlexDirection.Row); r.style.justifyContent = Justify.SpaceBetween; r.style.marginBottom = 4;
                    L(a, Medium, 14, new Color(1, 1, 1, 0.75f), r, false); L(b, Bold, 15, Color.white, r, false);
                }
            foreach (var (label, act, primary) in buttons)
            {
                var a2 = act; Btn(label, () => { ClosePanel(id); a2(); }, primary, box);
            }
            panels[id] = shade; blockers++;
            if (buttons.Length > 0) { var first = buttons[0].act; defaultAction = () => { ClosePanel(id); first(); }; }
            return box;
        }
        System.Action defaultAction;
        public void Default() { var a = defaultAction; defaultAction = null; a?.Invoke(); }
        public void ClosePanel(string id)
        {
            if (!panels.TryGetValue(id, out var p)) return;
            p.RemoveFromHierarchy(); panels.Remove(id); blockers = Mathf.Max(0, blockers - 1);
            if (panels.Count == 0) defaultAction = null;
        }
        // Enter or the controller's A takes a panel's first button
        void PanelKeys()
        {
            if (HasPanel("pause")) Menu.UpdatePauseSliders();
            if (defaultAction == null) return;
            var kb = Keyboard.current; var gp = Gamepad.current;
            if ((kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) || (gp != null && gp.buttonSouth.wasPressedThisFrame)) { var a = defaultAction; defaultAction = null; a(); }
        }

        // ---- the stock card: what is in the yard, by product ----
        VisualElement stockCard; readonly List<(Label n, VisualElement bar, Label t)> stockRows = new List<(Label, VisualElement, Label)>();
        Label stockTitle;
        public void Stock(IList<(string name, string sub, float frac, string tonnes)> rows, string title = "Lager")
        {
            if (stockCard == null)
            {
                stockCard = Box(hud); Abs(stockCard, null, 150, 14); stockCard.style.width = 270; stockCard.style.backgroundColor = (Color)new Color32(0xef, 0xec, 0xe4, 240);
                Round(stockCard, 3); Pad(stockCard, 10, 12); stockCard.style.borderTopWidth = 4; stockCard.style.borderTopColor = (Color)new Color32(0x2f, 0x5a, 0x3e, 255);
                stockTitle = L("", Bold, 15, (Color)new Color32(0x22, 0x30, 0x3a, 255), stockCard, false); stockTitle.style.marginBottom = 6;
            }
            stockTitle.text = title.ToUpperInvariant();
            for (int i = rows.Count; i < stockRows.Count; i++) stockRows[i].n.parent.style.display = DisplayStyle.None;
            for (int i = 0; i < Mathf.Min(rows.Count, stockRows.Count); i++) stockRows[i].n.parent.style.display = DisplayStyle.Flex;
            while (stockRows.Count < rows.Count)
            {
                var r = Box(stockCard, FlexDirection.Row); r.style.alignItems = Align.Center; r.style.marginBottom = 4;
                var nm = L("", Medium, 13, (Color)new Color32(0x22, 0x30, 0x3a, 255), r, false); nm.style.width = 104;
                var track = Box(r); track.style.width = 100; track.style.height = 6; track.style.backgroundColor = new Color(0, 0, 0, 0.12f); Round(track, 3); track.style.marginRight = 8;
                var bar = Box(track); bar.style.height = 6; bar.style.backgroundColor = (Color)new Color32(0x4a, 0x8a, 0x3a, 255); Round(bar, 3);
                var t = L("", Bold, 13, (Color)new Color32(0x22, 0x30, 0x3a, 255), r, false); t.style.flexGrow = 1; t.style.unityTextAlign = TextAnchor.MiddleRight;
                stockRows.Add((nm, bar, t));
            }
            for (int i = 0; i < rows.Count; i++) { stockRows[i].n.text = rows[i].name; stockRows[i].bar.style.width = new Length(Mathf.Clamp01(rows[i].frac) * 100, LengthUnit.Percent); stockRows[i].t.text = rows[i].tonnes; }
        }

        // ---- labels over things in the world ----
        readonly Dictionary<object, Label> tags = new Dictionary<object, Label>();
        public void Tag(object key, string text, Vector3 world, Camera cam, bool place = false)
        {
            if (!tags.TryGetValue(key, out var l))
            {
                l = L("", Bold, 12, Color.white, hud, false); l.style.position = Position.Absolute; Pad(l, 3, 7); Round(l, 2); l.pickingMode = PickingMode.Ignore;
                tags[key] = l;
            }
            l.style.backgroundColor = place ? new Color(1, 1, 1, 0.85f) : new Color(0.08f, 0.07f, 0.055f, 0.82f); l.style.color = place ? (Color)new Color32(0x1e, 0x2a, 0x36, 255) : Color.white;
            // through the camera's own (mirrored, see Game.Cam.cs) projection
            var clip = cam.projectionMatrix * cam.worldToCameraMatrix * new Vector4(world.x, world.y, world.z, 1);
            if (clip.w <= 0.01f) { l.style.display = DisplayStyle.None; return; }
            float sx = (clip.x / clip.w * 0.5f + 0.5f) * Screen.width, sy = (1 - (clip.y / clip.w * 0.5f + 0.5f)) * Screen.height;
            var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(sx, sy));
            l.text = text.ToUpperInvariant(); l.style.display = DisplayStyle.Flex;
            l.style.left = p.x; l.style.top = p.y; l.style.translate = new Translate(new Length(-50, LengthUnit.Percent), new Length(-100, LengthUnit.Percent));
        }
        public void ResetGame()
        {
            ResetMouseControls();
            foreach (var l in tags.Values) l.RemoveFromHierarchy(); tags.Clear();
            foreach (var p in panels.Values) p.RemoveFromHierarchy(); panels.Clear(); defaultAction = null; blockers = 0;
            if (stockCard != null) { stockCard.RemoveFromHierarchy(); stockCard = null; stockRows.Clear(); }
            if (mini != null) { mini.RemoveFromHierarchy(); mini = null; miniMarks.Clear(); } if (big != null) { big.RemoveFromHierarchy(); big = null; bigMarks.Clear(); } bigMapOpen = false;
        }
        public void Untag(object key) { if (tags.TryGetValue(key, out var l)) { l.RemoveFromHierarchy(); tags.Remove(key); } }
        public void HideTag(object key) { if (tags.TryGetValue(key, out var l)) l.style.display = DisplayStyle.None; }
    }
}
