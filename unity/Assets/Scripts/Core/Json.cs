using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Backlot
{
    // A small JSON reader for the map data (StreamingAssets/data/*.json): objects become Dictionary<string, object>,
    // arrays List<object>, numbers double, plus strings, bools and null. JsonUtility can't read nested arrays.
    public static class Json
    {
        public static object Parse(string s) { int i = 0; return Val(s, ref i); }
        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        static object Val(string s, ref int i)
        {
            Ws(s, ref i); char c = s[i];
            if (c == '{') { i++; var d = new Dictionary<string, object>(); Ws(s, ref i); if (s[i] == '}') { i++; return d; }
                while (true) { Ws(s, ref i); var k = Str(s, ref i); Ws(s, ref i); i++; d[k] = Val(s, ref i); Ws(s, ref i); if (s[i++] == '}') return d; } }
            if (c == '[') { i++; var l = new List<object>(); Ws(s, ref i); if (s[i] == ']') { i++; return l; }
                while (true) { l.Add(Val(s, ref i)); Ws(s, ref i); if (s[i++] == ']') return l; } }
            if (c == '"') return Str(s, ref i);
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
        }
        static string Str(string s, ref int i)
        {
            var b = new StringBuilder(); i++;
            while (s[i] != '"') { if (s[i] == '\\') { i++; char e = s[i]; if (e == 'u') { b.Append((char)System.Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; } else b.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e); } else b.Append(s[i]); i++; }
            i++; return b.ToString();
        }
        // helpers for reading what came out
        public static Dictionary<string, object> O(object o) => o as Dictionary<string, object>;
        public static List<object> A(object o) => o as List<object>;
        public static float F(object o, float d = 0) => o is double v ? (float)v : d;
        public static string S(object o) => o as string;
        public static float[] Floats(object o) { var l = A(o); if (l == null) return new float[0]; var r = new float[l.Count]; for (int i = 0; i < r.Length; i++) r[i] = F(l[i]); return r; }
        public static object Get(Dictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) ? v : null;
    }
}
