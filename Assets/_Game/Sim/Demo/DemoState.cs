// Demo tools, Foundation lane: the demo's state on the World (World.Demo). Every field is sim state and is fingerprinted while
// World.Demo exists. Each lane keeps its fields in its own class, declared in its own DemoHooks.*.cs file.
using System;
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Core
{
    /// <summary>World.Demo: null unless the match was built with DemoConfig.On, so a normal match allocates and hashes nothing.</summary>
    public sealed class DemoState
    {
        /// <summary>Commands that can wait for one tick. A person cannot press this many buttons in a thirtieth of a second.</summary>
        public const int QueueCapacity = 64;

        /// <summary>Commands waiting for the next tick, oldest first; slots past QueueCount are blank.</summary>
        public DemoCommand[] Queue = new DemoCommand[QueueCapacity];
        public int QueueCount;
        /// <summary>Commands applied since the match began.</summary>
        public int Applied;
        /// <summary>Commands refused because the queue was full.</summary>
        public int Dropped;
        /// <summary>The demo board has been opened in this match.</summary>
        public bool BoardOpened;

        /// <summary>Lane 1.</summary>
        public RosterDemoState Roster = new RosterDemoState();
        /// <summary>Lane 2.</summary>
        public BiomassDemoState Biomass = new BiomassDemoState();
        /// <summary>Lane 3.</summary>
        public JuvenileDemoState Juvenile = new JuvenileDemoState();
        /// <summary>Lane 5.</summary>
        public FeelDemoState Feel = new FeelDemoState();

        /// <summary>The computer fighters.</summary>
        public BotsDemoState Bots = new BotsDemoState();

        /// <summary>How awake the kaiju is; null (and not hashed) unless DemoConfig.Waking is on.</summary>
        public WakingDemoState Waking;

        /// <summary>Picks in one go; null (and not hashed) unless DemoConfig.QuickPicks is on.</summary>
        public QuickPicksDemoState Picks;

        /// <summary>Whom the kaiju spares; null (and not hashed) unless DemoConfig.FairClaw or Stomp.Throw is on.</summary>
        public FairClawDemoState Fair;

        /// <summary>Who falls off the island; null (and not hashed) unless DemoConfig.Edge is on.</summary>
        public EdgeDemoState Edge;

        /// <summary>The world's demo state, or null when the switch is off or the rules are not Full.</summary>
        public static DemoState Create(GameConfig cfg)
        {
            DemoConfig d = cfg.Depth.Demo;
            if (d == null || !d.On || cfg.Depth.Classic || cfg.Physics.Classic) return null;
            return new DemoState { Waking = d.Waking.On ? new WakingDemoState() : null, Picks = d.QuickPicks.On ? new QuickPicksDemoState() : null, Fair = d.FairClaw.On || d.Stomp.Throw ? new FairClawDemoState() : null, Edge = d.Edge.On ? new EdgeDemoState() : null };
        }

        /// <summary>World.CreateWorld, once the actor arrays exist: size every array here, never in a tick.</summary>
        public void Init(World w)
        {
            Roster.Init(w);
            Biomass.Init(w);
            Juvenile.Init(w);
            Feel.Init(w);
            Bots.Init(w);
            Picks?.Init(w);
            Fair?.Init(w);
            Edge?.Init(w);
        }

        /// <summary>World.InitWorld (CreateWorld and ResetWorld), after every fighter stands at its spawn: back to the match start.</summary>
        public void Reset(World w)
        {
            Array.Clear(Queue, 0, Queue.Length);
            QueueCount = 0;
            Applied = 0;
            Dropped = 0;
            BoardOpened = false;
            Roster.Reset(w);
            Biomass.Reset(w);
            Juvenile.Reset(w);
            Feel.Reset(w);
            Bots.Reset();
            Waking?.Reset();
            Picks?.Reset();
            Fair?.Reset();
            Edge?.Reset(w);
        }
    }
}
