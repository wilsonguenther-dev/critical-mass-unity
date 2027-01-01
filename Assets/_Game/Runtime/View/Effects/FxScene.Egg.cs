using System;
using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Effects
{
    /// <summary>
    /// What is round the egg while HatchMoment is on: the light it throws, a ring on the ground that says how much each side fed it, the
    /// dust and stones each stir shakes loose, and the push of air when it breaks. All of it is drawn into the three meshes that are there
    /// anyway: no light, no new material, the same at every quality.
    /// </summary>
    public sealed partial class FxScene
    {
        /// <summary>Metres: the two-colour ring, and how far the light lies on the ground.</summary>
        public const float EggRing = 2.45f, EggRingWide = 0.2f, EggPool = 4.4f;
        const int EggBeams = 7;
        int _eggStir = -1, _eggTick = int.MinValue, _eggOpenTick = -1;
        bool _eggWhole;

        /// <summary>The colour of the light: the side that fed it most, purple when it will be wild, pale lime while it is nobody's.</summary>
        public static Color32 EggColour(KaijuState leans)
        {
            switch (leans)
            {
                case KaijuState.Azure: return CMTokens.Team(TeamId.Azure);
                case KaijuState.Crimson: return CMTokens.Team(TeamId.Crimson);
                case KaijuState.Berserk: return CorruptionC;
                default: return EggNobodys;
            }
        }

        static readonly Color32 EggNobodys = new Color32(214, 240, 150, 255);

        /// <summary>Azure's part of the ring, 0..1; below 0 when nobody has fed it (pure).</summary>
        public static float EggShare(double azure, double crimson) => azure + crimson > 0 ? (float)(azure / (azure + crimson)) : -1f;

        /// <summary>Once a tick: a stir or the break begins.</summary>
        void TickEgg(World w)
        {
            if (w.Tick < _eggTick) { _eggStir = -1; _eggOpenTick = -1; _eggWhole = false; }
            _eggTick = w.Tick;
            HatchMoment.See(w);
            bool hatched = w.Match.Hatched && w.Kaiju.State != KaijuState.Egg;
            if (HatchMoment.Now)
            {
                HatchClock.Now(w, 0);   // it must have seen the whole egg
                int stir = hatched ? -1 : HatchStory.Stir(HatchMoment.Left(w, 0));
                if (stir > _eggStir) EggStirs(w, stir);
                _eggStir = stir;
                if (hatched && _eggWhole) { _eggOpenTick = w.Tick; EggOpens(w); }
            }
            _eggWhole = !hatched;
        }

        Vector3 EggFoot(World w) =>
            W(w.Map.Shrine.X, Ground(w.Map.Shrine.X, w.Map.Shrine.Z) + KaijuMoments.RaisedTop(w.Map, w.Map.Shrine.X, w.Map.Shrine.Z), w.Map.Shrine.Z);

        static Vector3 Round(float a) => new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));

        /// <summary>A stir shakes loose a few small stones and a little dust, more of both as the cracks grow.</summary>
        void EggStirs(World w, int stir)
        {
            double t = T(w.Tick);
            Vector3 foot = EggFoot(w);
            uint seed = Hash((uint)w.Tick, 57u, (uint)stir);
            bool calm = FeelGate.ReduceMotion;
            int stones = calm ? 1 : 2 + stir / 4, dust = calm ? 1 : 2 + stir / 5;
            for (int k = 0; k < stones; k++)
            {
                float a = (stir * 137.5f + k * 97f) * Mathf.Deg2Rad;
                AddPiece(t + S(0.05 * k), foot + Round(a) * 0.72f + Vector3.up * (0.7f + 0.25f * (k % 3)), 0.1f, seed, (uint)k, 4, 0.3f + 0.1f * (k % 2), 0.3f, Round(a) * 0.9f, 2.2);
            }
            for (int k = 0; k < dust; k++)
            {
                float a = (stir * 71f + k * 130f) * Mathf.Deg2Rad;
                AddPuff(t + S(0.04 * k), foot + Round(a) * 0.8f + Vector3.up * 0.15f, seed, (uint)(k + 20), 0.2f + 0.012f * stir, DustMid, 3);
            }
        }

        /// <summary>The break: one soft wave of dust with the light in it runs out along the ground, grit in the air, and later a puff where each heavy piece comes down.</summary>
        void EggOpens(World w)
        {
            double t = T(w.Tick);
            Vector3 foot = EggFoot(w), low = W(w.Map.Shrine.X, Ground(w.Map.Shrine.X, w.Map.Shrine.Z) + 0.08, w.Map.Shrine.Z);
            uint seed = Hash((uint)w.Tick, 58u, 3u);
            bool calm = FeelGate.ReduceMotion;
            AddRing(t, low, 1.3f, (float)HatchStory.AirReach, 3f, S(HatchStory.AirAt(HatchStory.AirReach) + 0.45), Lit(DustMid, EggLight(w.Kaiju.State), 0.35f, 130), RingOnGround);
            int n = calm ? 5 : 14;
            for (int k = 0; k < n; k++)
            {
                float a = (k + 0.5f * (k % 2)) * Mathf.PI * 2f / n;
                Vector3 way = Round(a);
                AddPuff(t + S(0.03 * (k % 3)), low + way * 1.5f + Vector3.up * 0.15f, seed, (uint)k, 0.5f, k % 3 == 0 ? DustMid : DustLight, PuffFoot, way.x, -way.z);
                if (!calm && k % 2 == 0) AddPiece(t, foot + way * 0.5f + Vector3.up * 0.9f, 0.2f, seed, (uint)(k + 30), 4, 0.5f, 0.9f, way * 2.6f, 2.6);
            }
            for (int k = 0; k < (calm ? 2 : 6); k++)
            {
                float a = k * 2.4f;
                AddPuff(t + S(0.85 + 0.09 * k), low + Round(a) * (1.9f + 0.3f * (k % 3)), seed, (uint)(k + 60), 0.34f, DustMid, PuffFoot);
            }
        }

        /// <summary>Metres: how high the paving round the pedestal stands over the ground (cm_shrine_core: 0.24 to 0.27 out to 2.9). What lies on it is drawn above it.</summary>
        public const float EggPaving = 0.27f;

        void DrawEgg(World w, FxMeshBuilder ground, FxMeshBuilder air, double now, Vector3 right, Vector3 up)
        {
            if (!HatchMoment.Now || w.Map == null) return;
            double left = HatchMoment.Left(w, Alpha), since = _eggOpenTick >= 0 ? (w.Tick - _eggOpenTick + Alpha) / w.Config.SimHz : double.NaN;
            bool whole = !double.IsNaN(left);
            if (whole ? !(left < HatchStory.StirFrom) : !(since < 1.3)) return;
            float light = whole ? HatchStory.Light(left) : HatchStory.LightAfter(since);
            if (FeelGate.ReduceFlashing) light = Mathf.Min(0.45f, whole ? 0.45f * (float)((HatchStory.StirFrom - left) / HatchStory.StirFrom) : light);
            KaijuState leans = HatchMoment.Leans(w);
            Color32 col = EggLight(leans);
            Vector3 foot = EggFoot(w), low = W(w.Map.Shrine.X, Ground(w.Map.Shrine.X, w.Map.Shrine.Z) + EggPaving + 0.03, w.Map.Shrine.Z), mid = foot + Vector3.up * 0.95f;
            const float tau = Mathf.PI * 2f;

            // A wild egg is purple on purple: the ground round it is dark, its light is pale.
            if (leans == KaijuState.Berserk)
                ground.Ring(low, Vector3.right, Vector3.forward, 0f, EggPool, 0f, tau, 28, A(WildShade, 0.62f * (whole ? Mathf.Clamp01((float)(HatchStory.StirFrom - left) * 0.5f) : 1f - Mathf.Clamp01((float)since - 0.3f))), A(WildShade, 0f));
            // At the break it runs out over the ground with the dust, and falls on whoever stands there.
            float pool = whole ? EggPool : Mathf.Lerp(EggPool, BreakLight, Mathf.Clamp01((float)since / 0.25f));
            ground.Add = 255;
            ground.Ring(low, Vector3.right, Vector3.forward, 0f, pool, 0f, tau, 28, A(col, 0.6f * light), A(col, 0f));
            ground.Add = 0;
            if (whole) EggRingOn(w, ground, low + Vector3.up * 0.02f, right, Mathf.Clamp01((float)(HatchStory.StirFrom - left) * 2f));

            air.Add = 255;
            float big = 1.15f + 0.9f * light;
            air.Ring(mid, right, up, 0f, big, 0f, tau, 20, A(col, 0.5f * light), A(col, 0f));
            LightOnPeople(w, air, mid, pool, light, col, right, up, Vector3.Cross(up, right).normalized);
            // Light between the plates as they lift, gone with them.
            float beams = whole ? left < HatchStory.Opens ? 1f - (float)(left / HatchStory.Opens) : 0f : 1f - Mathf.Clamp01((float)since / 0.55f);
            if (beams > 0f && !FeelGate.ReduceFlashing)
            {
                Vector3 look = Vector3.Cross(right, up);
                for (int k = 0; k < EggBeams; k++)
                {
                    float a = k * tau / EggBeams + 0.35f;
                    Vector3 dir = (Round(a) * 0.8f + Vector3.up * (0.55f + 0.5f * (k % 3))).normalized;
                    Vector3 side = Vector3.Cross(dir, look);
                    if (side.sqrMagnitude < 0.02f) continue;
                    float len = (1.5f + 0.5f * (k % 2)) * (0.6f + 0.6f * beams);
                    air.Quad(mid + dir * len, side.normalized * (0.16f + 0.05f * (k % 2)), dir * len, A(k % 2 == 0 ? SparkWhite : col, 0.5f * beams), A(col, 0f));
                }
            }
            air.Add = 0;
        }

        /// <summary>Who it leans to, at a glance: Azure's part of the ring on the left of the picture, Crimson's on the right, as long as what each fed it.</summary>
        void EggRingOn(World w, FxMeshBuilder g, Vector3 c, Vector3 right, float shown)
        {
            const float tau = Mathf.PI * 2f, r0 = EggRing, r1 = EggRing + EggRingWide, gap = 0.04f;
            g.Ring(c, Vector3.right, Vector3.forward, r0 - 0.06f, r1 + 0.06f, 0f, tau, 48, A(Navy, 0.75f * shown));
            float share = EggShare(w.Match.Allegiance.Azure, w.Match.Allegiance.Crimson);
            Vector3 over = c + Vector3.up * 0.01f;
            if (share < 0f) { g.Ring(over, Vector3.right, Vector3.forward, r0, r1, 0f, tau, 48, A(DustMid, 0.8f * shown)); return; }
            float west = Mathf.Atan2(-right.z, -right.x), half = Mathf.PI * share;
            if (share > 0.01f) g.Ring(over, Vector3.right, Vector3.forward, r0, r1, west - half + gap, west + half - gap, Mathf.Max(4, (int)(48 * share)), A(CMTokens.Team(TeamId.Azure), shown));
            if (share < 0.99f) g.Ring(over, Vector3.right, Vector3.forward, r0, r1, west + half + gap, west + tau - half - gap, Mathf.Max(4, (int)(48 * (1 - share))), A(CMTokens.Team(TeamId.Crimson), shown));
        }
    }
}
