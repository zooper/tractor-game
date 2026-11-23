using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using static Backlot.U;

namespace Backlot
{
    // The chase camera behind the machine (drag with the mouse to orbit, scroll to zoom) and the view from the cab
    // (C switches; Z / V or the mouse look round). Ported from updateCamera. The camera's projection is mirrored left
    // to right: the game's coordinates are three.js's right-handed ones, and this turns Unity's picture into theirs.
    public partial class Game
    {
        public Camera cam;
        public string camMode = "chase";
        public float camOff = 0.5f, camPitch = 0.62f, camDist = 15, lookYaw, lookPitch, lookKey;
        float? camYaw;
        public Vector2 padLook;

        void BuildCamera()
        {
            if (VILLAGE) { camOff = 1.73f; camDist = 12; }
            var go = new GameObject("Camera"); go.transform.SetParent(transform, false); go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
            cam.fieldOfView = 50; cam.nearClipPlane = 0.1f; cam.farClipPlane = 700;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex(0xefe2bd).linear;
            var d = go.AddComponent<UniversalAdditionalCameraData>();
            d.renderPostProcessing = true; d.antialiasing = AntialiasingMode.None; d.renderShadows = true;
            go.AddComponent<AudioListener>();
        }

        internal void RefreshCabFieldOfView()
        {
            if(cam) cam.fieldOfView=camMode=="cab" ? Mathf.Min(104,(active=="salt"?84:active=="loader"||active=="blower"?73:65)+Settings.CabViewOffset) : 50;
        }

        void UpdateCamera(float dt)
        {
            // mouse: drag orbits (chase) or looks (cab), the wheel zooms
            var ms = Mouse.current;
            if (ms != null && (Hud.I == null || !Hud.I.Blocking))
            {
                var d = ms.delta.ReadValue();
                if (!Hud.I.OverMouseControls(ms.position.ReadValue()) && !TryCabClick(ms) && (ms.rightButton.isPressed || (camMode == "chase" && ms.leftButton.isPressed)))
                {
                    if (camMode == "chase") { float dy = -d.x * 0.006f; camOff += dy; if (camYaw.HasValue) camYaw += dy; camPitch = clamp(camPitch - d.y * 0.004f, 0.12f, 1.35f); }
                    else { lookYaw = clamp(lookYaw - d.x * 0.004f, -2.4f, 2.4f); lookPitch = clamp(lookPitch + d.y * 0.003f, -0.8f, 0.6f); }
                }
                float sc = ms.scroll.ReadValue().y;
                if (sc != 0 && camMode == "chase") camDist = clamp(camDist * (1 - Mathf.Sign(sc) * 0.08f), 6, 34);
            }
            if (padLook != Vector2.zero)
            {
                if (camMode == "chase") { float dy = -padLook.x * 2.4f * dt; camOff += dy; if (camYaw.HasValue) camYaw += dy; camPitch = clamp(camPitch + padLook.y * 1.4f * dt, 0.12f, 1.35f); }
                else { lookYaw = clamp(lookYaw - padLook.x * 2.2f * dt, -2.4f, 2.4f); lookPitch = clamp(lookPitch - padLook.y * 1.5f * dt, -0.8f, 0.6f); }
            }
            var inp = lastInp; lookKey = lerp(lookKey, (inp.lookL - inp.lookR) * 1.2f, Mathf.Min(1, dt * 6));

            var P = Me(); bool isL = active == "loader";
            var F = FMc;
            float followYaw = active == "blower" ? blower.yaw : active == "salt" ? saltTruck.yaw : active == "lorry" ? lorry.yaw : F != null ? F.yaw : isL ? loader.tR + (camMode=="cab" ? 0 : loader.phi * 0.5f) : exc.yaw + exc.sw;
            Vector3 pos, target;
            if (camMode == "chase")
            {
                float want = followYaw + PI + camOff;
                if (!camYaw.HasValue) camYaw = want;
                float dd = wrap(want - camYaw.Value); camYaw += dd * Mathf.Min(1, dt * 2.2f);
                float lead = isL ? loader.yaw : followYaw;
                float tx = P.x + Mathf.Sin(lead) * (isL ? 1.5f : 2.2f), tz = P.z + Mathf.Cos(lead) * (isL ? 1.5f : 2.2f), ty = P.y + 1.6f;
                float cy = camYaw.Value, cx = tx + Mathf.Sin(cy) * Mathf.Cos(camPitch) * camDist, cz = tz + Mathf.Cos(cy) * Mathf.Cos(camPitch) * camDist;
                float yy = Mathf.Max(ty + Mathf.Sin(camPitch) * camDist, heightAt(cx, cz) + 0.8f);
                pos = new Vector3(cx, yy, cz); target = new Vector3(tx, ty, tz);
            }
            else
            {
                float look = lookYaw + lookKey, lean = Mathf.Sin(look) * 0.13f, fwd = Mathf.Abs(Mathf.Sin(look)) * 0.05f;
                pos = active == "blower" ? blower.g.TransformPoint(new Vector3(lean,1.85f,.05f+fwd)) : active == "salt" ? saltTruck.g.TransformPoint(new Vector3(0.5f + lean, 2.55f, 2.45f + fwd)) : active == "lorry" ? lorry.g.TransformPoint(new Vector3(0.5f + lean, 2.55f, 2.45f + fwd)) : F != null ? F.g.TransformPoint(new Vector3(F.eye[0] + lean, F.eye[1], F.eye[2] + fwd)) : isL ? loader.g.TransformPoint(new Vector3(lean, 2.75f, -0.45f + fwd)) : exc.house.TransformPoint(new Vector3(0.68f + lean, 1.95f, 0.3f + fwd));
                float y = followYaw + lookYaw + lookKey, p = (F != null ? -0.18f : isL ? -0.22f : -0.3f) + lookPitch;
                target = pos + new Vector3(Mathf.Sin(y) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Cos(y) * Mathf.Cos(p));
            }
            if(RinkService)
            {
                var point=walking?pedestrian:RinkResurfacer.position;
                var heading=walking?Quaternion.Euler(0,walkYaw*Mathf.Rad2Deg,0):RinkResurfacer.rotation;
                target=point+Vector3.up*.85f; pos=point+heading*new Vector3(0,2.55f,-3.8f);
                pos.y=Mathf.Max(pos.y,heightAt(pos.x,pos.z)+1);
                if(resurfacing&&camMode=="cab")
                {
                    pos=RinkResurfacer.TransformPoint(new Vector3(.33f,1.76f,-.43f));
                    target=pos+heading*(Quaternion.Euler(15-lookPitch*Mathf.Rad2Deg,lookYaw*Mathf.Rad2Deg,0)*Vector3.forward);
                }
            }
            if (VILLAGE) UpdateDepotRoof(pos, new Vector3(P.x, P.y + 1.5f, P.z));
            RefreshCabFieldOfView();
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation(target - pos, Vector3.up);
            // The authored seat and steering wheel are also visible through the exterior glass.
            UpdateLoaderGlass(camMode == "cab" && isL&&!RinkService);
            if (camMode == "cab" && isL&&!RinkService) UpdateLoaderGauges();
            else if (camMode == "cab") UpdateOtherDashboard();
            UpdateCabKeys();
            if (exc.cabInterior) exc.cabInterior.gameObject.SetActive(camMode == "cab" && active == "exc");
            if (harv != null) foreach (var Mc in new[] { harv, fwd }) if (Mc.cabInterior) Mc.cabInterior.gameObject.SetActive(camMode == "cab" && F == Mc);
            // mirror the picture (see the class comment): flip clip-space x
            cam.ResetProjectionMatrix();
            cam.projectionMatrix = Matrix4x4.Scale(new Vector3(-1, 1, 1)) * cam.projectionMatrix;
            UpdateRearViews();
            // the sun's shadows follow the machine
            sunT.position = new Vector3(P.x + 16, 26, P.z + 10);
            // Direction is defined by the simulation clock or the explicit preview preset.
        }
    }
}
