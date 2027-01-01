using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Maps;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart bridge: how a wooden bridge gives (BridgeGive), from the match camera and from low behind the walkers, the same
    /// with and without -bridgeGive: three fighters who walk over it, one of them loaded; a landing; the kaiju who walks and slams on it.
    /// </summary>
    public sealed partial class DemoTour
    {
        /// <summary>How far the walkers go (u), how long it takes them (s), and how far apart they are.</summary>
        const double BridgeWalk = 9, BridgeSeconds = 4, BridgeApart = 1.7;
        static readonly string[] BridgeViews = { "top-down", "third-person" };

        /// <summary>Along the bridge under a place, toward its far end.</summary>
        static void BridgeWay(double x, double z, out double ux, out double uz)
        {
            ux = 1; uz = 0;
            double best = double.PositiveInfinity;
            foreach (BridgeSpan s in BridgeSpans.All)
            {
                double t = Math.Max(0, Math.Min(s.Len, (x - s.X0) * s.Ux + (z - s.Z0) * s.Uz));
                double dx = x - s.X0 - s.Ux * t, dz = z - s.Z0 - s.Uz * t, d = dx * dx + dz * dz;
                if (d < best) { best = d; ux = s.Ux; uz = s.Uz; }
            }
        }

        void BridgeLook(string view, double x, double z)
        {
            if (view == BridgeViews[0]) { _lens.CutHome(); _lens.SetOverride(x, z); }
            else LookNear(x, z, 0.7f, 16f, 8f);
        }

        IEnumerator BridgeStops()
        {
            List<TourPlaces.Spot> places = TourPlaces.Bridges(World);
            if (places.Count == 0) { Miss("bridge-walk", "no bridge long enough"); yield break; }
            var row = new List<int> { 0 };
            for (int id = 1; id < World.ActorCount && row.Count < 3; id++)
                if (World.Actors[id].Team == Me.Team && World.Actors[id].Alive && !DemoHooks.Benched(World, id) && !DemoHooks.IsSpare(World, id)) row.Add(id);
            if (row.Count < 3) { Miss("bridge-walk", $"only {row.Count} fighters of one side are in this match"); yield break; }
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            DemoHooks.Queue(World, new DemoCommand(DemoCommandKind.SetBiomass, 50, World.Actors[row[1]].Cls, row[1]));
            yield return LookClear(places, BridgeWalk * 0.5, 2.5);
            double x = _spot.X, z = _spot.Z;
            BridgeWay(x, z, out double ux, out double uz);
            void put(int k, double along)
            {
                StandAt(row[k], x + ux * along, z + uz * along);
                World.Actors[row[k]].Facing = Math.Atan2(uz, ux);
            }
            string dip() => $"the deck is {1000 * BridgeGive.Dip(World.Map, World.X[0], World.Z[0]):0} mm down under the player, {BridgeGive.Count} loads, give {BridgeGive.On}; {_inWay} things before the lens";
            bool gives() => !BridgeGive.On || BridgeGive.Dip(World.Map, World.X[0], World.Z[0]) > 0.02f;

            foreach (string view in BridgeViews)
            {
                BridgeLook(view, x, z);
                yield return Frames(20);
                yield return BeginClip("bridge-walk-" + view);
                double hz = World.Config.SimHz;
                int began = World.Tick;
                yield return Until(() =>
                {
                    double t = (World.Tick + Driver.Alpha - began) / (hz * BridgeSeconds);
                    for (int k = 0; k < 3; k++) put(k, BridgeWalk * (Math.Min(1, t) - 0.5) + (k - 1) * BridgeApart);
                    return t >= 1;
                }, BridgeSeconds + 1);
                yield return Until(() => false, 1);
                EndClip();
                for (int k = 0; k < 3; k++) put(k, (k - 1) * BridgeApart);
                yield return Until(() => false, 1.5);
                yield return Shoot("bridge-stand-" + view, gives, dip());

                yield return BeginClip("bridge-landing-" + view);
                yield return Until(() => false, 0.4);
                yield return Tap(Key.Space);
                bool flew = false;
                yield return Until(() => { flew |= Me.AirLen > 0; return flew && Me.AirLen == 0; }, 2.5);
                yield return Until(() => false, 2);
                EndClip();
                if (!flew) Miss("bridge-landing-" + view, "he did not jump");
            }
            foreach (int id in row) DemoHooks.Queue(World, new DemoCommand(DemoCommandKind.SetBiomass, 0, World.Actors[id].Cls, id));
            _lens.CutHome();
            yield return Tap(Key.F2);
            yield return BridgeKaiju();
            if (_lens != null) _lens.CutHome();
        }

        IEnumerator BridgeKaiju()
        {
            yield return ReadyEgg(TeamId.Azure);
            if (DemoHooks.CorruptionOpen(World)) yield return Press("kaiju.hatch", "HATCH NOW");
            yield return Until(() => World.Match.Hatched, 5);
            var actors = FindAnyObjectByType<ActorViews>();
            if (actors == null || World.Kaiju.State == KaijuState.Egg) { Miss("bridge-kaiju", "the egg did not hatch"); yield break; }
            yield return Until(() => false, 2);
            yield return Until(() => actors.KaijuAnimator.Awake >= 1, 30);
            HatchShot.End();
            yield return Press("roster.enemies", "ADD ALL");
            List<TourPlaces.Spot> places = TourPlaces.Slams(World, TourPlaces.SlamGround.Bridge);
            if (places.Count == 0) { Miss("bridge-kaiju", "no bridge wide enough for him"); yield break; }
            yield return LookClear(places, World.Config.Kaiju.Radius, World.Config.Render.KaijuHeight);
            double x = _spot.X, z = _spot.Z;
            BridgeWay(x, z, out double ux, out double uz);
            foreach (string view in BridgeViews)
            {
                if (view == BridgeViews[0]) BridgeLook(view, x, z); else LookNear(x, z, 1.4f, 16f, 12f);
                yield return Frames(20);
                StandAt(0, x - ux * 7, z - uz * 7);
                yield return BeginClip("bridge-kaiju-" + view);
                int began = World.Tick;
                double hz = World.Config.SimHz;
                yield return Until(() =>
                {
                    double t = (World.Tick + Driver.Alpha - began) / (hz * BridgeSeconds), along = 5 * (Math.Min(1, t) - 0.5);
                    SetBack(World, x + ux * along, z + uz * along);
                    World.Kaiju.Facing = Math.Atan2(uz, ux);
                    World.Kaiju.SlamCd = 1;
                    return t >= 1;
                }, BridgeSeconds + 1);
                EndClip();
                SetBack(World, x, z);
                yield return Slam("bridge-slam-" + view, 1);
            }
            yield return Press("roster.enemies", "REMOVE ALL");
        }
    }
}
