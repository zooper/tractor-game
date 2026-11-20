using UnityEngine;
using UnityEngine.InputSystem;

namespace Backlot
{
    // What the controls ask for this frame, each 0..1 (keys give 0 or 1, the sticks and triggers anything between).
    // Keys as in the web version: W/S drive, A/D steer, I/K arm up/down, J/L curl/dump (or slew), Q/E swing,
    // R/F stick (or reach), arrows as I/K/J/L. A controller works like Farming Simulator's defaults: the triggers
    // drive, the left stick steers, LB + right stick works the arm and bucket, RB + right stick the second pair.
    public struct Inp
    {
        public float fwd, back, left, right, up, down, curl, dump, swingL, swingR, stickOut, stickIn, lookL, lookR;

        static float K(Keyboard kb, Key k) => kb != null && kb[k].isPressed ? 1 : 0;
        static float dz(float v) => Mathf.Abs(v) < 0.15f ? 0 : (v - Mathf.Sign(v) * 0.15f) / 0.85f;

        public static Inp? Override; // set by AutoTest
        public static Inp Read(Game G)
        {
            if (Override.HasValue) { G.padLook = Vector2.zero; return Override.Value; }
            var kb = Keyboard.current; var i = new Inp();
            if (Hud.I != null && Hud.I.Blocking) return i;
            i.fwd = K(kb, Key.W); i.back = K(kb, Key.S); i.left = K(kb, Key.A); i.right = K(kb, Key.D);
            i.up = Mathf.Max(K(kb, Key.I), K(kb, Key.UpArrow)); i.down = Mathf.Max(K(kb, Key.K), K(kb, Key.DownArrow));
            i.curl = Mathf.Max(K(kb, Key.J), K(kb, Key.LeftArrow)); i.dump = Mathf.Max(K(kb, Key.L), K(kb, Key.RightArrow));
            i.swingL = K(kb, Key.Q); i.swingR = K(kb, Key.E); i.stickOut = K(kb, Key.R); i.stickIn = K(kb, Key.F);
            i.lookL = K(kb, Key.Z); i.lookR = K(kb, Key.V);
            var p = Gamepad.current;
            if (p != null)
            {
                float lx = dz(p.leftStick.x.ReadValue()), rx = dz(p.rightStick.x.ReadValue()), ry = -dz(p.rightStick.y.ReadValue());
                bool lb = p.leftShoulder.isPressed, rb = p.rightShoulder.isPressed;
                bool exc = G.active == "exc", fm = G.active == "harv" || G.active == "fwd";
                bool hyd = lb || (rb && !exc && !fm), arm2 = rb && (exc || fm);
                i.fwd = Mathf.Max(i.fwd, p.rightTrigger.ReadValue()); i.back = Mathf.Max(i.back, p.leftTrigger.ReadValue());
                i.left = Mathf.Max(i.left, Mathf.Max(0, -lx)); i.right = Mathf.Max(i.right, Mathf.Max(0, lx));
                if (hyd) { i.up = Mathf.Max(i.up, Mathf.Max(0, ry)); i.down = Mathf.Max(i.down, Mathf.Max(0, -ry)); i.curl = Mathf.Max(i.curl, Mathf.Max(0, -rx)); i.dump = Mathf.Max(i.dump, Mathf.Max(0, rx)); }
                if (arm2) { i.swingL = Mathf.Max(i.swingL, Mathf.Max(0, -rx)); i.swingR = Mathf.Max(i.swingR, Mathf.Max(0, rx)); i.stickOut = Mathf.Max(i.stickOut, Mathf.Max(0, -ry)); i.stickIn = Mathf.Max(i.stickIn, Mathf.Max(0, ry)); }
                if (!hyd && !arm2) { G.padLook = new Vector2(rx, ry); } else G.padLook = Vector2.zero;
            }
            else G.padLook = Vector2.zero;
            return i;
        }
    }
}
