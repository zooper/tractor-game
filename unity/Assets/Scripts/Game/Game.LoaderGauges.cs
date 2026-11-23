using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        // The Blender needles point to zero. Rotate them in the dial plane about the imported pivots.
        readonly List<(Transform node, Quaternion rest, Vector3 axis, string kind)> loaderGauges = new();
        readonly MaterialPropertyBlock loaderDisplayProps = new();
        Renderer loaderDisplay;
        int loaderDisplaySlot;
        RenderTexture loaderDisplayTexture;
        float loaderDisplayAt;

        void BindLoaderGauges()
        {
            var L = loader;
            var normal = (new Vector3(0, 2.75f, -.45f) - new Vector3(0, 2.47f, 0)).normalized;
            foreach (string kind in new[] { "rpm", "speed" })
            {
                var node = FindDeep(L.g, "needle_"+kind);
                if (node) loaderGauges.Add((node, node.localRotation,
                    node.InverseTransformDirection(L.g.TransformDirection(normal)), kind));
            }
            if (!L.cabInterior) return;
            foreach (var r in L.cabInterior.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i=0; i<mats.Length; i++)
                    if (mats[i] && Models.BaseName(mats[i].name)=="screen") { loaderDisplay=r; loaderDisplaySlot=i; return; }
            }
        }

        void UpdateLoaderGauges()
        {
            var L = loader;
            float kmh = Mathf.Abs(L.v)*3.6f;
            foreach (var g in loaderGauges)
            {
                float value = g.kind=="rpm" ? L.engineRpm/2500 : kmh/40;
                g.node.localRotation = g.rest * Quaternion.AngleAxis(-270*Mathf.Clamp01(value),g.axis);
            }
            if (!loaderDisplay || time < loaderDisplayAt) return;
            loaderDisplayAt = time + .12f;
            loaderDisplayTexture = TextTex.Draw(loaderDisplayTexture, 256, 160, new[] {
                new TextTex.Line($"{kmh:0} km/h · V{gearOf["loader"]}" + (L.v < -.05f ? " B" : ""), 36, .21f),
                new TextTex.Line($"{L.engineRpm:0} varv/min", 27, .49f),
                new TextTex.Line(held != null ? $"Last {held.w:0.00} t" : L.tool == "bucket" ? $"Last {L.load:0.00} m³" : L.tool=="wide_plow" ? "Bredplog" : L.tool == "plow" ? "Plogblad" : L.tool == "blower" ? "Snöslunga" : "Gafflar", 28, .78f)
            }, Hex(0x112337), Hex(0xc8e7ff), false);
            loaderDisplay.GetPropertyBlock(loaderDisplayProps,loaderDisplaySlot);
            loaderDisplayProps.SetTexture("_BaseMap",loaderDisplayTexture);
            loaderDisplayProps.SetColor("_BaseColor", Color.white);
            loaderDisplay.SetPropertyBlock(loaderDisplayProps,loaderDisplaySlot);
        }

        void ReleaseLoaderGauges()
        {
            ReleaseOtherDashboards();
            if (!loaderDisplayTexture) return;
            loaderDisplayTexture.Release(); Destroy(loaderDisplayTexture);
        }

        internal bool LoaderGaugesLive => loaderGauges.Count==2 && loaderDisplayTexture &&
            loaderGauges.TrueForAll(g => Quaternion.Angle(g.rest,g.node.localRotation)>1);
    }
}
