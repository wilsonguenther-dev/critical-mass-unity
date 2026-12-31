using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Core
{
    /// <summary>The fixed-step entry point (browser step.ts): the same seed and the same input frames give the same world.</summary>
    public static class SimStep
    {
        /// <summary>Seconds per sim step (browser <c>DT</c>).</summary>
        public static double Dt(GameConfig c) => 1.0 / c.SimHz;

        /// <summary>One step of <see cref="Dt"/> seconds (browser <c>step(world)</c>).</summary>
        public static void Step(World w)
        {
            Step(w, Dt(w.Config));
        }

        /// <summary>One fixed step of every system, in the order of step.ts on 09e0904.</summary>
        public static void Step(World w, double dt)
        {
            if (w.Match.Phase == MatchPhase.Ended) return;
            w.Tick++;
            int n = w.ActorCount;
            for (int i = 0; i < n; i++)
            {
                w.PrevX[i] = w.X[i];
                w.PrevZ[i] = w.Z[i];
            }
            Kaiju k = w.Kaiju;
            k.PrevX = k.X;
            k.PrevZ = k.Z;

            DemoHooks.BeginStep(w, dt);   // demo-hook: lane steps (no-op outside a sandbox match)
            MovesHooks.BeginStep(w, dt);   // mv-hook: class moves intents and lane steps (no-op with every switch off)
            Abilities.AbilitiesSystem(w, dt);
            Movement.MovementSystem(w, dt);
            SpatialHash.Rebuild(w.Hash, w.X, w.Z, w.Actors, n);
            Combat.CombatSystem(w, dt);
            Pickups.PickupsSystem(w); // U-066: coins, power-ups, drops from this step's knock-outs
            MapEvents.EventsSystem(w); // U-068: supply drop, egg exposed, bridge collapse
            Topple.ToppleSystem(w); // DG-09: ToppleDown events when a fall animation time has passed
            BuiltPieces.PiecesSystem(w); // DG-24: broken / expired ladders and bridges, after this step's digs and craters
            Barricades.BarricadesSystem(w, dt);
            BuilderWalls.WallsSystem(w);   // b13-hook: CM b13 [B]
            SimResources.ResourcesSystem(w, dt);
            Corruption.CorruptionSystem(w, dt);   // b13-hook: CM b13 [C]
            Roles.HandoffSystem(w); // U-063: a carrier that may not feed hands its biomass to a feeder beside it
            Sources.SourcesSystem(w, dt); // U-064: groves and springs, the bank at the base
            Blacksmith.HutSystem(w);   // b13-hook: CM b13 [H]
            SimProfile.Begin?.Invoke(SimProfile.KaijuHill);   // fix/frame-cost-1: "CM.KaijuHill" in the player (timing only)
            if (!DemoHooks.HoldKaiju(w)) Kaiju.KaijuSystem(w, dt);   // demo-hook
            DemoHooks.SteadyAtKaiju(w);   // demo-hook: nobody trembles between its body and a wall
            TerrainHeight.HeightSystem(w); // b15 terrain height: the Kaiju smashes stacks of 2+ under its body (no-op without the rule)
            SimProfile.End?.Invoke(SimProfile.KaijuHill);
            Stations.StationSystem(w); // U-065: upgrade purchases at the base station
            PingRules.PingSystem(w); // U-067: pings in, orders out, the bots' own calls
            Respawn.RespawnSystem(w, dt);
            // CM-37: after respawn (a fresh respawn is already at full HP), before the hill / match bookkeeping.
            Heal.HealSystem(w);
            bool holdClock = DemoHooks.HoldClock(w);   // demo-hook: false outside a sandbox match
            if (!holdClock) Hill.HillSystem(w, dt);
            if (!holdClock) Match.MatchSystem(w, dt);

            MovesHooks.EndStep(w);   // mv-hook
            DepthState.EndStep(w); // U-063 onward: interact edges for next step
            DemoHooks.EndStep(w);   // demo-hook
            if (!holdClock) w.Match.Time += dt;
        }
    }
}
