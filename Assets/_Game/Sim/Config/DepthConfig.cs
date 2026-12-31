namespace CriticalMass.Sim.Config
{
    /// <summary>
    /// The mechanics-depth lane (U-063 onward): class roles, biomass sources, base stations and upgrades, pickups, pings and
    /// map events. One block per rule set; every number of a rule lives in its block.
    /// <para>Classic = true is the game as it was before this lane (the browser rules plus DG-02..DG-41): every rule below is
    /// off, so the world hash of a Normal bot match is unchanged (the DG-21 golden test). GameConfig.CreateBrowser5v5() sets
    /// it; GameConfig.CreateDefault() (what the game runs) leaves the rules on. A rule is on when Classic is false and its
    /// own Enabled switch is true (DepthRules.On).</para>
    /// </summary>
    public sealed class DepthConfig
    {
        /// <summary>Master switch: true = none of the mechanics-depth rules run (the "classic" setting).</summary>
        public bool Classic = false;
        /// <summary>U-063: who may feed, corrupt and hand off; the six-class bot lineup.</summary>
        public RolesConfig Roles = new RolesConfig();
        /// <summary>U-064: wood and water on the map, the team stock at the base, supply bots.</summary>
        public SourcesConfig Sources = new SourcesConfig();
        /// <summary>U-065: the base station: live class switching and class upgrades.</summary>
        public StationsConfig Stations = new StationsConfig();
        /// <summary>U-066: coins, power-ups and their deterministic spawner.</summary>
        public PickupsConfig Pickups = new PickupsConfig();
        /// <summary>U-067: pings the bots answer, the bots' own calls, bot names and play styles.</summary>
        public PingsConfig Pings = new PingsConfig();
        /// <summary>U-068: map events: supply drop, egg exposed, bridge collapse.</summary>
        public MapEventsConfig Events = new MapEventsConfig();
        /// <summary>feat/light-weapons-1: the Builder's, Demolitions Expert's and Healer's light self-defence weapons.</summary>
        public LightWeaponsConfig LightWeapons = new LightWeaponsConfig();
        /// <summary>CM b13 [H]: the Miner mines; the team's Blacksmith hut levels 1 to 5.</summary>
        public HutConfig Hut = new HutConfig();
        /// <summary>CM b13 [B]: the Builder's walls and blocks.</summary>
        public BuildConfig Build = new BuildConfig();
        /// <summary>CM b13 [J]: dodge for every class (and jump over short walls).</summary>
        public DodgeConfig Dodge = new DodgeConfig();
        /// <summary>CM b13 [K]: Kaiju types from the biomass mix, inherent traits and fed powers.</summary>
        public KaijuTypesConfig KaijuTypes = new KaijuTypesConfig();
        /// <summary>CM b13 [C]: the corruption crystal, the roll and the wild Kaiju.</summary>
        public CorruptionConfig Corruption = new CorruptionConfig();
        /// <summary>b15: terrain height (stacked blocks, walkable pits). One switch: TerrainHeight.Enabled.</summary>
        public TerrainHeightConfig TerrainHeight = new TerrainHeightConfig();
        /// <summary>b15: combat feel (attack phases, hit reactions, class identity, ladder traffic); CombatFeelConfig.cs.</summary>
        public CombatFeelConfig CombatFeel = new CombatFeelConfig();
        /// <summary>b15: the bot brain (a light team brain that hands out jobs, group-up before an assault, target choice); Bots/TeamBrain.cs.</summary>
        public BotBrainConfig BotBrain = new BotBrainConfig();
        /// <summary>b15 rule A: the comeback rule (RALLY for the trailing team, the respawn curve). One switch: Comeback.Enabled.</summary>
        public ComebackConfig Comeback = new ComebackConfig();
        /// <summary>b15 rule B: each hut level is a team vote between two side-grades. One switch: HutChoices.Enabled.</summary>
        public HutChoicesConfig HutChoices = new HutChoicesConfig();
        /// <summary>b16: the physics audit fixes (Kaiju pins, blast shove, corner grazes, wall slide, gaps, crowds); Sim/B16/PhysicsFeel.cs.</summary>
        public PhysicsFeelConfig PhysicsFeel = new PhysicsFeelConfig();
        /// <summary>b16: the mechanics audit fixes (Kaiju waits off the circle, idle players, hut votes wait for humans, the hill
        /// count: Warrior weight and contributor cap, Healer focus); MechRulesConfig.cs.</summary>
        public MechRulesConfig Mech = new MechRulesConfig();
        /// <summary>Player-experience wave lane S2: never-silent presses and the class repairs; PlayerSeatConfig.cs.</summary>
        public PlayerSeatConfig Seat = new PlayerSeatConfig();
        /// <summary>Class moves (2026-11-22, lane 1): every class-moves switch, all off by default; MovesConfig.cs.</summary>
        public MovesConfig Moves = new MovesConfig();   // mv-hook
        /// <summary>Demo tools: the sandbox match's switch and knobs, off by default; Sim/Demo/DemoConfig.cs.</summary>
        public DemoConfig Demo = new DemoConfig();   // demo-hook

        public DepthConfig Clone()
        {
            var c = (DepthConfig)MemberwiseClone();
            c.LightWeapons = LightWeapons.Clone();
            c.Roles = Roles.Clone();
            c.Sources = Sources.Clone();
            c.Stations = Stations.Clone();
            c.Pickups = Pickups.Clone();
            c.Pings = Pings.Clone();
            c.Events = Events.Clone();
            c.Hut = Hut.Clone();
            c.Build = Build.Clone();
            c.Dodge = Dodge.Clone();
            c.KaijuTypes = KaijuTypes.Clone();
            c.Corruption = Corruption.Clone();
            c.TerrainHeight = TerrainHeight.Clone();
            c.CombatFeel = CombatFeel.Clone();
            c.BotBrain = BotBrain.Clone();
            c.Comeback = Comeback.Clone();   // b15
            c.HutChoices = HutChoices.Clone();   // b15
            c.PhysicsFeel = PhysicsFeel.Clone();   // b16
            c.Mech = Mech.Clone();   // b16
            c.Seat = Seat.Clone();   // player-experience S2
            c.Moves = Moves.Clone();   // mv-hook
            c.Demo = Demo.Clone();   // demo-hook
            return c;
        }
    }

    /// <summary>
    /// b15 bot brain (design advisor 2026-11-19, owner: "we will get it all into the game"). Full rules only: it runs when
    /// Enabled is true, DepthConfig.Classic is false and PhysicsConfig.Classic is false (TeamBrain.On), so the Classic and
    /// PhysicsOnly hashes never move; Enabled = false is the bot code before it, bit for bit. Deterministic, no RNG, and it
    /// reads only what a player on the team could see on the scoreboard and the map (bodies on the hill, the Kaiju, own
    /// team's positions): no hidden information.
    /// <list type="bullet">
    /// <item>(a) Jobs: a hostile Kaiju gets a KITE squad (KiteSquad fast fighters) that keeps it busy from the side away from
    /// the hill; everyone else stays on the hill (before: every bot left to fight it). GuardCount hill-squad bots never chase
    /// off the hill, even when the team is far ahead. Feeders keep the director's egg quota; Miners and Builders keep their
    /// class tasks and are called to the hill when it is lost by CallToHillDeficit bodies or more.</item>
    /// <item>(b) Group up: a hill bot walking in while the enemy holds the hill by RallyOutnumberedBy or more waits at
    /// StageRadius from the hill centre and goes in with the others once the group (staged plus own bodies on the hill)
    /// reaches the holders' disc bodies minus one (at least GroupMin, at most GroupShare x team) or the oldest has waited
    /// RallySeconds.</item>
    /// <item>(c) Target choice: a visible Healer within fight range first, else the lowest-health enemy within attack reach,
    /// else the nearest; the current target keeps TargetStickScore (no flicker).</item>
    /// </list>
    /// </summary>
    public sealed class BotBrainConfig
    {
        public bool Enabled = true;   // b15 integrator: ON by default in Full (TeamBrain.On keeps Classic and PhysicsOnly off)
        /// <summary>Kite squad size at 10 living bots or fewer, and above that.</summary>
        public int KiteSquad = 2, KiteSquadLarge = 3;
        /// <summary>A kiter needs this share of its HP when it is picked.</summary>
        public double KiteMinHpShare = 0.5;
        /// <summary>A kiter goes for the hostile Kaiju from this far (the plain FSM engages within 12 u).</summary>
        public double KiteEngageRange = 40;
        /// <summary>Hill-squad bots that never chase off the hill (the cocky rule skips them).</summary>
        public int GuardCount = 2;
        /// <summary>The staging ring: this far from the hill centre (outside the Kaiju's 13 u fight zone).</summary>
        public double StageRadius = 15;
        public int GroupMin = 3;
        public double GroupShare = 0.5;
        // b15 integrator: 12 -> 6 s. Combined 72 seeds (balance run 44855876723): leader-at-half 0.458 -> 0.606 (band 0.60-0.80),
        // blowout 0.097 -> 0.125 (limit 0.15), top-10 damage share 0.505 -> 0.501; RallyOutnumberedBy 3 as well overshot the blowout (0.153).
        public double RallySeconds = 6;
        /// <summary>A respawned bot stages only while the enemy has at least this many more bodies on the hill disc.</summary>
        public int RallyOutnumberedBy = 2;
        public bool TargetHealersFirst = true;
        public double TargetStickScore = 1.5;
        public int CallToHillDeficit = 3;
        /// <summary>KAIJU HOLDS NOTHING job (PR #219's rule: a team scores nothing while its own sided Kaiju stands in the hill
        /// ring). While that cuts our score and no enemy is on the disc, hill-job bots past the guards escort the Kaiju off the
        /// disc toward the enemy pad; they return the tick it leaves the ring or an enemy steps on the disc. The rule's own
        /// switch is read through TeamBrain.KaijuHoldsNothingRule (a partial-method hook: no rule on this base = never).</summary>
        public bool OwnKaijuEscort = true;
        /// <summary>Test lever for a base without PR #219: behave as if the rule were on (it does not change the score).</summary>
        public bool OwnKaijuRuleAssumed = false;

        public BotBrainConfig Clone() => (BotBrainConfig)MemberwiseClone();
    }

    /// <summary>U-068 map events (our rule). Timing in sim ticks at 30 Hz.</summary>
    public sealed class MapEventsConfig
    {
        public bool Enabled = true;
        /// <summary>
        /// Bridge collapse in the event rotation (2026-11-13, off by default). Nothing in the creator's spec asks for bridges
        /// that break (the brief: "bridges are walkable", no fall deaths); the co-founder saw the collapse as "random holes".
        /// Off: the rotation's bridge turn is a quiet minute with no event (a supply drop there instead broke the CM-64
        /// interception band, 77 of 100; the quiet minute keeps every band: 83 of 100). The rule, its warning, repair and
        /// tests are kept: true restores U-068 exactly; MapEvents.Start(KindBridge) ignores this switch.
        /// </summary>
        public bool BridgeCollapse = false;
        /// <summary>First event at 50 s, then one every 60 s; the three kinds rotate from a seed-fixed start.</summary>
        public double FirstEventTicks = 1500;
        public double PeriodTicks = 1800;
        /// <summary>Supply drop: centre-line spots (their z), warning 8 s, claim by standing 3 s uncontested within range, gone after 30 s.</summary>
        public double[] DropSpotsZ = { 34, 46, 22, 58 };
        public double DropWarnTicks = 240;
        public double DropClaimRange = 2.5;
        public double DropClaimTicks = 90;
        public double DropLifetimeTicks = 900;
        public double DropWood = 4;
        public double DropWater = 2;
        public double DropCoins = 10;
        public double DropPowerUpDelayTicks = 30;
        /// <summary>Bots: a bot within this range and in line of sight walks to the drop, at this utility (a healthy hill bot's fight still wins).</summary>
        public double BotDropRange = 12;
        public double BotDropUtility = 0.85;
        /// <summary>Egg exposed: 20 s in which every delivery counts this many times toward allegiance.</summary>
        public double EggWindowTicks = 600;
        public double EggFeedScale = 2;
        /// <summary>Bridge collapse: warning 8 s; the middle third within this half width falls; a span with fewer bridge cells there is skipped.</summary>
        public double BridgeWarnTicks = 240;
        public double BridgeHalfWidth = 3;
        public double BridgeMinCells = 2;
        /// <summary>A Builder within this range of a broken end holds interact 3 s and pays this much wood; else it rebuilds itself after 45 s.</summary>
        public double BridgeRepairRange = 3;
        public double BridgeRepairTicks = 90;
        public double BridgeRepairWood = 2;
        public double BridgeAutoRepairTicks = 1350;

        public MapEventsConfig Clone()
        {
            var c = (MapEventsConfig)MemberwiseClone();
            c.DropSpotsZ = (double[])DropSpotsZ.Clone();
            return c;
        }
    }

    /// <summary>U-067 pings, bot calls and play styles (our rule, to the HUD lane's spec). Timing in sim ticks at 30 Hz. Style arrays: Brawler, Guard, Harvester, Sapper.</summary>
    public sealed class PingsConfig
    {
        public bool Enabled = true;
        /// <summary>At most RateCount pings per actor in any RateWindowTicks (3 per 5 s, the HUD's limit).</summary>
        public double RateCount = 3;
        public double RateWindowTicks = 150;
        /// <summary>Ticks the marker lives (6 s; the view fades it). An answer already taken runs its own timer.</summary>
        public double PingLifeTicks = 180;
        public double AnswerRange = 40;
        public double MaxAttack = 3;
        public double MaxDefend = 3;
        public double MaxHelp = 2;
        /// <summary>A bot holding the hill answers only with at least this many teammates on the hill.</summary>
        public double HillMinMates = 2;
        public double AttackSeekRange = 8;
        public double AttackTicks = 360;
        public double ArriveRange = 1.5;
        public double DefendHoldRange = 5;
        public double DefendReach = 3;
        public double DefendTicks = 360;
        public double HelpTicks = 240;
        public double HelpKeepDistance = 2.5;
        /// <summary>Utility of following an order (over the hill's 0.7 + inertia, under a retreat's 0.9 only for the hurt, who drop the order first).</summary>
        public double OrderUtility = 0.98;
        /// <summary>Route slots per team (one per answered ping, round robin; a bot whose slot was reused walks straight).</summary>
        public double RouteSlotsPerTeam = 4;
        /// <summary>Bots call too.</summary>
        public bool BotCalls = true;
        public double BotHelpHpFraction = 0.35;
        public double BotPingCooldownTicks = 600;
        public double BotTeamPingGapTicks = 240;
        public double BotPingResponders = 1;
        /// <summary>Play styles: share of Warriors that are Guards, how readily each style fights, and its distance multiplier when answering Attack, and Defend or Help.</summary>
        public double WarriorGuardShare = 0.4;
        public double[] StyleFightScale = { 1.15, 0.95, 0.8, 1 };
        public double[] StyleAttackBias = { 0.6, 1, 1.5, 1 };
        public double[] StyleDefendBias = { 1, 0.6, 1.5, 1 };

        public PingsConfig Clone()
        {
            var c = (PingsConfig)MemberwiseClone();
            c.StyleFightScale = (double[])StyleFightScale.Clone();
            c.StyleAttackBias = (double[])StyleAttackBias.Clone();
            c.StyleDefendBias = (double[])StyleDefendBias.Clone();
            return c;
        }
    }

    /// <summary>U-066 pickups and drops (DG-39; our rule). Timing in sim ticks at 30 Hz.</summary>
    public sealed class PickupsConfig
    {
        public bool Enabled = true;
        /// <summary>Walk-over reach from the pickup centre, added to the actor's radius.</summary>
        public double PickupRange = 1.2;
        /// <summary>Slots of the fixed pickup pool.</summary>
        public double Capacity = 96;
        /// <summary>Coins a knocked-out actor leaves where it fell, and how long they lie there (20 s).</summary>
        public double CoinsPerKnockOut = 3;
        public double CoinDropLifetimeTicks = 600;
        /// <summary>Coin piles on the map: west-half (x, z) anchors, each mirrored; value, first spawn and respawn after a pick-up (30 s).</summary>
        public double[] CoinAnchors = { 31, 17, 31, 56, 46, 29, 46, 51, 52, 11 };
        public double CoinPileValue = 5;
        public double CoinFirstTicks = 150;
        public double CoinRespawnTicks = 900;
        /// <summary>Power-up spots on the centre line (x = half the map width): their z.</summary>
        public double[] PowerSpotsZ = { 30, 50, 14, 66 };
        /// <summary>First power-up at 20 s, then one every 45 s; announced 5 s before it can be taken; gone 30 s after that.</summary>
        public double FirstPowerUpTicks = 600;
        public double PowerUpPeriodTicks = 1350;
        public double PowerUpArmTicks = 150;
        public double PowerUpLifetimeTicks = 900;
        public double HasteSpeed = 1.3;
        public double HasteTicks = 300;
        public double MightDamage = 1.5;
        public double MightTicks = 300;
        public double WardHp = 60;
        public double WardTicks = 450;
        /// <summary>A knocked-out carrier drops its power-up when at least this much time was left; the drop lies 15 s.</summary>
        public double DropMinTicks = 60;
        public double DropLifetimeTicks = 450;
        /// <summary>Bots: a bot in transit or in a fight goes for a power-up within this range and in line of sight, at this utility.</summary>
        public double BotGrabRange = 9;
        public double BotGrabUtility = 0.97;

        public PickupsConfig Clone()
        {
            var c = (PickupsConfig)MemberwiseClone();
            c.CoinAnchors = (double[])CoinAnchors.Clone();
            c.PowerSpotsZ = (double[])PowerSpotsZ.Clone();
            return c;
        }
    }

    /// <summary>
    /// U-065 base stations. The switch cooldown is Respawn.ClassSwitchCooldownTicks (CM-54, 150). The ladder rows are
    /// cm/CM-39's (cost 3 then 5, +15% then +30% max HP); the water column and paying in wood are ours.
    /// </summary>
    public sealed class StationsConfig
    {
        public bool Enabled = true;
        /// <summary>The station zone: within this distance of the own pad centre.</summary>
        public double Range = 4.5;
        /// <summary>Wood to go from level L to L + 1 (index L - 1).</summary>
        public double[] UpgradeWood = { 3, 5 };
        /// <summary>Water to go from level L to L + 1.</summary>
        public double[] UpgradeWater = { 1, 2 };
        /// <summary>Max HP bonus at level L + 1 (index L - 1), over the class row.</summary>
        public double[] MaxHpBonus = { 0.15, 0.3 };
        /// <summary>Seconds the ability stays locked after a live class switch.</summary>
        public double SwitchAbilityLockSeconds = 3;
        /// <summary>Bots: a Builder bot in its station tries to buy once per this many ticks.</summary>
        public double BotBuyPeriodTicks = 30;

        public StationsConfig Clone()
        {
            var c = (StationsConfig)MemberwiseClone();
            c.UpgradeWood = (double[])UpgradeWood.Clone();
            c.UpgradeWater = (double[])UpgradeWater.Clone();
            c.MaxHpBonus = (double[])MaxHpBonus.Clone();
            return c;
        }
    }

    /// <summary>
    /// U-064 biomass sources (DG-42; our rule from Travis's list "Meat / Wood / Water / Corruption"). Timing in sim ticks.
    /// Per-class arrays are indexed by (int)ClassId: Warrior, Farmer, Miner, Demolitions, Builder, Healer.
    /// </summary>
    public sealed class SourcesConfig
    {
        public bool Enabled = true;
        /// <summary>Wood groves: (x, z) anchors on the west half, each mirrored to the east; placed on the nearest open floor.</summary>
        public double[] WoodAnchors = { 8, 29, 27, 14, 27, 59 };
        /// <summary>Water springs: west-half anchors, mirrored; an anchor on the centre line (x = 56) is a single spring.</summary>
        public double[] WaterAnchors = { 43, 45, 50, 6, 56, 64 };
        public double WoodCharges = 4;
        public double WaterCharges = 3;
        /// <summary>Ticks for one charge to grow back (wood 20 s, water 15 s).</summary>
        public double WoodRegrowTicks = 600;
        public double WaterRegrowTicks = 450;
        /// <summary>Gather time = class GatherSeconds x this. Builders and Miners chop fastest.</summary>
        public double[] WoodGatherScale = { 1, 1.5, 0.5, 0.75, 0.5, 1 };
        /// <summary>Healers and Farmers draw water fastest.</summary>
        public double[] WaterGatherScale = { 1, 1, 1, 1, 1, 0.67 };
        /// <summary>Allegiance per unit fed to the egg (plant is 10, meat 6).</summary>
        public double WoodAllegiancePerUnit = 7;
        public double WaterAllegiancePerUnit = 4;
        /// <summary>Instability one unit of water removes when fed to the egg (a corruption unit adds 9).</summary>
        public double WaterCoolPerUnit = 3;
        /// <summary>The base zone: a press of interact within this distance of the own pad centre banks the load.</summary>
        public double BankRange = 4.5;
        /// <summary>Placement: rings searched around an anchor, and keep-outs from other landmarks.</summary>
        public double PlaceSearchRings = 8;
        public double NodeKeepOut = 4;
        public double ShrineKeepOut = 5.5;
        public double HillKeepOut = 3;
        public double PadKeepOut = 2;
        /// <summary>Bots: floor(living bots x this) per team run supply before the hatch (16: 2, 5: 0).</summary>
        public double SupplyFraction = 0.125;
        /// <summary>Bots: which classes run supply, lowest first; 9 = never.</summary>
        public double[] SupplyClassRank = { 9, 9, 1, 2, 0, 9 };
        /// <summary>Bots: utility of the supply run (under a hill bot's fight at full health, over the hill's 0.7).</summary>
        public double SupplyUtility = 0.8;

        public SourcesConfig Clone()
        {
            var c = (SourcesConfig)MemberwiseClone();
            c.WoodAnchors = (double[])WoodAnchors.Clone();
            c.WaterAnchors = (double[])WaterAnchors.Clone();
            c.WoodGatherScale = (double[])WoodGatherScale.Clone();
            c.WaterGatherScale = (double[])WaterGatherScale.Clone();
            c.SupplyClassRank = (double[])SupplyClassRank.Clone();
            return c;
        }
    }

    /// <summary>
    /// U-063 class roles (our rule; Travis names the classes and their jobs, not who may feed). Indexed by (int)ClassId:
    /// Warrior, Farmer, Miner, Demolitions, Builder, Healer.
    /// </summary>
    public sealed class RolesConfig
    {
        public bool Enabled = true;
        /// <summary>
        /// May this class hand biomass (plant, meat, wood, water) to the egg? U-070 (owner 2026-11-12, supersedes U-063's
        /// Farmers-only feeding): every class, at every team size, as in the browser. False entries restore the old refusal.
        /// </summary>
        public bool[] MayFeed = { true, true, true, true, true, true };
        /// <summary>U-070: the class that is BEST at feeding (the Farmer): its deliveries count BestFeederBonus extra, on top of
        /// its browser carry (3 a trip) and gather speed (1 s). Other classes hand their food to it for the PassBonus.</summary>
        public bool[] BestFeeder = { false, true, false, false, false, false };
        /// <summary>U-070: extra allegiance share of a best feeder's delivery (0.25 = a Farmer's unit counts 1.25). Chosen from the PR table.</summary>
        public double BestFeederBonus = 0.25;
        /// <summary>U-070: extra allegiance share of a unit that reached the egg through a hand-off to a Farmer or the team stock
        /// (the optional plays): paid once, on delivery, never on a deposit (no bank-and-withdraw loop).</summary>
        public double PassBonus = 0.1;
        /// <summary>U-070 bots: a Farmer bot's gather utility is scaled by this (it prioritises feeding).</summary>
        public double BestFeederGatherBias = 1.25;
        /// <summary>U-070 bots: any bot holding food within this many units of the shrine goes to deliver it.</summary>
        public double DeliverNearShrine = 10;
        /// <summary>
        /// May this class gather, carry and deliver corruption? U-072 (2026-11-12): every class but the Healer (she purifies). U-063
        /// allowed only the raiders (Warrior, Miner, Demolitions): bots then ran about 4 units a match against 8.5 before, the
        /// berserk share fell to 0 of 100 (band 0.10..0.50) and the idle-player team won 2 of 200 (floor 30).
        /// </summary>
        public bool[] MayCorrupt = { true, true, true, true, true, false };
        /// <summary>U-072 bots: the classes a team that is behind sends on a deliberate corruption run first (the raiders).</summary>
        public bool[] CorruptionRunner = { true, false, true, true, false, false };
        /// <summary>A carrier that may not feed hands its biomass to an allied feeder within this distance (edge to edge) by holding interact.</summary>
        public double HandoffRange = 1.6;
        /// <summary>Sim ticks between two DeliverRefused events for one actor (a held key never floods the event ring).</summary>
        public double RefuseLockTicks = 45;
        /// <summary>
        /// The bot lineup when the rules are on (replaces Bots.ClassMix): every class on the field so every role exists.
        /// At 16: 5 Warriors, 4 Farmers, 2 Miners, 2 Demolitions, 1 Builder, 2 Healers. Teams of SmallTeamMax or fewer
        /// use SmallTeamClassMix.
        /// </summary>
        public double[] ClassMix = { 0.3125, 0.25, 0.125, 0.125, 0.0625, 0.125 };
        /// <summary>
        /// The lineup for a team of SmallTeamMax or fewer: more fighters, no Demolitions or Builder (a five with one of each
        /// class had a single Warrior and two classes with no weapon). At 5: 2 Warriors, Farmer, Miner, Healer. Measured on
        /// 200 passive 5v5 seeds (the idle player's team winning): one of each class 16, this lineup 20, two Farmers and no
        /// Healer 0 (an idle player's team wins by cutting down the other side's only Farmer).
        /// </summary>
        public double SmallTeamMax = 8;
        public double[] SmallTeamClassMix = { 0.4, 0.2, 0.2, 0, 0, 0.2 };
        /// <summary>Bots: an escort (an egg-duty bot that may not feed) follows the nearest allied carrier within this many units.</summary>
        public double EscortSeekRange = 30;
        /// <summary>Bots: an escort stops this close to the carrier it guards.</summary>
        public double EscortKeepDistance = 2.5;
        /// <summary>Bots: utility of escorting (over the 0.6 x hp fight of an egg-duty bot, under an intercept at 1).</summary>
        public double EscortUtility = 0.75;
        /// <summary>
        /// U-076 bots: the hill squad. Every director period, ceil(hill-duty bots x HillSquadFraction) of a team's hill-duty
        /// bots that do not run supply hold the hill and leave the side jobs (power-ups, supply drops, calls other than Defend)
        /// to the rest; food a squad bot picks up it still walks to the egg (keeping it cost the CM-64 band: 84 -> 77 of 100). Picked by play style (HillSquadStyleRank, lowest first: Guard, Brawler, Sapper, Harvester), a bot
        /// already in the squad first, then the one nearest the hill. 0 = no squad (every hill bot free for side jobs).
        /// </summary>
        public double HillSquadFraction = 0.5;
        /// <summary>U-076: squad rank per play style, indexed Brawler, Guard, Harvester, Sapper (BotNames).</summary>
        public double[] HillSquadStyleRank = { 1, 0, 3, 2 };
        /// <summary>
        /// U-077 bots: the director's short-handed plan (CM-09: one egg-duty bot, everyone else on the hill) starts only when
        /// the team is down by at least this share of the other side's active players. The browser plan was made for 5v5,
        /// where one idle player is 20%; at 16v16 one idle player (6%) pulled three of four egg-duty bots onto the hill and,
        /// with these rules on, won the idle player's team 142 of 200 matches (an all-bot team wins about half).
        /// </summary>
        public double ShortHandedMinShare = 0.15;

        public RolesConfig Clone()
        {
            var c = (RolesConfig)MemberwiseClone();
            c.MayFeed = (bool[])MayFeed.Clone();
            c.BestFeeder = (bool[])BestFeeder.Clone();
            c.MayCorrupt = (bool[])MayCorrupt.Clone();
            c.CorruptionRunner = (bool[])CorruptionRunner.Clone();
            c.ClassMix = (double[])ClassMix.Clone();
            c.SmallTeamClassMix = (double[])SmallTeamClassMix.Clone();
            c.HillSquadStyleRank = (double[])HillSquadStyleRank.Clone();
            return c;
        }
    }

    // =====================================================================================================================
    // LIGHT WEAPONS (feat/light-weapons-1, 2026-11-14). Art lead's request, approved in principle by the owner: "the
    // demolishing, healer, and builder all need ... some sort of weapon, nothing too strong like the warrior but something
    // to defend them." EVERY number of the rule is in this block, for the owner and the mechanics owner to tune.
    // Reference: the Warrior's Cleave is 22 damage every 0.7 s (about 31 damage per second), 1.7 u reach, 120 degrees.
    // Recommended (cautious) option: Demolitions about 37% and Healer about 32% of the Warrior's damage per second, shorter
    // reach, and a small shove that makes space rather than kills. The Builder keeps the swing he already had (the CM-56
    // miner copy, about 76%); his row only adds the shove. Off (Enabled false, or DepthConfig.Classic) = the game before.
    // =====================================================================================================================

    /// <summary>One light weapon: a short blunt swing (tool-like, no blade) through the normal melee path.</summary>
    public sealed class LightWeapon
    {
        /// <summary>Damage per hit (before the Might pickup).</summary>
        public double Damage;
        /// <summary>Reach from the wielder's centre (u); a target counts when its body edge is inside.</summary>
        public double Range;
        /// <summary>Full width of the swing arc (degrees).</summary>
        public double ArcDeg;
        /// <summary>Seconds between swings (the attack cooldown; the Healer shares it with her Mend).</summary>
        public double CooldownSeconds;
        /// <summary>Wind-up before contact and follow-through after it (real seconds at the pace; 0 with sim physics off).</summary>
        public double WindupSeconds;
        public double RecoverySeconds;
        /// <summary>Push on every hit that lands (u travelled at mass 1; heavier classes move less). With fighter knockback
        /// on, the normal damage knock counts toward it, so the total push is this, never more.</summary>
        public double Shove;

        public LightWeapon Clone() => (LightWeapon)MemberwiseClone();
    }

    /// <summary>feat/light-weapons-1: light self-defence weapons for the three support classes (LightWeapons.cs rules).</summary>
    public sealed class LightWeaponsConfig
    {
        public bool Enabled = true;
        /// <summary>Builder MALLET: today's swing unchanged (16 every 0.65 s, 1.5 u, 90 degrees), plus the shove.</summary>
        public LightWeapon Builder = new LightWeapon
        {
            Damage = 16, Range = 1.5, ArcDeg = 90, CooldownSeconds = 0.65, WindupSeconds = 0.10, RecoverySeconds = 0.08, Shove = 0.5,
        };
        /// <summary>Demolitions PRY BAR (she had no attack): 9 every 0.75 s, 1.3 u, 90 degrees, a slightly slower wind-up.</summary>
        public LightWeapon Demolitions = new LightWeapon
        {
            Damage = 9, Range = 1.3, ArcDeg = 90, CooldownSeconds = 0.75, WindupSeconds = 0.12, RecoverySeconds = 0.10, Shove = 0.5,
        };
        /// <summary>Healer LANTERN: 8 every 0.8 s, 1.2 u, 90 degrees, the biggest shove. Her attack press MENDS first; the
        /// lantern swings only when no hurt ally is in mend range, and it shares her mend cooldown (every swing costs a mend).</summary>
        public LightWeapon Healer = new LightWeapon
        {
            Damage = 8, Range = 1.2, ArcDeg = 90, CooldownSeconds = 0.8, WindupSeconds = 0.12, RecoverySeconds = 0.10, Shove = 0.6,
        };

        public LightWeaponsConfig Clone()
        {
            var c = (LightWeaponsConfig)MemberwiseClone();
            c.Builder = Builder.Clone();
            c.Demolitions = Demolitions.Clone();
            c.Healer = Healer.Clone();
            return c;
        }
    }
}
