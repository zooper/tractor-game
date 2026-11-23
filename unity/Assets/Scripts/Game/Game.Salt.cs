using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    // The salt truck of the snow jobs: B starts the spinner at the back, which throws salt across the road behind it;
    // where salt lies, the thin snow left after the plow melts to slush and the street clears. J / L set the spread
    // width. The model (salttruck.glb) brings the body, the spinner and the salt load; the joints are the web version's.
    public partial class Game
    {
        public class SaltTruck
        {
            public Transform g, spinner, salt; public List<Transform> frontPiv = new List<Transform>(), frontW = new List<Transform>(), rear = new List<Transform>();
            public float x, z, y, yaw, pitch, roll, v, steer, spin, spinA, width = 6, load = 6; public bool on;
        }
        public SaltTruck saltTruck; public float[] saltMap;
        const float SALT_CAP = 6;

        void BuildSaltTruck(float x, float z, float yaw)
        {
            var S = saltTruck = new SaltTruck { x = x, z = z, yaw = yaw }; saltMap = new float[NV];
            S.g = U.Node("salt truck", world);
            foreach (var sx in new[] { -1.1f, 1.1f }) { var p = U.Node("steer", S.g, sx, 0.55f, 3.6f); S.frontPiv.Add(p); S.frontW.Add(U.Node("wheel", p)); }
            foreach (var z0 in new[] { -1.3f, -2.55f }) foreach (var sx in new[] { -1.12f, 1.12f }) S.rear.Add(U.Node("wheel", S.g, sx, 0.55f, z0));
            S.spinner = U.Node("spinner", S.g, 0, 0.95f, -3.95f); S.salt = U.Node("salt", S.g, 0, 2.55f, -1.2f);
            var model = Models.Instance("salttruck");
            if (model)
            {
                var wheels = new List<Transform>(S.frontW); wheels.AddRange(S.rear);
                var rep = Models.Attach(model, new Dictionary<string, Transform> { { "body", S.g }, { "spinner", S.spinner }, { "salt", S.salt } }, wheels);
                Debug.Log($"salttruck.glb: {rep.found.Count} parts; missing {string.Join(", ", rep.missing)}");
                Destroy(model.gameObject);
            }
            else { Kit.Box(2.4f, 2.2f, 7.6f, Mats.Std(0xd9a520, 0.5f), 0, 1.6f, 0, S.g); }
            S.y = snowTyreSupport(x, z);
        }
        Vector2[] saltPts(float x, float z, float yaw) { float s = Mathf.Sin(yaw), c = Mathf.Cos(yaw); return new[] { new Vector2(x + s * 3.4f, z + c * 3.4f), new Vector2(x, z), new Vector2(x - s * 3.4f, z - c * 3.4f) }; }

        float updateSaltTruck(Inp inp, float dt, bool act)
        {
            var S = saltTruck; if (S == null) return 0;
            float thr = act ? inp.fwd - inp.back : 0;
            if (thr != 0) S.v += thr * (S.v * thr >= 0 ? 2.6f : 7.5f) * dt; else S.v *= Mathf.Max(0, 1 - dt * 1.2f);
            S.v = capSpeed(S.v, -3, gearTop("salt"), dt); if (Mathf.Abs(S.v) < 0.03f && thr == 0) S.v = 0;
            S.steer += ((act ? inp.left - inp.right : 0) * 0.55f - S.steer) * Mathf.Min(1, dt * 3);
            if (S.v != 0)
            {
                float ny = S.yaw + S.v * Mathf.Tan(S.steer) / 5.2f * dt, nx = S.x + Mathf.Sin(ny) * S.v * dt, nz = S.z + Mathf.Cos(ny) * S.v * dt;
                bool hitAt(float x, float z, float y) { foreach (var p in saltPts(x, z, y)) if (obstacleHit(p.x, p.y, 1.25f * jamR("salt"), "salt")) return true; return false; }
                bool hit = hitAt(nx, nz, ny) && !hitAt(S.x, S.z, S.yaw); if (act) jamTick("salt", hit, thr != 0, dt);
                if (hit) { Sfx.Thump(0.08f); S.v *= -0.2f; } else { S.x = nx; S.z = nz; S.yaw = ny; S.spin += S.v * dt / 0.55f; }
            }
            if (act) S.width = clamp(S.width + (inp.dump - inp.curl) * 3 * dt, 3, Profile.Owns(WideSaltRotor) ? 13 : 10);
            float c = Mathf.Cos(S.yaw), s = Mathf.Sin(S.yaw), k = Mathf.Min(1, dt * 8); var hc = new float[4]; int q0 = 0;
            // tyres sink through soft snow almost to the pavement
            foreach (var (lx, lz) in new[] { (-1.1f, 3.6f), (1.1f, 3.6f), (-1.1f, -2f), (1.1f, -2f) }) { float px = S.x + c * lx + s * lz, pz = S.z - s * lx + c * lz; hc[q0++] = snowTyreSupport(px, pz); }
            S.y = lerp(S.y, (hc[0] + hc[1] + hc[2] + hc[3]) / 4, k); S.pitch = lerp(S.pitch, Mathf.Atan2((hc[0] + hc[1]) / 2 - (hc[2] + hc[3]) / 2, 5.6f), k); S.roll = lerp(S.roll, Mathf.Atan2((hc[1] + hc[3]) / 2 - (hc[0] + hc[2]) / 2, 2.2f), k);
            bool spreading = IgnitionOn("salt") && S.on && S.load > 0 && Mathf.Abs(S.v) > 0.3f;
            if (spreading)
            {
                // salt lands in a band behind the spinner, as wide as the setting
                float use = 0.02f * S.width * Mathf.Abs(S.v) * dt * 0.05f; S.load = Mathf.Max(0, S.load - use);
                int n = Mathf.Max(3, Mathf.RoundToInt(S.width / CS));
                for (int q = 0; q < n; q++)
                {
                    float lx = -S.width / 2 + S.width * (q + 0.5f) / n, back = 4.6f + rnd() * 1.2f, px = S.x - s * back + c * lx, pz = S.z - c * back - s * lx;
                    int i = Mathf.RoundToInt((px + HALF) / CS), j = Mathf.RoundToInt((pz + HALF) / CS); if (i < 3 || j < 3 || i > N - 3 || j > N - 3) continue;
                    int kk = j * ROW + i; if (kind[kk] >= 7) continue; saltMap[kk] = Mathf.Min(1.5f, saltMap[kk] + 0.6f);
                }
                if (S.load <= 0) { S.on = false; Toast("Saltet är slut", 1.6f); }
            }
            S.spinA += (spreading ? 18 : 0) * dt;
            S.g.SetPositionAndRotation(new Vector3(S.x, S.y, S.z), U.YXZ(-S.pitch, S.yaw, S.roll));
            for (int i = 0; i < S.frontPiv.Count; i++) { S.frontPiv[i].localRotation = U.Ry(S.steer); S.frontW[i].localRotation = U.Rx(S.spin); }
            foreach (var w in S.rear) w.localRotation = U.Rx(S.spin);
            S.spinner.localRotation = U.Ry(S.spinA);
            S.salt.localPosition = new Vector3(0, 2.55f - (1 - S.load / SALT_CAP) * 1.2f, -1.2f); S.salt.localScale = new Vector3(lerp(0.6f, 1, S.load / SALT_CAP), 1, 1);
            return Mathf.Abs(thr);
        }
        // salt melts the snow it lies on: thin snow first, a little each second, and the salt is used up doing it
        int saltRow;
        void updateSalt(float dt)
        {
            if (saltMap == null) return;
            for (int r = 0; r < 12; r++)
            {
                saltRow = (saltRow + 1) % (N + 1); int j = saltRow;
                for (int i = 0; i <= N; i++)
                {
                    int k = j * ROW + i; if (saltMap[k] <= 0.01f) continue;
                    float depth = h[k] - gnd[k], melt = Mathf.Min(depth, 0.004f * saltMap[k] * (dt * (N + 1) / 12f));
                    if (melt > 0) { h[k] -= melt; dirtyCell(k); }
                    saltMap[k] = Mathf.Max(0, saltMap[k] - melt * 2 - 0.0005f);
                }
            }
        }
    }
}
