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
        /// <summary>Where the held shield's middle is, ahead of his feet and above them (u): blows on it flash there.</summary>
        public const float Ahead = 1.1f, Up = 1.3f;

        /// <summary>In his own space (x right, y up, z ahead): the upper arm, the forearm, the face of the shield.</summary>
        static readonly Vector3 Elbow = new Vector3(0.25f, -0.25f, 0.93f).normalized, Fore = new Vector3(0.30f, 0.20f, 0.93f).normalized;
        public static readonly Vector3 Face = new Vector3(0f, 0.5f, 0.866f);
        /// <summary>Where the face points in the Blocking clip's first pose, measured on WarriorNew.fbx, in his own space.</summary>
        public static readonly Vector3 FaceInClip = new Vector3(0.114f, -0.323f, 0.939f);
        public const string Slot = "handslot.l";

        public static bool IsUp(World w, Actor a) => a.Alive && a.Cls == ClassId.Warrior && a.AbilityActive > 0 && DemoHooks.On(w);

        /// <summary>The models whose shield was measured.</summary>
        public static bool Fits(ModelView m) => m.Entry != null && m.Entry.Key == ArtMapping.WarriorNew && m.Bone(Slot) != null && m.HasClip(ArtMapping.Blocking);

        public static float Weight(float was, bool up, float dSim)
        {
            if (up) return Mathf.Min(1f, Mathf.Max(was + dSim / RiseSeconds, FirstFrame));
            return Mathf.Max(0f, was - dSim / FallSeconds);
        }

        /// <summary>How far a blocked blow has knocked it back, age sim seconds ago: at once, then out again.</summary>
        public static float Kick(double age) => age < 0 || age >= KickSeconds ? 0f : (1f - (float)(age / KickSeconds)) * (1f - (float)(age / KickSeconds));

        /// <summary>Where he looks. The fighters are modelled looking along their root's -Z (ModelSpec.ArtYawDeg): the root's own turn
        /// put the shield behind his back (first full run in Unity, 2027-01-01: the hand 0.6 u behind him).</summary>
        public static Quaternion Front(ModelView m) => m.Transform.rotation * Quaternion.Inverse(Quaternion.Euler(0f, m.Spec != null ? m.Spec.ArtYawDeg : 0f, 0f));

        /// <summary>The hand slot's turn in his own space in the clip's first pose (the model stands in that pose now).</summary>
        public static Quaternion Measure(ModelView m) => Quaternion.Inverse(Front(m)) * m.Bone(Slot).rotation;

        /// <summary>After the clips and everything else that turns the arms. Absolute, so nothing adds up.</summary>
        public static void Apply(ModelView m, Quaternion slotInClip, float k, float kick)
        {
            Transform ul = m.Bone("upperarm.l"), ll = m.Bone("lowerarm.l"), hl = m.Bone("hand.l"), slot = m.Bone(Slot);
            if (slot == null) return;
            slot.localScale = m.RestScale(slot) * Mathf.Lerp(1f, Larger, k);
            if (k <= 0f || ul == null || ll == null || hl == null) return;
            Quaternion front = Front(m);
            var back = new Vector3(0f, 0.15f * kick, -0.45f * kick);
            Aim(ul, ll, front * (Elbow + back).normalized, k);
            Aim(ll, hl, front * (Fore + back).normalized, k);
            Quaternion want = front * (Quaternion.FromToRotation(FaceInClip, Face) * slotInClip);
            slot.rotation = Quaternion.Slerp(slot.rotation, want, k);
        }

        static void Aim(Transform bone, Transform child, Vector3 want, float k)
        {
            Vector3 now = child.position - bone.position;
            if (now.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.Slerp(bone.rotation, Quaternion.FromToRotation(now, want) * bone.rotation, k);
        }
    }
}
