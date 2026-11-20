using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Backlot
{
    // The minimap in the bottom-right corner, and the full map (P): the map texture with markers on top.
    public partial class Hud
    {
        VisualElement mini, miniImg, big, bigImg; readonly List<VisualElement> miniMarks = new List<VisualElement>(), bigMarks = new List<VisualElement>();
        public bool bigMapOpen;
        void MapFrame(VisualElement v, float size)
        {
            v.style.width = size; v.style.height = size; Border(v, 2, new Color(1, 1, 1, 0.85f)); Round(v, 6); v.style.overflow = Overflow.Hidden;
        }
        public void UpdateMap(Game G)
        {
            if (mini == null)
            {
                mini = Box(hud); Abs(mini, null, null, 18, 50); MapFrame(mini, 150);
                miniImg = new Image { scaleMode = ScaleMode.StretchToFill }; miniImg.style.flexGrow = 1; mini.Add(miniImg);
            }
            var tex = G.MapTexture();
            ((Image)miniImg).image = tex;
            Marks(G, mini, miniMarks, 150, 1);
            if (bigMapOpen)
            {
                if (big == null)
                {
                    big = Box(root); big.style.position = Position.Absolute; big.style.left = big.style.right = big.style.top = big.style.bottom = 0;
                    big.style.backgroundColor = new Color(0.06f, 0.07f, 0.08f, 0.8f); big.style.alignItems = Align.Center; big.style.justifyContent = Justify.Center;
                    bigImg = Box(big); MapFrame(bigImg, 560); var im = new Image { scaleMode = ScaleMode.StretchToFill }; im.style.flexGrow = 1; bigImg.Add(im);
                    L("P STÄNGER", Bold, 13, Color.white, big).style.marginTop = 8;
                }
                ((Image)bigImg[0]).image = tex; big.style.display = DisplayStyle.Flex;
                Marks(G, bigImg, bigMarks, 560, 1.6f);
            }
            else if (big != null) big.style.display = DisplayStyle.None;
        }
        void Marks(Game G, VisualElement frame, List<VisualElement> pool, float size, float scale)
        {
            int n = 0;
            foreach (var m in G.markers)
            {
                if (n >= pool.Count) { var e = new VisualElement(); e.style.position = Position.Absolute; e.pickingMode = PickingMode.Ignore; frame.Add(e); pool.Add(e); var lab = L("", Bold, 11, Color.white, e); lab.style.position = Position.Absolute; lab.style.left = 10; lab.style.top = -4; }
                var v = pool[n++]; var uv = G.MapUV(m.x, m.z); float s = m.size * scale;
                v.style.display = uv.x < 0 || uv.y < 0 || uv.x > 1 || uv.y > 1 ? DisplayStyle.None : DisplayStyle.Flex;
                v.style.left = uv.x * size - s / 2; v.style.top = uv.y * size - s / 2; v.style.width = s; v.style.height = s;
                v.style.backgroundColor = m.col; Border(v, 1.5f, new Color(0.07f, 0.07f, 0.07f, 1));
                if (m.arrow) { Round(v, 2); v.style.rotate = new Rotate(new Angle((-m.yaw + Mathf.PI) * Mathf.Rad2Deg)); v.style.width = s * 0.7f; v.style.height = s; }
                else { Round(v, m.label != null ? s / 2 : 2); v.style.rotate = new Rotate(0); }
                ((Label)v[0]).text = scale > 1 && m.label != null ? m.label.ToUpperInvariant() : "";
            }
            for (int i = n; i < pool.Count; i++) pool[i].style.display = DisplayStyle.None;
        }
    }
}
