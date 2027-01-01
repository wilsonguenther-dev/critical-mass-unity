using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Anim
{
    /// <summary>
    /// The demo Warrior's raised shield, made to be seen. His Blocking clip holds it upright before his belly: from the game's camera
    /// that is its edge, and his own body covers the rest (in the played match nobody saw what the button did). While the ability is up
    /// the shield arm reaches out ahead, the face leans back towards the camera and the shield is a little larger, through a run and a
    /// swing alike. A blocked blow knocks it back for a moment. View only: what a block does is the sim's.
    /// </summary>
    public static class ShieldHold
    {
        /// <summary>The shield against its own size while it is up.</summary>
        public const float Larger = 1.3f;
        /// <summary>It is almost there on the first frame and whole one or two later (sim seconds).</summary>
        public const float FirstFrame = 0.8f, RiseSeconds = 0.06f, FallSeconds = 0.16f, KickSeconds = 0.22f;
        /// <summary>Where the held shield's middle is, ahead of his feet and above them (u), while nobody has drawn it (see Where).</summary>
        public const float Ahead = 1.1f, Up = 1.3f;
        /// <summary>Where it really is while he shows its front, on average (u): the eye is measured from there. So far ahead that in third person
        /// an eye straight beside him already stands 17 degrees behind the shield.</summary>
        public const float FrontAhead = 1.35f, FrontUp = 1.45f;

        /// <summary>In his own space (x right, y up, z ahead): the upper arm, the forearm, the face of the shield.</summary>
        static readonly Vector3 Elbow = new Vector3(0.25f, -0.25f, 0.93f).normalized, Fore = new Vector3(0.30f, 0.20f, 0.93f).normalized;
        /// <summary>The same arm while the eye is behind him, in third person or as he walks up the screen: lower and out on his shield side, so
        /// half of the round shows beside his shoulder and his head stays free (straight behind his head it read as a big hat); and the arm across
        /// him, for an eye behind his right shoulder, from where the shield side is hidden by his own back.</summary>
        static readonly Vector3 ElbowOut = new Vector3(-0.50f, -0.45f, 0.80f).normalized, ForeOut = new Vector3(-0.45f, -0.10f, 0.90f).normalized;
        static readonly Vector3 ElbowOver = new Vector3(0.48f, -0.25f, 0.84f).normalized, ForeOver = new Vector3(0.52f, 0.10f, 0.85f).normalized;
        /// <summary>Where the face points in the Blocking clip's first pose, measured on WarriorNew.fbx, in his own space.</summary>
        public static readonly Vector3 FaceInClip = new Vector3(0.114f, -0.323f, 0.939f);
        public const string Slot = "handslot.l";

        /// <summary>How far the face may turn aside, lean back and tip forward to be seen (degrees): it still stands between him and the blow.</summary>
        public const float MostYaw = 52f, MostLean = 36f, LeastLean = -12f;
        /// <summary>The same aside while its back shows: farther, and the sword arm of a swing went through it.</summary>
        public const float MostYawBack = 25f;
        /// <summary>The share of the whole round an eye sees. Its front (the stone in the team's colour) is shown as long as it has at least Leave, and
        /// again from Return on; only then its plain back. Straight beside him, whichever way he turns, it is the front.</summary>
        public const float Leave = 0.58f, Return = 0.61f;
        /// <summary>The eye this far (degrees) behind his right shoulder: the arm goes across him; nearer to straight behind him by Near: out again.</summary>
        public const float Over = 18f, Near = 8f;
        /// <summary>It turns to a new place in about three times this (sim seconds).</summary>
        public const float TurnSeconds = 0.07f;
        /// <summary>From its front to its back the face swings far: that takes this long (sim seconds), softly at both ends.</summary>
        public const float ChangeSeconds = 0.28f;
        /// <summary>And it only begins when the eye has asked for it this long without a break: a trembling camera never makes it flicker.</summary>
        public const float SureSeconds = 0.07f;
        /// <summary>The disc (half its width at Larger), his head with the hair (its middle over the head bone, its size), the thickness of his sword arm and the most the shield goes out from the hand to clear them: model units.</summary>
        const float Radius = 0.64f, HeadUp = 0.22f, HeadClear = 0.52f, ArmClear = 0.28f, MostOut = 0.30f;
        /// <summary>The shield's middle from the hand slot in the clip's first pose, in his own space, at its own size.</summary>
        static readonly Vector3 MiddleInClip = new Vector3(-0.082f, -0.135f, 0.273f);

        /// <summary>How he holds it for the eye that looks at him: side 0 in front of him, 1 out on his shield side, -1 across him.</summary>
        public struct View { public bool Set, Inner; public float Side, Yaw, Lean, Asked, Changing, FromSide, FromYaw, FromLean; }

        /// <summary>The turn of the face for an eye (a direction from him, in his own space) that sees its front (+1) or its back (-1), and the share of the round that eye sees.</summary>
        public static float Best(Vector3 eye, float side, out float yaw, out float lean)
        {
            eye *= side;
            float level = Mathf.Sqrt(eye.x * eye.x + eye.z * eye.z), at = Mathf.Atan2(eye.x, eye.z) * Mathf.Rad2Deg;
            float most = side > 0f ? MostYaw : MostYawBack;
            yaw = Mathf.Clamp(at, -most, most);
            float along = level * Mathf.Cos((at - yaw) * Mathf.Deg2Rad);
            lean = Mathf.Clamp(Mathf.Atan2(eye.y, along) * Mathf.Rad2Deg, LeastLean, MostLean);
            return eye.y * Mathf.Sin(lean * Mathf.Deg2Rad) + along * Mathf.Cos(lean * Mathf.Deg2Rad);
        }

        /// <summary>
        /// Turns the held shield to the eye: from every side a big round, never its rim. One lean cannot do it: leant back 30 degrees
        /// it was a thin bar to the high camera as soon as he looked up the screen. He changes between its front and its back at one place when
        /// he turns one way and at another when he turns back, so it never flutters, and it gets there smoothly. dt: sim seconds.
        /// </summary>
        public static void Look(ref View v, Vector3 eye, float dt)
        {
            eye = eye.normalized;
            float front = Best(eye, 1f, out float fy, out float fl), back = Best(eye, -1f, out float by, out float bl);
            bool inner = front < (v.Inner ? Return : Leave) && back > front;
            v.Asked = v.Set && inner != v.Inner ? v.Asked + Mathf.Max(0f, dt) : 0f;
            if (v.Set && inner != v.Inner && v.Asked < SureSeconds) inner = v.Inner;
            if (v.Set && inner != v.Inner) { v.Asked = 0f; v.Changing = ChangeSeconds; v.FromSide = v.Side; v.FromYaw = v.Yaw; v.FromLean = v.Lean; }
            v.Inner = inner;
            float side = 0f;
            if (v.Inner)
            {
                float at = Mathf.Atan2(eye.x, eye.z) * Mathf.Rad2Deg;
                side = at > 0f && 180f - at > (v.Set && v.Side < 0f ? Near : Over) ? -1f : 1f;
            }
            float yaw = inner ? by : fy, lean = inner ? bl : fl;
            if (v.Changing > 0f)
            {
                v.Changing = Mathf.Max(0f, v.Changing - Mathf.Max(0f, dt));
                float s = 1f - v.Changing / ChangeSeconds;
                s = s * s * (3f - 2f * s);
                v.Side = Mathf.Lerp(v.FromSide, side, s);
                v.Yaw = Mathf.Lerp(v.FromYaw, yaw, s);
                v.Lean = Mathf.Lerp(v.FromLean, lean, s);
                return;
            }
            float k = v.Set ? 1f - Mathf.Exp(-Mathf.Max(0f, dt) / TurnSeconds) : 1f;
            v.Set = true;
            v.Side += (side - v.Side) * k;
            v.Yaw += (yaw - v.Yaw) * k;
            v.Lean += (lean - v.Lean) * k;
        }

        /// <summary>Where the face points, in his own space.</summary>
        public static Vector3 Face(View v)
        {
            float y = v.Yaw * Mathf.Deg2Rad, l = v.Lean * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(l) * Mathf.Sin(y), Mathf.Sin(l), Mathf.Cos(l) * Mathf.Cos(y));
        }

        /// <summary>Tests: the eye instead of the camera.</summary>
        public static Vector3? EyeForTests;

        /// <summary>The way from the shield before him to the eye, in his own space (third person stands so near that his chest would tell
        /// another angle). Inside his own eyes: against the look. aim: the turn of where he aims, upright. Not the turn of his body: that tips and
        /// over-turns in a swing, a start or a blow, and the shield turned away from the body to make up for it (9 degrees on GitHub, 2027-01-01).</summary>
        public static Vector3 Eye(ModelView m, Quaternion aim)
        {
            Quaternion own = Quaternion.Inverse(aim);
            Vector3 held = m.Transform.position + Vector3.up * FrontUp + aim * Vector3.forward * FrontAhead;
            if (EyeForTests.HasValue) return own * (EyeForTests.Value - held);
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam == null) return new Vector3(0f, 0.5f, 0.866f);
            Vector3 to = cam.transform.position - held;
            return own * (to.sqrMagnitude > 2f * 2f ? to : -cam.transform.forward);
        }

        static readonly Vector3[] Middles = new Vector3[64];
        static readonly int[] DrawnAt = new int[64];   // frame + 1; 0 = never

        /// <summary>The middle of actor's raised shield as it was last drawn, in the world: a blow flashes there. False when it is not up.</summary>
        public static bool Where(int actor, out Vector3 middle)
        {
            middle = default;
            if (actor < 0 || actor >= Middles.Length || DrawnAt[actor] == 0 || Time.frameCount + 1 - DrawnAt[actor] > 1) return false;
            middle = Middles[actor];
            return true;
        }

        public static bool IsUp(World w, Actor a) => a.Alive && a.Cls == ClassId.Warrior && a.AbilityActive > 0 && DemoHooks.On(w);

        /// <summary>The models whose shield was measured.</summary>
        public static bool Fits(ModelView m) => m.Entry != null && m.Entry.Key == ArtMapping.WarriorNew && m.Bone(Slot) != null && m.HasClip(ArtMapping.Blocking);

        public static float Weight(float was, bool up, float dSim)
        {
            if (up) return Mathf.Min(1f, Mathf.Max(was + dSim / RiseSeconds, FirstFrame));
            return Mathf.Max(0f, was - dSim / FallSeconds);
        }

        /// <summary>Behind the raised shield he stands braced: a swing at nothing neither over-turns nor tips him, or the shield went along with
        /// his body, 22 degrees to the side and back. 1 = the whole stumble, 0 = none; it comes back softly as the shield goes down.</summary>
        public static float Stumble(float weight) => 1f - Mathf.Clamp01(weight);

        /// <summary>How far a blocked blow has knocked it back, age sim seconds ago: at once, then out again.</summary>
        public static float Kick(double age) => age < 0 || age >= KickSeconds ? 0f : (1f - (float)(age / KickSeconds)) * (1f - (float)(age / KickSeconds));

        /// <summary>Where he looks. The fighters are modelled looking along their root's -Z (ModelSpec.ArtYawDeg): the root's own turn
        /// put the shield behind his back (first full run in Unity, 2027-01-01: the hand 0.6 u behind him).</summary>
        public static Quaternion Front(ModelView m) => m.Transform.rotation * Quaternion.Inverse(Quaternion.Euler(0f, m.Spec != null ? m.Spec.ArtYawDeg : 0f, 0f));

        /// <summary>The hand slot's turn in his own space in the clip's first pose (the model stands in that pose now).</summary>
        public static Quaternion Measure(ModelView m) => Quaternion.Inverse(Front(m)) * m.Bone(Slot).rotation;

        /// <summary>After the clips and everything else that turns the arms. Absolute, so nothing adds up.</summary>
        public static void Apply(ModelView m, Quaternion slotInClip, Vector3 slotAt, float k, float kick, View v, int actor)
        {
            Transform ul = m.Bone("upperarm.l"), ll = m.Bone("lowerarm.l"), hl = m.Bone("hand.l"), slot = m.Bone(Slot);
            if (slot == null) return;
            slot.localPosition = slotAt;   // no clip moves it, so what the last frame put it out by comes off here
            slot.localScale = m.RestScale(slot) * Mathf.Lerp(1f, Larger, k);
            if (k <= 0f || ul == null || ll == null || hl == null) return;
            Quaternion front = Front(m);
            var back = new Vector3(0f, 0.15f * kick, -0.45f * kick);
            float side = Mathf.Abs(v.Side);
            Aim(ul, ll, front * (Vector3.Lerp(Elbow, v.Side < 0f ? ElbowOver : ElbowOut, side).normalized + back).normalized, k);
            Aim(ll, hl, front * (Vector3.Lerp(Fore, v.Side < 0f ? ForeOver : ForeOut, side).normalized + back).normalized, k);
            Vector3 face = Face(v);
            Quaternion turn = Quaternion.FromToRotation(FaceInClip, face);
            slot.rotation = Quaternion.Slerp(slot.rotation, front * (turn * slotInClip), k);

            // out from the hand as far as his head needs, leaning into a run or a swing; and his sword arm, which swings across behind its back
            float size = m.Transform.lossyScale.y;
            Vector3 n = front * face, middle = slot.position + front * (turn * MiddleInClip) * (Larger * size);
            float most = Mathf.Max(Out(m.Bone("head"), HeadUp, HeadClear, middle, n, size),
                side * Mathf.Max(Out(m.Bone("hand.r"), 0f, ArmClear, middle, n, size), Out(m.Bone("lowerarm.r"), 0f, ArmClear, middle, n, size))) * k;
            slot.position += n * most;
            middle += n * most;
            if (actor >= 0 && actor < Middles.Length) { Middles[actor] = middle; DrawnAt[actor] = Time.frameCount + 1; }
        }

        /// <summary>How far out along its face the disc at middle has to go to keep clear of a ball around a bone.</summary>
        static float Out(Transform bone, float up, float clear, Vector3 middle, Vector3 n, float size)
        {
            if (bone == null) return 0f;
            Vector3 from = middle - bone.position - Vector3.up * (up * size);
            float ahead = Vector3.Dot(from, n), past = Mathf.Max(0f, (from - n * ahead).magnitude - Radius * size);
            clear *= size;
            return past >= clear ? 0f : Mathf.Clamp(Mathf.Sqrt(clear * clear - past * past) - ahead, 0f, MostOut * size);
        }

        static void Aim(Transform bone, Transform child, Vector3 want, float k)
        {
            Vector3 now = child.position - bone.position;
            if (now.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.Slerp(bone.rotation, Quaternion.FromToRotation(now, want) * bone.rotation, k);
        }
    }
}
