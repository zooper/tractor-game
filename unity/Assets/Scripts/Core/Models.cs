using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using GLTFast;
using GLTFast.Logging;
using GLTFast.Materials;
using MaterialBase = GLTFast.Schema.MaterialBase;
using Material = UnityEngine.Material;
using Mesh = UnityEngine.Mesh;
using UnityEngine;
using UnityEngine.Rendering;

namespace Backlot
{
    // The Blender-built vehicles (assets/models/*.glb, see docs/MODELS.md), loaded with glTFast. glTFast turns a
    // glTF into Unity's left-handed space by mirroring x; the game works in the file's own coordinates (the same as
    // three.js), so each loaded model is mirrored back: positions, rotations, and the meshes with their winding.
    // Materials are swapped for the game's shader, keeping the colour, texture, roughness, metalness and glow.
    public static class Models
    {
        static readonly Dictionary<string, GameObject> loaded = new Dictionary<string, GameObject>();
        static Transform shelf;

        public static string Dir =>
#if UNITY_EDITOR
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../assets/models"));
#else
            Path.Combine(Application.streamingAssetsPath, "models");
#endif

        // loads every model the game might use; missing files are skipped (the code-built look stays)
        public static async Task LoadAll(IEnumerable<string> names)
        {
            if (!shelf) { shelf = new GameObject("ModelShelf").transform; shelf.gameObject.SetActive(false); Object.DontDestroyOnLoad(shelf.gameObject); }
            foreach (var n in names)
            {
                if (loaded.ContainsKey(n)) continue;
                var path = Path.Combine(Dir, n + ".glb");
#if UNITY_EDITOR
                var nativePath = Path.Combine(Application.dataPath, "../EnvironmentModels", n + ".glb");
                if (File.Exists(nativePath)) path = nativePath;
#endif
                if (!File.Exists(path)) { Debug.Log($"Models: {n}.glb not found"); continue; }
                var gltf = new GltfImport(materialGenerator: new GameMaterials());
                bool ok = await gltf.Load(File.ReadAllBytes(path), new System.Uri(path));
                if (!ok) { Debug.LogWarning($"Models: {n}.glb failed to load"); continue; }
                var root = new GameObject(n).transform; root.SetParent(shelf, false);
                await gltf.InstantiateMainSceneAsync(root);
                ToGameSpace(root, gltf);
                loaded[n] = root.gameObject;
                Debug.Log($"Models: {n}.glb loaded");
            }
        }

        // a fresh copy of a model, at the origin, in game space (null if there is no such model)
        public static Transform Instance(string name)
        {
            if (!loaded.TryGetValue(name, out var src)) return null;
            var go = Object.Instantiate(src); go.name = name; go.SetActive(true);
            return go.transform;
        }

        static void ToGameSpace(Transform root, GltfImport gltf)
        {
            var meshes = new Dictionary<Mesh, Mesh>();
            var mats = new Dictionary<Material, Material>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == root) continue;
                var p = t.localPosition; t.localPosition = new Vector3(-p.x, p.y, p.z);
                var q = t.localRotation; t.localRotation = new Quaternion(q.x, -q.y, -q.z, q.w);
                var mf = t.GetComponent<MeshFilter>();
                if (mf && mf.sharedMesh)
                {
                    if (!meshes.TryGetValue(mf.sharedMesh, out var m)) meshes[mf.sharedMesh] = m = Mirror(mf.sharedMesh);
                    mf.sharedMesh = m;
                }
                var r = t.GetComponent<Renderer>();
                if (r)
                {
                    r.shadowCastingMode = ShadowCastingMode.On;
                }
            }
        }

        static Mesh Mirror(Mesh src)
        {
            var m = Object.Instantiate(src); m.name = src.name;
            var v = m.vertices; for (int i = 0; i < v.Length; i++) v[i].x = -v[i].x; m.vertices = v;
            var n = m.normals; if (n != null && n.Length > 0) { for (int i = 0; i < n.Length; i++) n[i].x = -n[i].x; m.normals = n; }
            var tg = m.tangents; if (tg != null && tg.Length > 0) { for (int i = 0; i < tg.Length; i++) { tg[i].x = -tg[i].x; tg[i].w = -tg[i].w; } m.tangents = tg; }
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var tri = m.GetTriangles(s);
                for (int i = 0; i < tri.Length; i += 3) { var a = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = a; }
                m.SetTriangles(tri, s);
            }
            m.RecalculateBounds();
            return m;
        }

        // glTF materials become the game's own (Backlot/VertexLit): base colour (linear in a glTF file), its texture,
        // roughness and metalness, emission; glass is see-through, lamps and beacons glow (tuneModelMaterials)
        class GameMaterials : IMaterialGenerator
        {
            Material def;
            public Material GetDefaultMaterial(bool pointsSupport = false) => def ? def : (def = Mats.New(Color.white, 0.8f));
            public void SetLogger(ICodeLogger logger) { }
            public Material GenerateMaterial(MaterialBase gm, IGltfReadable gltf, bool pointsSupport = false)
            {
                var pbr = gm.PbrMetallicRoughness;
                var baseCol = pbr != null ? pbr.BaseColor : Color.white;
                var m = new Material(Shader.Find("Backlot/VertexLit")) { name = gm.name };
                m.SetColor("_BaseColor", baseCol); m.SetFloat("_UseVertexColor", gm.name == "Winter site" || (gm.name ?? "").StartsWith("Winter site.") ? 1 : 0);
                if (pbr != null && pbr.BaseColorTexture != null && pbr.BaseColorTexture.index >= 0) { var tex = gltf.GetTexture(pbr.BaseColorTexture.index); if (tex) m.SetTexture("_BaseMap", tex); }
                m.SetFloat("_Roughness", pbr != null ? Mathf.Clamp01(pbr.roughnessFactor) : 0.8f); m.SetFloat("_Metallic", pbr != null ? Mathf.Clamp01(pbr.metallicFactor) : 0);
                var name = (gm.name ?? "").ToLowerInvariant();
                if (name.StartsWith("light") || name.Contains("beacon")) m.SetColor("_Emission", (Color)(Vector4)baseCol * (name.Contains("rear") ? 1.5f : 3f));
                else
                {
                    m.SetColor("_Emission",gm.Emissive);
                    // Some cab faces use the markings texture as their backlight mask.
                    // Treating its emission factor as a flat glow washes out the dark face.
                    if(gm.EmissiveTexture is { index: >= 0 } emission)
                    {
                        var texture=gltf.GetTexture(emission.index);
                        if(texture)
                        {
                            m.SetTexture("_EmissionMap",texture);
                            // A physical dial has a black mask and backlit ink, not a face
                            // that turns white under the vehicle's own work lamps.
                            if(name.StartsWith("dial_")) m.SetFloat("_Display",1);
                        }
                    }
                }
                bool glass = name.Contains("glass") || gm.GetAlphaMode() == MaterialBase.AlphaMode.Blend;
                if (glass) { var c = baseCol; c.a = Mathf.Min(c.a, 0.45f); m.SetColor("_BaseColor", c); Mats.Transparent(m); }
                if (glass || gm.doubleSided) m.SetFloat("_Cull", (float)CullMode.Off);
                m.enableInstancing = true;
                return m;
            }
        }

        // the model's name for a node, without Blender's .001 suffixes and glTF's _1 duplicates
        public static string BaseName(string n) => Regex.Replace(n ?? "", @"(\.\d+)+$", "");

        public class Report { public List<string> found = new List<string>(), missing = new List<string>(), warn = new List<string>(); }

        // Attach a model to a machine's joints. parts maps the model's node names to the game's joints; wheels are the
        // game's wheel joints, matched to the model's wheel_* (or prefix_*) nodes by position. The machine must be at
        // the origin in its modelling pose. Each node keeps where it sits and moves onto its joint.
        public static Report Attach(Transform model, Dictionary<string, Transform> parts, IList<Transform> wheels, string prefix = "wheel")
        {
            var rep = new Report();
            var all = model.GetComponentsInChildren<Transform>(true);
            var byName = new Dictionary<string, Transform>();
            foreach (var t in all) { var b = BaseName(t.name); if (b.Length > 0 && !byName.ContainsKey(b)) byName[b] = t; }
            var assign = new List<(Transform node, Transform tgt)>();
            foreach (var kv in parts) { if (byName.TryGetValue(kv.Key, out var node)) assign.Add((node, kv.Value)); else rep.missing.Add(kv.Key); }
            if (wheels != null && wheels.Count > 0)
            {
                var free = new List<Transform>(wheels);
                bool IsW(Transform t) => BaseName(t.name).StartsWith(prefix);
                foreach (var t in all)
                {
                    if (!IsW(t)) continue; bool inner = false;
                    for (var q = t.parent; q && q != model; q = q.parent) if (IsW(q)) inner = true;
                    if (inner) continue;
                    Transform best = null; float bd = 1e9f;
                    foreach (var w in free) { float d = Vector3.Distance(t.position, w.position); if (d < bd) { bd = d; best = w; } }
                    if (best && bd < 0.6f) { assign.Add((t, best)); free.Remove(best); } else rep.warn.Add($"{t.name}: no {prefix} of the game within 0.6 m");
                }
                if (free.Count > 0) rep.missing.Add($"{free.Count} x {prefix}");
            }
            foreach (var (node, tgt) in assign)
            {
                node.SetParent(tgt, true);
                if (node.localPosition.magnitude > 0.05f) rep.warn.Add($"{BaseName(node.name)}: origin {node.localPosition.magnitude:F2} m off the game's pivot");
                rep.found.Add(BaseName(node.name));
            }
            return rep;
        }
    }
}
