using System;
using UnityEngine;

namespace CriticalMass.Runtime.PlayTests
{
    /// <summary>
    /// Gameplay sanity suite (test/gameplay-sanity): reads where a rigged model visibly points from its own bones, so a
    /// test can compare it with the sim's facing. Twin of CriticalMass.Runtime.Tests.SanityRig (the two test
    /// assemblies cannot reference each other); keep them identical.
    /// <para>Cues, in order: the KayKit 41-bone character rig (Warrior, Miner, Farmer) has toes.l / toes.r ahead of
    /// foot.l / foot.r (the ankles) in every foot that is not kicked up behind (TryFront); the 20-bone Kaiju rig has its Head ahead of the
    /// tail tip (Tail3). The side cue (right hip minus left hip, crossed with up) says which feet are kicked up, and is a second opinion for the messages.</para>
    /// </summary>
    internal static class SanityRig
    {
        /// <summary>The first transform named exactly name under root (depth first), or null.</summary>
        public static Transform Find(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform t = Find(root.GetChild(i), name);
                if (t != null) return t;
            }
            return null;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>A foot with less than this share of its length on the ground plane stands on its toes: it has no heading.</summary>
        const float Upright = 0.5f;

        /// <summary>The model's visual front as a horizontal world direction (unit), and which cue measured it.</summary>
        public static bool TryFront(Transform root, out Vector3 front, out string cue)
        {
            Transform tl = Find(root, "toes.l"), tr = Find(root, "toes.r"), fl = Find(root, "foot.l"), fr = Find(root, "foot.r");
            if (tl != null && tr != null && fl != null && fr != null)
            {
                // Which feet can say which way the model points. A run lifts its trailing foot until the sole looks at the sky and
                // the toes point back, so one foot on its own can read a correct model as turned around. The rule was the lower toe,
                // then the lower ankle; both pick the wrong foot for some phases. By forward kinematics over every class, eight
                // directions, 10 to 144 fps (build five, 2026-12-31): the lower ankle reads 2 to 5 % of the old models' samples and
                // 8 % of the new Warrior's and Miner's wrong, up to 180 degrees, while root and hip line stand on the facing.
                // Now: a foot counts when it lies flat enough to have a heading (Upright) and its toes are on the front side of
                // the hip line, for no leg can turn its toes behind its own hips; the counted feet are added. When both feet lie
                // flat and both point behind the hips, that is a fault of the drawn pose: the lower one is read as it is. When no
                // foot has a heading the hip line itself is the front. Same samples: at most 0.2 % beyond 30 degrees, none beyond 31.
                // A model drawn turned around takes its hips with it and still reads turned around.
                Vector3 dl = tl.position - fl.position, dr = tr.position - fr.position;
                bool lowL = fl.position.y <= fr.position.y;
                if (!TrySideFront(root, out Vector3 hips))
                {
                    // No hip pair on this rig: the lower ankle's foot, as before.
                    Vector3 only = Flat(lowL ? dl : dr);
                    if (only.sqrMagnitude > 1e-6f)
                    {
                        front = only.normalized;
                        cue = "toes ahead of the lower ankle";
                        return true;
                    }
                }
                else
                {
                    Vector3 sum = Vector3.zero;
                    int ahead = 0, behind = 0;
                    foreach (Vector3 d in new[] { dl, dr })
                    {
                        Vector3 flat = Flat(d);
                        if (flat.magnitude < Upright * d.magnitude || flat.sqrMagnitude < 1e-6f) continue;
                        if (Vector3.Dot(flat, hips) > 0f) { sum += flat; ahead++; } else behind++;
                    }
                    front = ahead > 0 ? sum.normalized : behind == 2 ? Flat(lowL ? dl : dr).normalized : hips;
                    cue = ahead > 0 ? "toes ahead of the ankles" : behind == 2 ? "both feet point behind the hips" : "hip line, no foot lies flat";
                    return true;
                }
            }
            Transform head = Find(root, "Head");
            Transform tail = Find(root, "Tail3");
            if (tail == null) tail = Find(root, "Tail2");
            if (tail == null) tail = Find(root, "Tail1");
            if (head != null && tail != null)
            {
                Vector3 d = Flat(head.position - tail.position);
                if (d.sqrMagnitude > 1e-6f)
                {
                    front = d.normalized;
                    cue = "head ahead of the tail";
                    return true;
                }
            }
            front = Vector3.zero;
            cue = "no front cue (no toes/foot or Head/Tail bones)";
            return false;
        }

        /// <summary>Second opinion: (right hip - left hip) x up. False when the rig has no hip pair.</summary>
        public static bool TrySideFront(Transform root, out Vector3 front)
        {
            Transform l = Find(root, "upperleg.l"), r = Find(root, "upperleg.r");
            if (l == null || r == null)
            {
                l = Find(root, "Thigh_L");
                r = Find(root, "Thigh_R");
            }
            front = Vector3.zero;
            if (l == null || r == null) return false;
            Vector3 right = Flat(r.position - l.position);
            if (right.sqrMagnitude < 1e-6f) return false;
            front = Vector3.Cross(right.normalized, Vector3.up).normalized;
            return true;
        }

        /// <summary>Unsigned horizontal angle between two directions, degrees.</summary>
        public static float AngleDeg(Vector3 a, Vector3 b) => Vector3.Angle(Flat(a), Flat(b));

        /// <summary>A plain-English reading of a facing error.</summary>
        public static string Verdict(float angle) =>
            angle >= 135f ? "turned around: it moves BACKWARDS" : angle >= 45f ? "turned sideways" : "slightly off";

        /// <summary>The Unity world direction of a sim facing (radians, sim (cos f, sin f)), through SimSpace.</summary>
        public static Vector3 SimDir(double facing) => SimSpace.ToWorld(Math.Cos(facing), 0, Math.Sin(facing)).normalized;
    }
}
