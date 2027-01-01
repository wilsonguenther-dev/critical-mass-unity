using System;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Effects
{
    /// <summary>
    /// The light of the hatch on the people round it, and the light the grown kaiju breaks out of (HatchMoment, GrowingUp). Drawn into the
    /// meshes that are there anyway. Nothing covers the screen: the brightest spot is as wide as the body, and it is there once.
    /// </summary>
    public sealed partial class FxScene
    {
        /// <summary>Metres: how far the light of the break and of the growing up reaches on the ground.</summary>
        public const float BreakLight = 7.5f, GrowLight = 6.5f;
        const int GrowBeams = 7, MostLit = 8;

        /// <summary>The light itself: its side's colour; a wild one's is pale violet, lighter than the purple ground, its purple shell and its
        /// body, so that the three can be told apart by brightness alone.</summary>
        public static Color32 EggLight(KaijuState leans) => leans == KaijuState.Berserk ? WildLight : EggColour(leans);
        static readonly Color32 WildLight = new Color32(232, 205, 255, 255), WildShade = new Color32(30, 16, 52, 255);

        /// <summary>A dust colour that has a little of the light in it.</summary>
        static Color32 Lit(Color32 dust, Color32 light, float k, byte alpha = 255)
        {
            Color32 c = Color32.Lerp(dust, light, k);
            c.a = alpha;
            return c;
        }

        /// <summary>It breaks out: one low wave of dust, stones that jump off the ground all round, and dust where its fists come down.</summary>
        public void GrowsUp(double x, double z, World w)
        {
            double t = T(w.Tick);
            uint seed = Hash((uint)w.Tick, 59u, 5u);
            bool calm = FeelGate.ReduceMotion;
            Vector3 low = W(x, Ground(x, z) + 0.08, z);
            Color32 light = EggLight(w.Kaiju.State);
            AddRing(t, low, 0.8f, 6.5f, 2.4f, S(0.75), Lit(DustMid, light, 0.3f, 130), RingOnGround);
            int n = calm ? 4 : 10;
            for (int k = 0; k < n; k++)
            {
                float a = (k + 0.4f * (k % 2)) * Mathf.PI * 2f / n;
                Vector3 way = Round(a);
                AddPuff(t + S(0.03 * (k % 3)), low + way * 1.3f + Vector3.up * 0.15f, seed, (uint)k, 0.55f, k % 2 == 0 ? DustMid : DustLight, PuffFoot, way.x, -way.z);
                if (!calm) AddPiece(t + S(0.02 * (k % 4)), low + way * (1.7f + 0.5f * (k % 3)) + Vector3.up * 0.05f, 0.15f, seed, (uint)(k + 30), 0, 0.55f + 0.15f * (k % 3), 0.32f, way * 0.7f, 1.8);
            }
            for (int k = 0; k < (calm ? 2 : 6); k++)   // the second time it pushes itself up
                AddPuff(t + S(1.05 + 0.04 * k), low + Round(k * 1.05f) * 1.9f, seed, (uint)(k + 60), 0.5f, DustMid, PuffFoot);
        }

        void DrawGrowingUp(World w, FxMeshBuilder ground, FxMeshBuilder air, Vector3 right, Vector3 up)
        {
            if (!HatchMoment.Now || !GrowingUp.Shining(w, out double u, out Vector3 mid, out float wide)) return;
            bool flat = FeelGate.ReduceFlashing;
            float light = GrowingUp.Light(u, flat);
            if (light <= 0.004f) return;
            Color32 col = EggLight(w.Kaiju.State);
            const float tau = Mathf.PI * 2f;
            Vector3 to = Vector3.Cross(up, right).normalized;   // towards the lens
            double x = SimX(mid), z = SimZ(mid);
            Vector3 low = W(x, Ground(x, z) + 0.05, z);
            // As wide as the body, never wider than a fifth of the way to the lens: seen from near by it does not fill the picture.
            float near = ViewCull.On ? Mathf.Clamp01((ViewCull.CamPos - mid).magnitude / 13f) : 1f;

            ground.Add = 255;
            ground.Ring(low, Vector3.right, Vector3.forward, 0f, GrowLight * (0.55f + 0.45f * light), 0f, tau, 28, A(col, 0.6f * light), A(col, 0f));
            ground.Add = 0;

            air.Add = 255;
            // The crystals, one after the other.
            for (int i = 0; i < GrowingUp.Crystals; i++)
            {
                float f = GrowingUp.Flare(i, u) * (flat ? 0.5f : 1f);
                if (f <= 0.01f) continue;
                Vector3 c = GrowingUp.CrystalAt(i) + to * (0.5f * wide);
                float r = (0.45f + 0.5f * f) * (0.55f + wide);
                air.Ring(c, right, up, 0f, r, 0f, tau, 8, A(Color32.Lerp(col, SparkWhite, 0.55f * f), 0.75f * f), A(col, 0f));
            }
            // Light between the plates, then the moment in which the one body takes over from the other.
            float beams = flat ? 0f : Mathf.Clamp01((float)(u + 0.5) / 0.35f) * Mathf.Clamp01(1f - (float)(u - 0.05) / 0.6f);
            if (beams > 0f)
                for (int k = 0; k < GrowBeams; k++)
                {
                    float a = k * tau / GrowBeams + 0.2f;
                    Vector3 dir = (right * Mathf.Cos(a) + up * (Mathf.Sin(a) + 0.25f) + to * 0.3f).normalized, side = Vector3.Cross(dir, to).normalized;
                    float len = (1.1f + 0.5f * (k % 3)) * (0.5f + 0.7f * beams) * near;
                    air.Quad(mid + dir * (len + 0.4f * wide), side * (0.13f + 0.06f * (k % 2)), dir * len, A(k % 2 == 0 ? SparkWhite : col, 0.5f * beams), A(col, 0f));
                }
            float peak = flat ? 0f : Mathf.Clamp01((light - 0.5f) * 2f);
            if (peak > 0f)
            {
                Vector3 c = mid + to * (1.9f * near);
                Color32 core = Color32.Lerp(col, SparkWhite, 0.8f);
                air.Ring(c, right, up, 0f, 1.5f * near, 0f, tau, 20, A(core, 0.95f * peak), A(core, 0.8f * peak));
                air.Ring(c, right, up, 1.5f * near, 3.1f * near, 0f, tau, 20, A(core, 0.8f * peak), A(col, 0f));
            }
            LightOnPeople(w, air, mid, GrowLight, light, col, right, up, to);
            air.Add = 0;
        }

        /// <summary>The light on whoever stands near: a soft shine on the side of the body that is turned to it. Weak enough to see who it is.</summary>
        void LightOnPeople(World w, FxMeshBuilder air, Vector3 from, float reach, float light, Color32 col, Vector3 right, Vector3 up, Vector3 to)
        {
            int lit = 0;
            for (int i = 0; i < w.ActorCount && lit < MostLit; i++)
            {
                if (!w.Actors[i].Alive) continue;
                double x = w.PrevX[i] + (w.X[i] - w.PrevX[i]) * Alpha, z = w.PrevZ[i] + (w.Z[i] - w.PrevZ[i]) * Alpha;
                Vector3 chest = W(x, Ground(x, z) + 1.05, z), way = from - chest;
                way.y = 0f;
                float d = way.magnitude;
                if (d >= reach || d < 0.3f) continue;
                lit++;
                float k = light * (1f - d / reach);
                air.Ring(chest + way / d * 0.34f + to * 0.3f, right, up, 0f, 0.62f, 0f, Mathf.PI * 2f, 8, A(col, 0.42f * k), A(col, 0f));
            }
        }
    }
}
