using UnityEngine;

namespace Backlot
{
    // Text drawn into a texture, for signs, displays and dials (the web version drew them on a 2D canvas):
    // a background, a border and centred lines of type, with the game's own fonts. Drawn as glyph quads into a
    // render texture; a sign that never changes is then copied to an ordinary texture.
    public static class TextTex
    {
        public struct Line { public string text; public float px, y; public Font font; public Color? ink; public Line(string t, float px, float y, Font f = null, Color? ink = null) { text = t; this.px = px; this.y = y; font = f; this.ink = ink; } }
        static Material flat;
        static Material Flat { get { if (!flat) { flat = Mats.Unlit(Color.white, vcol: true, fog: false, twoSided: true); } return flat; } }

        // like pitSign(lines, w, h, bg, ink): 512 px wide, as tall as the sign's proportions
        public static Texture2D Sign(Line[] lines, float w, float h, int bg = 0xf3efe4, int ink = 0x22303a, bool border = true)
        {
            int W = 512, H = Mathf.Max(32, Mathf.RoundToInt(512 * h / w));
            var rt = Draw(null, W, H, lines, U.Hex(bg), U.Hex(ink), border);
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { anisoLevel = 8, wrapMode = TextureWrapMode.Clamp };
            var prev = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(true, true);
            RenderTexture.active = prev; rt.Release(); Object.Destroy(rt);
            return tex;
        }

        // draw into rt (made if null); colours are sRGB
        public static RenderTexture Draw(RenderTexture rt, int W, int H, Line[] lines, Color bg, Color ink, bool border, float borderW = 8)
        {
            if (!rt) { rt = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = false, anisoLevel = 8 }; rt.Create(); }
            var prev = RenderTexture.active; RenderTexture.active = rt;
            GL.PushMatrix(); GL.LoadPixelMatrix(0, W, 0, H);
            GL.Clear(true, true, bg.linear);
            if (border)
            {
                Flat.SetPass(0);
                GL.Begin(GL.QUADS); GL.Color(ink.linear);
                Rect(10, 10, W - 20, borderW); Rect(10, H - 10 - borderW, W - 20, borderW); Rect(10, 10, borderW, H - 20); Rect(W - 10 - borderW, 10, borderW, H - 20);
                GL.End();
            }
            foreach (var l in lines) Text(l.font ? l.font : Hud.Bold, l.text, l.px, W / 2f, H * (1 - l.y), (l.ink ?? ink).linear);
            GL.PopMatrix();
            RenderTexture.active = prev;
            return rt;
        }
        static void Rect(float x, float y, float w, float h) { GL.Vertex3(x, y, 0); GL.Vertex3(x + w, y, 0); GL.Vertex3(x + w, y + h, 0); GL.Vertex3(x, y + h, 0); }

        // one line centred on (cx, cy) in pixels (y up), size px (the canvas font size: the em height)
        public static void Text(Font f, string s, float px, float cx, float cy, Color linearInk, float maxW = 490)
        {
            if (string.IsNullOrEmpty(s)) return;
            int size = Mathf.Clamp(Mathf.RoundToInt(px), 8, 200);
            f.RequestCharactersInTexture(s, size);
            float wsum = 0; foreach (var ch in s) if (f.GetCharacterInfo(ch, out var ci, size)) wsum += ci.advance;
            float k = wsum > maxW ? maxW / wsum : 1; // squeeze a line that is too long, like the canvas did
            float x = cx - wsum * k / 2, y = cy - size * 0.36f;
            f.material.SetPass(0);
            GL.Begin(GL.QUADS); GL.Color(linearInk);
            foreach (var ch in s)
            {
                if (!f.GetCharacterInfo(ch, out var ci, size)) continue;
                float x0 = x + ci.minX * k, x1 = x + ci.maxX * k, y0 = y + ci.minY, y1 = y + ci.maxY;
                GL.TexCoord(ci.uvBottomLeft); GL.Vertex3(x0, y0, 0);
                GL.TexCoord(ci.uvBottomRight); GL.Vertex3(x1, y0, 0);
                GL.TexCoord(ci.uvTopRight); GL.Vertex3(x1, y1, 0);
                GL.TexCoord(ci.uvTopLeft); GL.Vertex3(x0, y1, 0);
                x += ci.advance * k;
            }
            GL.End();
        }
    }
}
