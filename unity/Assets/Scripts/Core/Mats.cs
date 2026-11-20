using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Backlot
{
    // Materials: the web version's std() (a MeshStandardMaterial, matte unless told otherwise) on the game's own
    // URP shader, cached by their settings so a scene of a thousand props shares a handful.
    public static class Mats
    {
        static Shader lit, unlit;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static Shader Lit => lit ? lit : (lit = Shader.Find("Backlot/VertexLit"));
        static Shader UnlitSh => unlit ? unlit : (unlit = Shader.Find("Backlot/Unlit"));

        // hex is an sRGB colour; opacity < 1 makes it transparent; side: 1 front only (default), 0 both
        public static Material Std(int hex, float rough = 0.85f, float metal = 0f, bool vcol = false, float opacity = 1f, bool twoSided = false, Color? emissive = null, Texture tex = null)
        {
            string key = $"L{hex}_{rough}_{metal}_{vcol}_{opacity}_{twoSided}_{emissive}_{(tex ? tex.GetHashCode() : 0)}";
            if (cache.TryGetValue(key, out var m)) return m;
            m = New(U.Hex(hex), rough, metal, vcol, opacity, twoSided, emissive, tex);
            cache[key] = m; return m;
        }
        // a material of its own (not cached), for ones the game changes as it goes (a load's colour, lit windows)
        public static Material New(Color srgb, float rough = 0.85f, float metal = 0f, bool vcol = false, float opacity = 1f, bool twoSided = false, Color? emissive = null, Texture tex = null)
        {
            var m = new Material(Lit);
            m.SetColor("_BaseColor", new Color(srgb.r, srgb.g, srgb.b, opacity).linear.WithAlpha(opacity));
            m.SetFloat("_Roughness", rough); m.SetFloat("_Metallic", metal);
            m.SetFloat("_UseVertexColor", vcol ? 1 : 0);
            if (tex) m.SetTexture("_BaseMap", tex);
            if (emissive.HasValue) m.SetColor("_Emission", emissive.Value);
            if (twoSided) m.SetFloat("_Cull", (float)CullMode.Off);
            if (opacity < 1f) Transparent(m);
            m.enableInstancing = true;
            return m;
        }
        public static void Transparent(Material m)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0); m.renderQueue = (int)RenderQueue.Transparent; m.SetOverrideTag("RenderType", "Transparent");
        }
        public static Material Unlit(Color linear, bool vcol = false, bool fog = true, float opacity = 1f, bool additive = false, bool twoSided = false)
        {
            var m = new Material(UnlitSh);
            m.SetColor("_BaseColor", linear.WithAlpha(opacity)); m.SetFloat("_UseVertexColor", vcol ? 1 : 0); m.SetFloat("_Fog", fog ? 1 : 0);
            if (twoSided) m.SetFloat("_Cull", (float)CullMode.Off);
            if (opacity < 1f || additive)
            {
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0); m.renderQueue = (int)RenderQueue.Transparent;
            }
            return m;
        }
        public static Color WithAlpha(this Color c, float a) { c.a = a; return c; }
    }
}
