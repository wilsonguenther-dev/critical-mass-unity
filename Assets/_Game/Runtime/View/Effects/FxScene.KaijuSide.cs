using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Effects
{
    /// <summary>
    /// The hatched kaiju's ring (KaijuSide), drawn into the meshes that are there anyway: no new material, the same at every quality.
    /// A wild one keeps its purple star and one that is nobody's its grey halo: no ring, no side.
    /// </summary>
    public sealed partial class FxScene
    {
        /// <summary>Metres: the ring lies outside his feet and inside the reach of his claws, so it is not taken for a warning.</summary>
        public const float SideRing = 2.70f, SideRingWide = 0.32f, SideTooth = 0.55f;
        /// <summary>Crimson's teeth, and the stars round his head.</summary>
        public const int SideTeeth = 12, KoStars = 5;
        static readonly Color32 KoStar = new Color32(255, 244, 205, 255);

        /// <summary>Which shape a ring has, for who cannot tell the colours (pure): Azure's is closed and double, Crimson's has teeth.</summary>
        public static bool Toothed(KaijuState s) => s == KaijuState.Crimson;

        /// <summary>Does this kaiju have a ring of a side (pure)?</summary>
        public static bool Sided(KaijuState s) => s == KaijuState.Azure || s == KaijuState.Crimson;

        void DrawKaijuSide(World w, FxMeshBuilder ground, FxMeshBuilder air, double now, Vector3 camRight, Vector3 camUp)
        {
            if (!KaijuSide.In(w) || w.Map == null || !w.Match.Hatched || w.Kaiju.State == KaijuState.Egg) return;
            Kaiju k = w.Kaiju;
            if (HatchWalk.Shown(w, Alpha, out double x, out double z)) return;   // on his way from the egg: the ring comes when he is there
            bool hill = _map.Hill != null, down = k.KoIn > 0, low = CriticalMass.Runtime.Camera.GroundView.IsActive;
            Vector3 c = W(x, Ground(x, z) + SwingTelegraph.SurfaceLift(x, z, hill ? _map.Hill.X : 0, hill ? _map.Hill.Z : 0, hill) + 0.02, z) + Vector3.down * BridgeGive.Dip(w.Map, x, z);
            if (Sided(k.State)) SideRingOn(w, ground, air, c, now, down, low, camUp);
            if (down) KoStarsOn(air, c + Vector3.up * (w.Match.Time - w.Config.HatchSeconds < Art.ArtMapping.HatchlingSeconds ? 2.3f : 4.1f), now, camRight, camUp);
        }

        void SideRingOn(World w, FxMeshBuilder ground, FxMeshBuilder air, Vector3 c, double now, bool down, bool low, Vector3 camUp)
        {
            const float tau = Mathf.PI * 2f;
            KaijuState side = w.Kaiju.State;
            Color32 col = CMTokens.Team(side == KaijuState.Azure ? TeamId.Azure : TeamId.Crimson);
            Vector3 gr = Vector3.right, gu = Vector3.forward, over = c + Vector3.up * 0.01f;
            float r0 = SideRing, r1 = SideRing + SideRingWide, whole = 1f;
            if (down)
            {
                // A clock: it fills from the near side, where his body does not hide it, the way a clock goes, until he gets up.
                bool never = DemoHooks.DownToTheEnd(w);
                whole = never ? 0f : KaijuSide.Gone(w.Kaiju.KoIn, KaijuSide.KoLength(w));
                if (!never && w.Kaiju.KoIn < KaijuSide.Stirs && !FeelGate.ReduceFlashing) col = Color32.Lerp(col, SparkWhite, 0.55f * FeelGate.Pulse(now, PaceNow, 2.5f));
            }
            ground.Ring(c, gr, gu, r0 - 0.07f, r1 + 0.07f, 0f, tau, 56, A(Navy, 0.8f));
            if (down) ground.Ring(over, gr, gu, r0, r1, 0f, tau, 56, A(col, 0.22f));
            float near = Mathf.Atan2(-camUp.z, -camUp.x);
            if (whole > 0.004f) ground.Ring(over, gr, gu, r0, r1, near - tau * whole, near, Mathf.Max(3, (int)(56 * whole)), A(col, 1f));
            if (!Toothed(side))
            {
                ground.Ring(c, gr, gu, r0 - 0.34f, r0 - 0.17f, 0f, tau, 48, A(Navy, 0.55f));
                ground.Ring(over, gr, gu, r0 - 0.30f, r0 - 0.21f, 0f, tau, 48, A(col, down ? 0.35f : 0.9f));
                if (low && !down) Fence(air, c, r1, 0f, tau, 40, 0.55f, A(col, 0.5f));   // from behind a fighter a flat ring is a thin line
                return;
            }
            for (int i = 0; i < SideTeeth; i++)
            {
                float a = i * tau / SideTeeth;
                bool lit = !down || Mathf.Repeat(near - a, tau) <= tau * whole;
                Vector3 radial = gr * Mathf.Cos(a) + gu * Mathf.Sin(a), along = gr * -Mathf.Sin(a) + gu * Mathf.Cos(a);
                ground.Tooth(c + radial * r1, along * (SideTooth * 0.75f), radial * (SideTooth + 0.15f), A(Navy, 0.8f), A(Navy, 0.8f));
                ground.Tooth(over + radial * (r1 - 0.02f), along * (SideTooth * 0.60f), radial * SideTooth, A(col, lit ? 1f : 0.22f), A(col, lit ? 1f : 0.22f));
                if (low && !down) air.Tooth(c + radial * (r1 - 0.05f), along * (SideTooth * 0.6f), Vector3.up * 0.8f, A(col, 0.65f), A(col, 0.35f));
            }
        }

        /// <summary>Stars that go round over him: knocked out, not dead and not a rock. They stand still with less motion. over: above his highest crystal.</summary>
        static void KoStarsOn(FxMeshBuilder air, Vector3 over, double now, Vector3 camRight, Vector3 camUp)
        {
            double turn = FeelGate.ReduceMotion ? 0.4 : now * 1.7;
            for (int i = 0; i < KoStars; i++)
            {
                float a = (float)turn + i * Mathf.PI * 2f / KoStars;
                Vector3 p = over + new Vector3(Mathf.Cos(a), 0.10f * Mathf.Sin(a * 2f), Mathf.Sin(a)) * 1.35f;
                air.Star(p, camRight, camUp, 0.46f, 0.48f, 5, (float)turn * 0.6f + i, A(Navy, 0.9f));
                air.Star(p, camRight, camUp, 0.35f, 0.48f, 5, (float)turn * 0.6f + i, A(KoStar, 1f));
            }
        }
    }
}
