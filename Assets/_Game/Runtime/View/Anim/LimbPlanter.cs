using System;
using System.Collections.Generic;
using CriticalMass.Runtime.View.Art;
using UnityEngine;

namespace CriticalMass.Runtime.View.Anim
{
    /// <summary>
    /// Keeps the hands and feet of the painted kaiju where they touch the ground. Their clips plant by themselves on a straight way at the
    /// right pace; this takes up the rest: curves, starting and stopping, turning on the spot, two walks mixed. View only.
    /// How: a few points of the skin of each hand and foot are known (Art/_source~/new_models/kaiju_touch_points.py). While one of them is
    /// on the ground, whatever it moved since the last picture is taken back by bending the limb (two bones, the hand or foot keeps its
    /// turn). In the air that shift fades. A limb pulled too far takes a step of its own; standing still, all of them step home.
    /// It replaces KaijuAnimator's older foot lock for these bodies: that one turned only the thigh and held a foot by the height of its
    /// ankle, which on these bodies rises while the toes are still down.
    /// </summary>
    public sealed class LimbPlanter
    {
        /// <summary>Shares of the body's height: a point this near the ground touches it; the furthest a limb is held back before it steps;
        /// how high that step goes; and how far off it may stay when standing.</summary>
        public const float Touch = 0.006f, MaxShift = 0.09f, StepLift = 0.04f, RestShift = 0.01f;
        /// <summary>The fade of the shift in the air (1/s), the length of a step (s).</summary>
        public const double FadeRate = 14, StepSeconds = 0.22;
        /// <summary>The first frame of Idle must have its hands and feet within this share of the height of the table's, or the table is not
        /// this file's and nothing is planted.</summary>
        public const float SameBody = 0.02f;

        sealed class Limb
        {
            public readonly string Upper, Middle, End, Toe;
            public readonly Vector3 Joint;       // left, up, forward: End in the first frame of Idle, the model's own size
            public readonly Vector4[] Points;    // the same for the points; w = 1: carried by Toe

            public Limb(string upper, string middle, string end, string toe, Vector3 joint, params Vector4[] points)
            {
                Upper = upper; Middle = middle; End = end; Toe = toe; Joint = joint; Points = points;
            }
        }

        static readonly Dictionary<string, Limb[]> Tables = new Dictionary<string, Limb[]>
        {
            // kaiju_touch_points.py kaiju_adult_match_story.glb grown
            ["Kaiju_Grown"] = new[]
            {
                new Limb("Thigh_L", "Shin_L", "Foot_L", "Toes_L", new Vector3(0.699f, 0.415f, -1.167f),
                    new Vector4(0.690f, 0.000f, -0.285f, 1f), new Vector4(1.172f, 0.003f, -0.910f, 1f), new Vector4(0.482f, 0.000f, -0.887f, 1f), new Vector4(1.091f, 0.002f, -0.519f, 1f), new Vector4(0.379f, 0.000f, -0.331f, 1f), new Vector4(0.886f, 0.003f, -0.801f, 1f), new Vector4(0.710f, 0.000f, -1.064f, 0f), new Vector4(0.476f, 0.000f, -0.588f, 1f)),
                new Limb("Thigh_R", "Shin_R", "Foot_R", "Toes_R", new Vector3(-0.699f, 0.415f, -0.998f),
                    new Vector4(-0.690f, 0.000f, -0.115f, 1f), new Vector4(-1.172f, 0.003f, -0.740f, 1f), new Vector4(-0.482f, 0.000f, -0.717f, 1f), new Vector4(-1.091f, 0.002f, -0.350f, 1f), new Vector4(-0.379f, 0.000f, -0.161f, 1f), new Vector4(-0.886f, 0.003f, -0.631f, 1f), new Vector4(-0.710f, 0.000f, -0.894f, 0f), new Vector4(-0.476f, 0.000f, -0.418f, 1f)),
                new Limb("Arm_L", "Forearm_L", "Fist_L", null, new Vector3(1.682f, 0.524f, 0.684f),
                    new Vector4(1.881f, 0.001f, 1.387f, 0f), new Vector4(1.174f, 0.000f, 0.053f, 0f), new Vector4(2.304f, 0.000f, 0.379f, 0f), new Vector4(1.138f, 0.000f, 0.928f, 0f), new Vector4(2.283f, 0.000f, 0.942f, 0f), new Vector4(1.733f, 0.000f, 0.067f, 0f), new Vector4(1.801f, 0.000f, 0.947f, 0f), new Vector4(1.454f, 0.000f, 1.289f, 0f)),
                new Limb("Arm_R", "Forearm_R", "Fist_R", null, new Vector3(-1.682f, 0.524f, 0.515f),
                    new Vector4(-1.881f, 0.001f, 1.217f, 0f), new Vector4(-1.174f, 0.000f, -0.117f, 0f), new Vector4(-2.304f, 0.000f, 0.209f, 0f), new Vector4(-1.138f, 0.000f, 0.758f, 0f), new Vector4(-2.283f, 0.000f, 0.772f, 0f), new Vector4(-1.733f, 0.000f, -0.102f, 0f), new Vector4(-1.801f, 0.000f, 0.777f, 0f), new Vector4(-1.454f, 0.000f, 1.119f, 0f))
            },
            // kaiju_touch_points.py kaiju_hatchling_match.glb young
            ["YoungKaijuHatchling"] = new[]
            {
                new Limb("Thigh_L", "Shin_L", "Foot_L", "Toe_L", new Vector3(0.513f, 0.197f, -0.743f),
                    new Vector4(0.509f, -0.000f, -0.278f, 1f), new Vector4(0.519f, 0.000f, -0.688f, 0f), new Vector4(0.796f, -0.000f, -0.457f, 1f), new Vector4(0.396f, 0.000f, -0.438f, 1f), new Vector4(0.622f, 0.000f, -0.407f, 1f), new Vector4(0.399f, 0.000f, -0.595f, 1f), new Vector4(0.345f, -0.000f, -0.303f, 1f), new Vector4(0.612f, 0.001f, -0.550f, 1f)),
                new Limb("Thigh_R", "Shin_R", "Foot_R", "Toe_R", new Vector3(-0.513f, 0.197f, -0.666f),
                    new Vector4(-0.509f, -0.000f, -0.202f, 1f), new Vector4(-0.519f, -0.000f, -0.612f, 0f), new Vector4(-0.796f, -0.000f, -0.380f, 1f), new Vector4(-0.396f, 0.000f, -0.361f, 1f), new Vector4(-0.622f, 0.000f, -0.330f, 1f), new Vector4(-0.399f, -0.000f, -0.519f, 1f), new Vector4(-0.345f, -0.000f, -0.226f, 1f), new Vector4(-0.612f, 0.001f, -0.473f, 1f)),
                new Limb("UArm_L", "FArm_L", "Hand_L", null, new Vector3(0.797f, 0.240f, 0.601f),
                    new Vector4(0.882f, 0.002f, 0.940f, 0f), new Vector4(0.960f, 0.000f, 0.288f, 0f), new Vector4(0.466f, 0.000f, 0.633f, 0f), new Vector4(1.113f, 0.000f, 0.693f, 0f), new Vector4(0.682f, 0.000f, 0.346f, 0f), new Vector4(0.738f, 0.000f, 0.706f, 0f), new Vector4(0.586f, 0.000f, 0.871f, 0f), new Vector4(1.108f, 0.000f, 0.486f, 0f)),
                new Limb("UArm_R", "FArm_R", "Hand_R", null, new Vector3(-0.797f, 0.240f, 0.524f),
                    new Vector4(-0.882f, 0.002f, 0.863f, 0f), new Vector4(-0.960f, 0.000f, 0.211f, 0f), new Vector4(-0.466f, 0.000f, 0.556f, 0f), new Vector4(-1.113f, 0.000f, 0.617f, 0f), new Vector4(-0.682f, 0.000f, 0.269f, 0f), new Vector4(-0.738f, 0.000f, 0.630f, 0f), new Vector4(-0.586f, 0.000f, 0.794f, 0f), new Vector4(-1.108f, 0.000f, 0.410f, 0f))
            },
            // kaiju_touch_points.py kaiju_juvenile_DRAFT_match.glb young
            ["YoungKaijuJuvenile"] = new[]
            {
                new Limb("Thigh_L", "Shin_L", "Foot_L", "Toe_L", new Vector3(0.721f, 0.284f, -1.075f),
                    new Vector4(0.714f, -0.000f, -0.415f, 1f), new Vector4(1.078f, 0.002f, -0.882f, 1f), new Vector4(0.559f, 0.000f, -0.865f, 1f), new Vector4(0.956f, -0.000f, -0.547f, 1f), new Vector4(0.482f, -0.000f, -0.450f, 1f), new Vector4(0.860f, 0.002f, -0.801f, 1f), new Vector4(0.729f, -0.000f, -0.998f, 0f), new Vector4(1.122f, -0.000f, -0.669f, 1f)),
                new Limb("Thigh_R", "Shin_R", "Foot_R", "Toe_R", new Vector3(-0.721f, 0.284f, -0.952f),
                    new Vector4(-0.714f, 0.000f, -0.293f, 1f), new Vector4(-1.078f, 0.002f, -0.759f, 1f), new Vector4(-0.559f, 0.000f, -0.743f, 1f), new Vector4(-0.956f, 0.000f, -0.424f, 1f), new Vector4(-0.482f, 0.000f, -0.327f, 1f), new Vector4(-0.860f, 0.002f, -0.678f, 1f), new Vector4(-0.729f, 0.000f, -0.875f, 0f), new Vector4(-1.122f, 0.000f, -0.546f, 1f)),
                new Limb("UArm_L", "FArm_L", "Hand_L", null, new Vector3(1.180f, 0.350f, 0.839f),
                    new Vector4(1.315f, 0.002f, 1.338f, 0f), new Vector4(1.424f, 0.000f, 0.406f, 0f), new Vector4(0.855f, 0.000f, 1.041f, 0f), new Vector4(1.644f, 0.000f, 0.985f, 0f), new Vector4(1.261f, 0.000f, 1.026f, 0f), new Vector4(1.257f, 0.000f, 0.660f, 0f), new Vector4(1.636f, 0.000f, 0.690f, 0f), new Vector4(1.014f, 0.000f, 1.269f, 0f)),
                new Limb("UArm_R", "FArm_R", "Hand_R", null, new Vector3(-1.180f, 0.350f, 0.717f),
                    new Vector4(-1.315f, 0.002f, 1.216f, 0f), new Vector4(-1.424f, 0.000f, 0.283f, 0f), new Vector4(-0.855f, 0.000f, 0.919f, 0f), new Vector4(-1.644f, 0.000f, 0.863f, 0f), new Vector4(-1.261f, 0.000f, 0.904f, 0f), new Vector4(-1.257f, 0.000f, 0.538f, 0f), new Vector4(-1.636f, 0.000f, 0.568f, 0f), new Vector4(-1.014f, 0.000f, 1.146f, 0f))
            },
        };

        /// <summary>True when this body's touch points are known.</summary>
        public static bool Knows(ModelSpec spec) => spec != null && spec.AssetPath != null && Tables.ContainsKey(System.IO.Path.GetFileNameWithoutExtension(spec.AssetPath));

        sealed class State
        {
            public Transform Upper, Middle, End;
            public Transform[] Carrier;
            public Vector3[] Local, Now, Last;
            public bool[] Low, WasLow;
            public bool Seen;             // Last and WasLow are from the picture before
            public Vector3 Shift, StepFrom;
            public float Up;              // out of the ground, after two poses were mixed
            public double Step = -1;      // 0 to 1 while it steps
        }

        readonly ModelView _m;
        readonly State[] _limbs;
        readonly float _height;
        Vector3 _rootWas;
        bool _placed;

        /// <summary>Steps it took by itself since it was made.</summary>
        public int Steps { get; private set; }
        /// <summary>How far a limb is held from where its clip puts it now, the largest of the four, units.</summary>
        public float Shift { get { float s = 0; foreach (State l in _limbs) s = Mathf.Max(s, l.Shift.magnitude); return s; } }

        /// <summary>For this model, or null when its touch points are not known or do not fit it. Poses the model (the first frame of Idle).</summary>
        public static LimbPlanter For(ModelView m)
        {
            if (m == null || !Knows(m.Spec) || !m.HasClip(ArtMapping.Idle)) return null;
            m.BeginPose();
            m.Pose(ArtMapping.Idle, 0, 1f, true);
            if (!m.Evaluate(true)) return null;
            Limb[] table = Tables[System.IO.Path.GetFileNameWithoutExtension(m.Spec.AssetPath)];
            var p = new LimbPlanter(m, table.Length);
            for (int i = 0; i < table.Length; i++)
            {
                State s = p.Bind(table[i], out float off);
                if (s == null || off > SameBody * m.Spec.Height)
                {
                    Debug.LogWarning($"[LimbPlanter] {m.Spec.Key}: {table[i].End} is {off:F3} u from where the table has it; its hands and feet are not planted (run kaiju_touch_points.py)");
                    return null;
                }
                p._limbs[i] = s;
            }
            return p;
        }

        LimbPlanter(ModelView m, int limbs)
        {
            _m = m;
            _limbs = new State[limbs];
            _height = m.Spec.Height;
        }

        float Size => _m.BaseScale.y > 0 ? _m.Transform.localScale.y / _m.BaseScale.y : 1f;

        /// <summary>A place in the body's own (left, up, forward), as the world has it now.</summary>
        Vector3 Place(Vector3 p)
        {
            Quaternion front = _m.Transform.rotation * Quaternion.Inverse(Quaternion.Euler(0f, _m.Spec.ArtYawDeg, 0f));
            return _m.Transform.position + front * new Vector3(-p.x, p.y, p.z) * Size;
        }

        State Bind(Limb t, out float off)
        {
            off = float.PositiveInfinity;
            var s = new State { Upper = _m.Bone(t.Upper), Middle = _m.Bone(t.Middle), End = _m.Bone(t.End) };
            Transform toe = t.Toe != null ? _m.Bone(t.Toe) : null;
            if (s.Upper == null || s.Middle == null || s.End == null || (t.Toe != null && toe == null)) return null;
            off = Vector3.Distance(s.End.position, Place(t.Joint)) / Mathf.Max(1e-3f, Size);
            int n = t.Points.Length;
            s.Carrier = new Transform[n];
            s.Local = new Vector3[n];
            s.Now = new Vector3[n];
            s.Last = new Vector3[n];
            s.Low = new bool[n];
            s.WasLow = new bool[n];
            for (int i = 0; i < n; i++)
            {
                s.Carrier[i] = t.Points[i].w > 0.5f ? toe : s.End;
                s.Local[i] = s.Carrier[i].InverseTransformPoint(Place(t.Points[i]));
            }
            return s;
        }

        /// <summary>Forget the last picture (hidden, thrown to another place, a new match).</summary>
        public void Reset()
        {
            _placed = false;
            foreach (State l in _limbs) { l.Seen = false; l.Shift = Vector3.zero; l.Up = 0; l.Step = -1; }
        }

        /// <summary>After the pose of this picture is on the bones. feet, hands: these stand or walk (else they belong to the clip). standing:
        /// it neither moves nor walks. dt 0 (the clock is held, or the same moment twice): the same shifts again.</summary>
        public void Apply(bool feet, bool hands, bool standing, double dt)
        {
            Vector3 root = _m.Transform.position;
            float size = Size, tall = _height * size;
            if (_placed && (root - _rootWas).sqrMagnitude > 0.25f * tall * tall) Reset();
            _rootWas = root;
            _placed = true;
            if (dt > 0)
            {
                for (int i = 0; i < _limbs.Length; i++) Follow(_limbs[i], i < 2 ? feet : hands, root.y, tall, dt);
                StartStep(standing, tall);
                StartStep(standing, tall);
            }
            foreach (State l in _limbs)
            {
                Vector3 d = l.Shift;
                d.y += l.Up;
                if (l.Step >= 0) d.y += StepLift * tall * Mathf.Sin(Mathf.PI * (float)l.Step);
                if (d.sqrMagnitude > 1e-8f) Bend(l, d);
            }
        }

        static void Follow(State l, bool on, float ground, float tall, double dt)
        {
            float lowest = float.PositiveInfinity, best = float.PositiveInfinity;
            int touching = -1;
            bool anyLow = false;
            for (int i = 0; i < l.Local.Length; i++)
            {
                Vector3 p = l.Now[i] = l.Carrier[i].TransformPoint(l.Local[i]);
                float y = p.y - ground;
                lowest = Mathf.Min(lowest, y);
                anyLow |= l.Low[i] = y < Touch * tall;
                if (!l.Seen || !l.Low[i] || !l.WasLow[i] || y + l.Last[i].y - ground >= best) continue;
                best = y + l.Last[i].y - ground;
                touching = i;
            }
            if (l.Step >= 0)
            {
                l.Step += dt / StepSeconds;
                float u = (float)l.Step;
                l.Shift = u < 1f ? l.StepFrom * (1f - u * u * (3f - 2f * u)) : Vector3.zero;
                if (u >= 1f) l.Step = -1;
            }
            else if (on && touching >= 0)
            {
                Vector3 moved = l.Now[touching] - l.Last[touching];
                l.Shift -= new Vector3(moved.x, 0f, moved.z);
            }
            else if (!on || !anyLow) l.Shift *= (float)Math.Exp(-FadeRate * dt);
            l.Up = on ? Mathf.Max(0f, -lowest) : 0f;
            l.Seen = on;
            Array.Copy(l.Now, l.Last, l.Now.Length);
            Array.Copy(l.Low, l.WasLow, l.Low.Length);
        }

        /// <summary>The limb that is furthest off steps, alone or with the one across (left foot and right hand).</summary>
        void StartStep(bool standing, float tall)
        {
            float far = (standing ? RestShift : MaxShift) * tall;
            State pick = null;
            for (int i = 0; i < _limbs.Length; i++)
            {
                State l = _limbs[i];
                if (l.Step >= 0 || !l.Seen || l.Shift.magnitude <= far) continue;
                bool free = true;
                for (int k = 0; k < _limbs.Length; k++) free &= _limbs[k].Step < 0 || k == 3 - i;   // 0, 1 feet, 2, 3 hands, left first
                if (!free) continue;
                far = l.Shift.magnitude;
                pick = l;
            }
            if (pick == null) return;
            pick.Step = 0;
            pick.StepFrom = pick.Shift;
            Steps++;
        }

        /// <summary>Moves the end of the limb by d: the middle joint opens or closes, then the whole limb turns; the end keeps its turn.</summary>
        static void Bend(State l, Vector3 d)
        {
            Vector3 a = l.Upper.position, b = l.Middle.position, c = l.End.position, goal = c + d;
            Quaternion keep = l.End.rotation;
            float ab = Vector3.Distance(a, b), bc = Vector3.Distance(b, c);
            if (ab < 1e-4f || bc < 1e-4f) return;
            float reach = Mathf.Clamp(Vector3.Distance(a, goal), Mathf.Abs(ab - bc) * 1.01f, (ab + bc) * 0.999f);
            Vector3 axis = Vector3.Cross(a - b, c - b);
            if (axis.sqrMagnitude > 1e-10f)
            {
                float now = Vector3.Angle(a - b, c - b), want = Mathf.Acos(Mathf.Clamp((ab * ab + bc * bc - reach * reach) / (2f * ab * bc), -1f, 1f)) * Mathf.Rad2Deg;
                l.Middle.rotation = Quaternion.AngleAxis(want - now, axis.normalized) * l.Middle.rotation;
            }
            l.Upper.rotation = Quaternion.FromToRotation(l.End.position - a, goal - a) * l.Upper.rotation;
            l.End.rotation = keep;
        }
    }
}
