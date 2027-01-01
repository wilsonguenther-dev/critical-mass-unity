// Demo tools, Foundation lane: the ONE place shared sim files call into the demo lanes. Every such line in a shared file ends
// with "// demo-hook". Lanes fill only their own DemoHooks.<Lane>.cs and never edit this file or a shared file. A dispatcher
// here checks World.Demo first and returns its input when it is null, so a normal match is bit for bit unchanged.
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Core
{
    /// <summary>The demo switch gate, the command queue and the dispatch to each lane. Map of hooks: docs/demo/HOOKS.md.</summary>
    public static partial class DemoHooks
    {
        /// <summary>This world is a sandbox match.</summary>
        public static bool On(World w) => w != null && w.Demo != null;

        /// <summary>The demo board has been opened in this match: it does not end by itself any more. False outside a sandbox match.</summary>
        public static bool FreePlay(World w) => w != null && w.Demo != null && w.Demo.BoardOpened;

        /// <summary>How much faster than normal everybody walks (DemoRules.WalkPace); 1 outside a sandbox match. For the view.</summary>
        public static double WalkPace(World w) => On(w) ? DemoRules.WalkPace : 1.0;

        /// <summary>The demo knobs of this world.</summary>
        public static DemoConfig Cfg(World w) => w.Config.Depth.Demo;

        /// <summary>DemoRules.ApplySandbox, last: each lane's changes to the sandbox match's own config.</summary>
        internal static void LaneRules(GameConfig cfg)
        {
            RosterRules(cfg);
            BiomassRules(cfg);
            JuvenileRules(cfg);
            FeelRules(cfg);
        }

        // ================================================================== commands

        /// <summary>Queues a command for the next tick (the panel and the demo keys call this between ticks). False when this is
        /// not a sandbox match, the match is over or the queue is full.</summary>
        public static bool Queue(World w, DemoCommand c)
        {
            DemoState s = w != null ? w.Demo : null;
            if (s == null || c.Kind == DemoCommandKind.None || w.Match.Phase == MatchPhase.Ended) return false;
            if (s.QueueCount >= DemoState.QueueCapacity) { s.Dropped++; return false; }
            s.Queue[s.QueueCount++] = c;
            return true;
        }

        /// <summary>MatchTick, first thing in a tick, before any input is read: every waiting command, oldest first.</summary>
        public static void BeginTick(World w)
        {
            if (w.Demo == null || w.Demo.QueueCount == 0) return;
            ApplyQueued(w);
        }

        static void ApplyQueued(World w)
        {
            DemoState s = w.Demo;
            int n = s.QueueCount;
            for (int i = 0; i < n; i++)
            {
                DemoCommand c = s.Queue[i];
                s.Queue[i] = default;
                if (w.Match.Phase == MatchPhase.Ended) continue;
                Apply(w, c);
                s.Applied++;
            }
            s.QueueCount = 0;
        }

        static void Apply(World w, DemoCommand c)
        {
            switch ((int)c.Kind / 100)
            {
                case 0: FoundationApply(w, c); return;
                case 1: RosterApply(w, c); return;
                case 2: BiomassApply(w, c); return;
                case 3: JuvenileApply(w, c); return;
                case 5: FeelApply(w, c); return;
            }
        }

        static void FoundationApply(World w, DemoCommand c)
        {
            if (c.Kind == DemoCommandKind.HatchNow && !w.Match.Hatched) w.ForceHatch = true;
            else if (c.Kind == DemoCommandKind.BoardOpened) w.Demo.BoardOpened = true;
            else if (c.Kind == DemoCommandKind.SetOwnWalls) Cfg(w).Breaks.OwnWalls = c.Amount != 0;
            else if (c.Kind == DemoCommandKind.SetHitBlocks) Cfg(w).Breaks.HitBlocks = c.Amount != 0;
            else if (c.Kind == DemoCommandKind.SetSwingsLand) Cfg(w).Swings.SwingsLand = c.Amount != 0;
        }

        // ================================================================== step (SimStep.cs)

        /// <summary>SimStep.Step, after the tick counter and the Prev positions, before every system. Also applies commands a caller
        /// queued while stepping the sim directly (without MatchTick).</summary>
        public static void BeginStep(World w, double dt)
        {
            if (w.Demo == null) return;
            if (w.Demo.QueueCount > 0) ApplyQueued(w);
            RosterStep(w, dt);
            BiomassStep(w, dt);
            JuvenileStep(w, dt);
            FeelStep(w, dt);
            FirstLifeStep(w);
            BotsStep(w);
            BesideStep(w);
            SightStep(w);
            CallStep(w);
            LetGoStep(w);
            WaveStep(w);
            DigStep(w);
            SwingsStep(w, dt);
            FairClawStep(w);
        }

        /// <summary>SimStep.Step, after every system, before the match time advances.</summary>
        public static void EndStep(World w)
        {
            if (w.Demo == null) return;
            RosterEndStep(w);
            BiomassEndStep(w);
            JuvenileEndStep(w);
            FeelEndStep(w);
        }

        /// <summary>SimStep.Step: true = the Kaiju does nothing this tick (and an egg cannot hatch).</summary>
        public static bool HoldKaiju(World w) => w.Demo != null && RosterHoldsKaiju(w);

        /// <summary>SimStep.Step: true = the hill score, the final whistle and the match time stand still this tick.</summary>
        public static bool HoldClock(World w) => w.Demo != null && RosterHoldsClock(w);

        /// <summary>Hill.HillSystem: nobody holds the hill yet (DemoConfig.HillOpensAfter; never with its default 0).</summary>
        public static bool HillClosed(World w) => w.Demo != null && w.Match.Time < Cfg(w).HillOpensAfter;

        // ================================================================== Comeback.cs

        /// <summary>Comeback.KaijuHillRate: the rule is on although the rest of the comeback rules is off.</summary>
        public static bool KaijuStopsHill(World w) => w.Demo != null && Cfg(w).KaijuStopsHillScore;

        // ================================================================== bots (MatchTick.cs)

        /// <summary>MatchTick, after a bot's frame is filled and before it is applied: lane 1 may blank it (freeze).</summary>
        public static void BotFrame(World w, int id, InputFrame frame)
        {
            if (w.Demo == null) return;
            RosterBotFrame(w, id, frame);
        }

        // ================================================================== Respawn.cs

        /// <summary>Respawn.RespawnSystem, for a fighter that is down: true = its respawn timer stands still (a benched slot).</summary>
        public static bool HoldRespawn(World w, int id) => w.Demo != null && RosterHoldsRespawn(w, id);

        // ================================================================== Movement.cs

        /// <summary>Movement.MovementSystem, with the other walk-speed multipliers: carry weight (lane 2) x attack feel (lane 5).
        /// Exactly 1 in a normal match.</summary>
        public static double SpeedScale(World w, int id) => w.Demo == null ? 1.0 : BiomassSpeedScale(w, id) * FeelSpeedScale(w, id);

        // ================================================================== SimResources.cs, Sources.cs, Roles.cs, PlayerSeat.cs

        /// <summary>Every place a fighter's cargo limit is read (gather, bank, hand-off, the "hands full" refusal): cap is the class row's.</summary>
        public static double CarryCap(World w, int id, double cap) => w.Demo == null ? cap : BiomassCarryCap(w, id, cap);

        /// <summary>The same for the separate meat load.</summary>
        public static int MeatCap(World w, int id, int cap) => w.Demo == null ? cap : BiomassMeatCap(w, id, cap);

        /// <summary>SimResources.ResourcesSystem, when fighter id takes one unit from node: the charges it uses up (0 = the bush never runs out).</summary>
        public static int NodeCost(World w, int id, ResourceNode node) => w.Demo == null ? 1 : BiomassNodeCost(w, id, node);
    }
}
