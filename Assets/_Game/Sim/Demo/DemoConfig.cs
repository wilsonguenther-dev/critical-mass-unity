// Demo tools, Foundation lane: the one demo switch. Same pattern as MovesConfig: off by default, and while it is off nothing
// is allocated, hashed or read, so every pinned fingerprint is the base game's. How to use it: docs/demo/HOOKS.md.
namespace CriticalMass.Sim.Config
{
    /// <summary>
    /// The demo switch and each lane's knobs (hung off DepthConfig.Demo). <see cref="On"/> is false by default: World.Demo is
    /// then null, every DemoHooks call returns its input, and ConfigHash skips this block. Only a sandbox match turns it on
    /// (DemoRules.ApplySandbox, on that match's own config).
    /// <para>Each lane's knob class is declared in that lane's own Sim/Demo/DemoHooks.*.cs file; a lane never edits this one.</para>
    /// </summary>
    public sealed class DemoConfig
    {
        /// <summary>The demo switch. Off everywhere except a sandbox match.</summary>
        public bool On = false;

        /// <summary>A team scores nothing while its own kaiju stands on the hill it holds: the agreed rule, on in every sandbox
        /// match. This one switch turns it on and off; nothing else in ComebackConfig comes with it.</summary>
        public bool KaijuStopsHillScore = true;

        /// <summary>The hill belongs to nobody and scores nothing until this many seconds of the match have gone (0 = open from the start,
        /// as agreed). Computer players walk there and take their places all the same. Waits for a yes: DemoRules.HillOpensAfter.</summary>
        public double HillOpensAfter = 0;

        /// <summary>Relics lie on the ground and picking one up opens its story card. Off in a sandbox match (a card over a fight hides
        /// the fighter); a normal match does not read it and always has them. View only: no rule looks at it.</summary>
        public bool StoryRelics = false;

        /// <summary>Lane 1 (class switch, enemy spawn, freeze, health): DemoHooks.Roster.cs.</summary>
        public RosterDemoConfig Roster = new RosterDemoConfig();
        /// <summary>Lane 2 (carry limit, carry slowdown, throw): DemoHooks.Biomass.cs.</summary>
        public BiomassDemoConfig Biomass = new BiomassDemoConfig();
        /// <summary>Lane 3 (young kaiju, corruption number): DemoHooks.Juvenile.cs.</summary>
        public JuvenileDemoConfig Juvenile = new JuvenileDemoConfig();
        /// <summary>Lane 5 (attack timing that belongs to the demo only): DemoHooks.Feel.cs.</summary>
        public FeelDemoConfig Feel = new FeelDemoConfig();
        /// <summary>What a player's blow can take down (his own side's walls, raised blocks): DemoHooks.Breaks.cs. Fingerprinted only while
        /// one of its settings is on.</summary>
        public BreaksDemoConfig Breaks = new BreaksDemoConfig();
        /// <summary>Sliding along walls, round corners and over the nest's stones: DemoHooks.Slide.cs. Fingerprinted only while one of its
        /// settings is on.</summary>
        public SlideDemoConfig Slide = new SlideDemoConfig();
        /// <summary>An enemy within reach at the press cannot simply walk out of the swing: DemoHooks.Swings.cs. Fingerprinted only while it is on.</summary>
        public SwingsDemoConfig Swings = new SwingsDemoConfig();
        /// <summary>How the computer fighters carry themselves at five a side: DemoHooks.Bots.cs.</summary>
        public BotsDemoConfig Bots = new BotsDemoConfig();

        /// <summary>The kaiju is on its feet for the last minute: DemoHooks.LastAct.cs. Off; waits for a yes. Fingerprinted only while it is on.</summary>
        public LastActDemoConfig LastAct = new LastActDemoConfig();

        /// <summary>The kaiju wakes up before it fights: Kaiju.Waking.cs. Off; waits for a yes. Fingerprinted only while it is on.</summary>
        public WakingDemoConfig Waking = new WakingDemoConfig();

        /// <summary>The computer fighters keep the hill when the other side has the kaiju: DemoHooks.KaijuSense.cs. Fingerprinted only while it is on.</summary>
        public KaijuSenseDemoConfig KaijuSense = new KaijuSenseDemoConfig();

        /// <summary>The side without the kaiju can take it out of the other side's hands: DemoHooks.SecondHalf.cs. Off; waits for a yes.
        /// Fingerprinted only while it is on.</summary>
        public SecondHalfDemoConfig SecondHalf = new SecondHalfDemoConfig();
        /// <summary>The second press on a short wall makes the whole piece a tall one: DemoHooks.TallWalls.cs. Off; waits for a yes.
        /// Fingerprinted only while it is on.</summary>
        public TallWallsDemoConfig TallWalls = new TallWallsDemoConfig();

        /// <summary>Picking in one go gets faster: DemoHooks.QuickPicks.cs. Off; waits for a yes. Fingerprinted only while it is on.</summary>
        public QuickPicksDemoConfig QuickPicks = new QuickPicksDemoConfig();
        /// <summary>Off for the owners: whose place the Builder and Demolitions take in their side: DemoHooks.FairClasses.cs.</summary>
        public FairClassesDemoConfig FairClasses = new FairClassesDemoConfig();

        /// <summary>The kaiju does not strike somebody it has just stunned: DemoHooks.FairClaw.cs. Off; waits for a yes. Fingerprinted only while it is on.</summary>
        public FairClawDemoConfig FairClaw = new FairClawDemoConfig();

        /// <summary>A stomp throws fighters off the island and a player can leap off it: DemoHooks.Edge.cs. Fingerprinted only while it is on.</summary>
        public EdgeDemoConfig Edge = new EdgeDemoConfig();
        /// <summary>Where the grown kaiju stomps and how soon the computer fighters notice it: DemoHooks.Stomp.cs. Fingerprinted only while one of them is on.</summary>
        public StompDemoConfig Stomp = new StompDemoConfig();

        /// <summary>A TNT's own share at the edge and its own fuse: DemoHooks.BigBang.cs. Off; waits for a yes. Fingerprinted only while it is on.</summary>
        public BigBangDemoConfig BigBang = new BigBangDemoConfig();

        public DemoConfig Clone()
        {
            var c = (DemoConfig)MemberwiseClone();
            c.Roster = Roster.Clone();
            c.Biomass = Biomass.Clone();
            c.Juvenile = Juvenile.Clone();
            c.Feel = Feel.Clone();
            c.Breaks = Breaks.Clone();
            c.Slide = Slide.Clone();
            c.Swings = Swings.Clone();
            c.Bots = Bots.Clone();
            c.LastAct = LastAct.Clone();
            c.Waking = Waking.Clone();
            c.KaijuSense = KaijuSense.Clone();
            c.SecondHalf = SecondHalf.Clone();
            c.TallWalls = TallWalls.Clone();
            c.QuickPicks = QuickPicks.Clone();
            c.FairClasses = FairClasses.Clone();
            c.FairClaw = FairClaw.Clone();
            c.Edge = Edge.Clone();
            c.Stomp = Stomp.Clone();
            c.BigBang = BigBang.Clone();
            return c;
        }
    }
}
