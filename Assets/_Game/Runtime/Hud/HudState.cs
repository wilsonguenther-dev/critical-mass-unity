using System;
using CriticalMass.Runtime.Hud.Interact;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// Everything the HUD shows, copied out of the Sim once per frame by HudBinder.Read. Plain fields, reused every frame
    /// (no allocation). The HUD never writes the Sim; a capture may overwrite this copy (GameHud.PreviewOverride) to show a
    /// state the match has not reached, which changes only what is drawn.
    /// </summary>
    public sealed class HudState
    {
        // match (win condition first)
        public double ClockRemaining;
        /// <summary>Sandbox: the demo board was opened, so the match does not end by itself (DemoHooks.FreePlay).</summary>
        public bool FreePlay;
        public bool Ended;
        public MatchResult Winner;
        /// <summary>Score = seconds of hill held (Match.DecideWinner compares HillSeconds).</summary>
        public int ScoreAzure, ScoreCrimson;
        public int OnHillAzure, OnHillCrimson;
        /// <summary>b16 the hill count: the weighted bodies that count after the cap per team, the cap (0 = no cap), and whether
        /// the local player is on the idle autopilot ("A bot is playing for you").</summary>
        public int CountedAzure, CountedCrimson, HillCap;
        public bool Autopiloted;
        public HillState Hill;
        /// <summary>Azure's share of held hill time, 0.5 when nobody has held it yet.</summary>
        public float HillShareAzure;
        /// <summary>b15 D0: the team (0 Azure, 1 Crimson) whose hill score its own Kaiju is cutting right now; -1 none.</summary>
        public int KaijuBlocksHill = -1;
        /// <summary>Whose colour and crown the hill has on the match screen: of the side that gets points from it (HillSays.Colour).</summary>
        public HillState HillColour => KaijuBlocksHill >= 0 && DemoHud.Active ? HillState.Neutral : Hill;
        /// <summary>The goal line's place words: I am not on the hill; a kaiju that attacks me is close; a wild one is on the
        /// hill. Each lets go a few metres later than it takes hold, so the line never flickers.</summary>
        public bool OffHill, KaijuNear, WildOnHill;
        /// <summary>I am at the hill and not in its ring, so I do not count; I stand on the healing spot of my base; I have stood about for a while
        /// (HillLead.Still; the screen sets it).</summary>
        public bool BesideHill, OnPad, Still;
        /// <summary>The first seconds: the line says what wins (DemoHudWords.WinsNow; the screen sets it).</summary>
        public bool Wins;
        /// <summary>I stand where the egg takes what I carry.</summary>
        public bool AtEgg;
        /// <summary>I stand where a bulb gives me something.</summary>
        public bool AtBulb;
        /// <summary>My hands are empty and what I threw lies on the ground: did it miss the egg?</summary>
        public DemoHooks.LooseLoad Loose;
        /// <summary>No time to carry anything anywhere: an enemy I can see is near, or was a moment ago, or my health is low.</summary>
        public bool InAFight;
        /// <summary>From here an enemy is near; he must be this far off to count no more; and so long after the last one it is still a fight.</summary>
        public const double FoeNear = 8, FoeGone = 10, FightSeconds = 2;
        internal bool LowHealth, FoeBeside;
        internal double FoeAt = double.NegativeInfinity;
        /// <summary>The match FoeAt is a time of.</summary>
        internal World FoeIn;
        /// <summary>No bulb on the map has anything left to pick up.</summary>
        public bool NoBulb;
        /// <summary>He has not done the goal of his class yet, and it can be done now (DemoGuide.GoalOpen; the screen sets it).</summary>
        public bool GoalOpen;
        /// <summary>The guide is on and he has never fed the egg in this match: the screen says what he sees, "glowing bulbs" (the screen sets it).</summary>
        public bool NewToFood;
        /// <summary>He has fed the egg himself in this match (DemoGuide.HasFed; the screen sets it): then he is told to fetch more.</summary>
        public bool HasFed;
        /// <summary>He has once carried a good armful (DemoGuide.HasFilled; the screen sets it): then he knows that he can.</summary>
        public bool HasFilled;
        /// <summary>The egg needs no more from us: the other side cannot catch up before it hatches.</summary>
        public bool EggSafe;
        /// <summary>The other side runs away with the hill: every one of us is needed there, whatever he was doing.</summary>
        public bool HillSlips;
        /// <summary>What the egg got from us must lead by this much and by this much for each second left (a piece of biomass is 10; a side seldom brings more than one in
        /// ten seconds); by how many points the hill slips; and both let go later than they take hold, so no line flickers.</summary>
        public const double SafeLead = 100, SafePerSecond = 1, SafeSlack = 30, SlipsBy = 30, SlipsSlack = 10;
        public static bool IsEggSafe(bool was, double ours, double theirs, double untilHatch) => ours - theirs >= SafeLead + SafePerSecond * untilHatch - (was ? SafeSlack : 0);
        public static bool IsHillSlipping(bool was, double ours, double theirs) => theirs - ours >= SlipsBy - (was ? SlipsSlack : 0);
        /// <summary>Seconds on the clock until the hill opens, 0 = it is open (DemoConfig.HillOpensAfter).</summary>
        public int HillOpensIn;
        public const double HillSlack = 4, NearMetres = 12, NearLetsGo = 16;

        // Kaiju second
        public KaijuState Kaiju;
        public bool Hatched;
        public double UntilHatch;
        /// <summary>A kaiju that was knocked out: the seconds until it is back (0 = it stands).</summary>
        public double KaijuDownFor;
        /// <summary>Review fix (lane F): no Kaiju this match (Duel, Practice Range: HatchSeconds past MatchSeconds).</summary>
        public bool NoKaiju;
        public static bool NoKaijuIn(CriticalMass.Sim.Config.GameConfig c) => c != null && c.HatchSeconds > c.MatchSeconds;
        /// <summary>Review fix round 2 (pass-2 N4): the Practice Range has no hill (lane F: MatchRules.NoHill, radius 0).</summary>
        public bool NoHill;
        public static bool NoHillIn(CriticalMass.Sim.Config.GameConfig c) => c != null && (c.Hill == null || c.Hill.Radius <= 0);
        /// <summary>Egg: hatch progress; hatched: Kaiju health. 0..1.</summary>
        public float KaijuMeter01;
        /// <summary>Instability over the berserk threshold, 0..1.</summary>
        public float Instability01;
        public bool BerserkLocked;
        public float AllegianceAzure, AllegianceCrimson;

        // player third
        public bool HasPlayer;
        public TeamId Team;
        public ClassId Cls;
        public bool Alive;
        public float Hp, MaxHp;
        public float AttackCd01, AbilityCd01;
        public float AbilityCdSeconds;
        public CarryKind Carry;
        public int CarryAmount;
        public double RespawnIn;
        public float PlayerX, PlayerZ;
        public int Kills, Deaths;
        /// <summary>feat/light-weapons-2: a Healer whose attack press would swing the lantern now (nobody hurt to mend in
        /// range); the attack slot then reads LANTERN instead of MEND.</summary>
        public bool HealerLantern;
        /// <summary>b12 r3: a Demolitionist whose attack press throws TNT under these rules (b12-jz), whether it is ready now,
        /// and its reload (0..1 of the cooldown, seconds left). The attack slot then reads TNT when ready, else PRY BAR with the
        /// TNT reload sweeping over it.</summary>
        public bool DemoTntOnAttack, DemoTntReady;
        public float DemoTntCd01, DemoTntSeconds;

        public float Hp01 => MaxHp > 0 ? Math.Max(0f, Math.Min(1f, Hp / MaxHp)) : 0f;

        public void CopyFrom(HudState o)
        {
            ClockRemaining = o.ClockRemaining; FreePlay = o.FreePlay; Ended = o.Ended; Winner = o.Winner;
            ScoreAzure = o.ScoreAzure; ScoreCrimson = o.ScoreCrimson; OnHillAzure = o.OnHillAzure; OnHillCrimson = o.OnHillCrimson;
            CountedAzure = o.CountedAzure; CountedCrimson = o.CountedCrimson; HillCap = o.HillCap; Autopiloted = o.Autopiloted;
            Hill = o.Hill; HillShareAzure = o.HillShareAzure; KaijuBlocksHill = o.KaijuBlocksHill;
            OffHill = o.OffHill; BesideHill = o.BesideHill; OnPad = o.OnPad; Still = o.Still; Wins = o.Wins; KaijuNear = o.KaijuNear; WildOnHill = o.WildOnHill; AtEgg = o.AtEgg; AtBulb = o.AtBulb; Loose = o.Loose; InAFight = o.InAFight; LowHealth = o.LowHealth; FoeBeside = o.FoeBeside; FoeAt = o.FoeAt; FoeIn = o.FoeIn; NoBulb = o.NoBulb; GoalOpen = o.GoalOpen; HasFed = o.HasFed; NewToFood = o.NewToFood; HasFilled = o.HasFilled; EggSafe = o.EggSafe; HillSlips = o.HillSlips; HillOpensIn = o.HillOpensIn;
            Kaiju = o.Kaiju; Hatched = o.Hatched; UntilHatch = o.UntilHatch; KaijuDownFor = o.KaijuDownFor; KaijuMeter01 = o.KaijuMeter01;
            Instability01 = o.Instability01; BerserkLocked = o.BerserkLocked; AllegianceAzure = o.AllegianceAzure; AllegianceCrimson = o.AllegianceCrimson;
            HasPlayer = o.HasPlayer; Team = o.Team; Cls = o.Cls; Alive = o.Alive; Hp = o.Hp; MaxHp = o.MaxHp;
            AttackCd01 = o.AttackCd01; AbilityCd01 = o.AbilityCd01; AbilityCdSeconds = o.AbilityCdSeconds;
            Carry = o.Carry; CarryAmount = o.CarryAmount; RespawnIn = o.RespawnIn; PlayerX = o.PlayerX; PlayerZ = o.PlayerZ;
            Kills = o.Kills; Deaths = o.Deaths;
            HealerLantern = o.HealerLantern;
            DemoTntOnAttack = o.DemoTntOnAttack; DemoTntReady = o.DemoTntReady; DemoTntCd01 = o.DemoTntCd01; DemoTntSeconds = o.DemoTntSeconds;
        }
    }

    /// <summary>Reads the Sim into a HudState. Read-only on the World; allocation-free (HudBinderTests).</summary>
    public static class HudBinder
    {
        /// <summary>The local player's actor id (actor 0 is the human, SimDriverBehaviour / HumanInputSource).</summary>
        public static int LocalActor => LocalSeat.Actor;   // online-rooms-2: was const 0

        public static void Read(World w, int localId, HudState s)
        {
            MatchState m = w.Match;
            GameConfig c = w.Config;
            // Timers read in real seconds at any match speed (Flow.MatchSpeed.DisplayPace; 1 in tests).
            s.HillOpensIn = DemoHooks.HillClosed(w) ? (int)Math.Ceiling(global::CriticalMass.Runtime.Flow.MatchSpeed.ToReal(c.Depth.Demo.HillOpensAfter - m.Time)) : 0;
            s.ClockRemaining = Math.Max(0, global::CriticalMass.Runtime.Flow.MatchSpeed.ToReal(c.MatchSeconds - m.Time));
            s.FreePlay = DemoHooks.FreePlay(w);
            s.Ended = m.Phase == MatchPhase.Ended;
            s.Winner = m.Winner;
            s.ScoreAzure = (int)Math.Floor(m.HillSeconds.Azure);
            s.ScoreCrimson = (int)Math.Floor(m.HillSeconds.Crimson);
            s.OnHillAzure = (int)m.HillCount.Azure;
            s.OnHillCrimson = (int)m.HillCount.Crimson;
            int cap = MechRules.HillCap(w);   // b16 the hill count
            s.HillCap = cap == int.MaxValue ? 0 : cap;
            s.CountedAzure = w.Mech != null ? w.Mech.HillCounted[0] : s.OnHillAzure;
            s.CountedCrimson = w.Mech != null ? w.Mech.HillCounted[1] : s.OnHillCrimson;
            s.Autopiloted = MechRules.Autopiloted(w, localId);
            HillSays.Read(w, out s.Hill, out s.KaijuBlocksHill);   // b15 D0; one source for everything that says who has it
            double held = m.HillSeconds.Azure + m.HillSeconds.Crimson;
            s.HillShareAzure = held > 1e-6 ? (float)(m.HillSeconds.Azure / held) : 0.5f;

            Kaiju k = w.Kaiju;
            s.Kaiju = k.State;
            s.Hatched = m.Hatched;
            s.NoKaiju = HudState.NoKaijuIn(c);
            s.NoHill = HudState.NoHillIn(c);
            s.UntilHatch = Math.Max(0, global::CriticalMass.Runtime.Flow.MatchSpeed.ToReal(c.HatchSeconds - m.Time));
            s.KaijuDownFor = m.Hatched && k.State != KaijuState.Egg && k.KoIn > 0 ? global::CriticalMass.Runtime.Flow.MatchSpeed.ToReal(k.KoIn) : 0;
            if (!m.Hatched || k.State == KaijuState.Egg)
                s.KaijuMeter01 = c.HatchSeconds > 0 ? Clamp01((float)(m.Time / c.HatchSeconds)) : 1f;
            else
                s.KaijuMeter01 = k.MaxHp > 0 ? Clamp01((float)(k.Hp / k.MaxHp)) : 0f;
            double thr = c.KaijuFeed.BerserkThreshold;
            s.Instability01 = thr > 0 ? Clamp01((float)(m.Instability / thr)) : 0f;
            s.BerserkLocked = m.BerserkLocked;
            s.AllegianceAzure = (float)m.Allegiance.Azure;
            s.AllegianceCrimson = (float)m.Allegiance.Crimson;

            s.HasPlayer = localId >= 0 && localId < w.ActorCount;
            Place(w, localId, s);
            if (!s.HasPlayer) return;
            Actor a = w.Actors[localId];
            ClassConfig cc = c.Class(a.Cls); // b15: the live row (combat feel rows in Full)
            s.Team = a.Team;
            TeamId other = a.Team == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
            s.EggSafe = HudState.IsEggSafe(s.EggSafe, m.Allegiance[a.Team], m.Allegiance[other], s.UntilHatch);
            s.HillSlips = !s.NoHill && HudState.IsHillSlipping(s.HillSlips, m.HillSeconds[a.Team], m.HillSeconds[other]);
            s.Cls = a.Cls;
            s.Alive = a.Alive;
            s.Hp = (float)Math.Max(0, a.Hp);
            s.MaxHp = (float)a.MaxHp;
            // feat/light-weapons-2: a light-weapon swing sets its own cooldown; the slot sweeps over that length.
            LightWeapon lw = LightWeapons.Of(w, a.Cls);
            double atkCd = lw != null && a.Cls != ClassId.Healer ? lw.CooldownSeconds : cc.AttackCooldown;
            s.AttackCd01 = atkCd > 0 ? Clamp01((float)(a.AttackCd / atkCd)) : 0f;
            bool aim = localId < w.HasAim.Length && w.HasAim[localId] == 1;
            s.HealerLantern = a.Cls == ClassId.Healer && (lw != null || CombatFeel.On(c)) && a.Alive
                && Healer.MendTarget(w, localId, aim ? w.Inputs[localId].AimX : double.NaN, aim ? w.Inputs[localId].AimZ : double.NaN) < 0;
            DemolitionsTntConfig tnt = c.Abilities.DemolitionsTnt;
            s.DemoTntOnAttack = a.Cls == ClassId.Demolitions && tnt.ThrowOnAttack && !c.Depth.Classic && !MovesHooks.OffenceConfigTntOnDigOnly(c);   // class moves T1-1 (integrator)
            int tntWait = s.DemoTntOnAttack && w.Demolitions != null ? Demolitions.TntWaitTicks(w, localId) : 0;
            s.DemoTntReady = s.DemoTntOnAttack && tntWait <= 0;
            double tntCdTicks = CombatFeel.TntCooldown(c); // b15: the combat feel TNT cooldown in Full (sim ticks)
            s.DemoTntCd01 = s.DemoTntOnAttack && tntCdTicks > 0 ? Clamp01((float)(tntWait / tntCdTicks)) : 0f;
            s.DemoTntSeconds = s.DemoTntOnAttack ? (float)(tntWait / c.SimHz) : 0f;
            s.AbilityCd01 = cc.AbilityCooldown > 0 ? Clamp01((float)(a.AbilityCd / cc.AbilityCooldown)) : 0f;
            s.AbilityCdSeconds = (float)Math.Max(0, a.AbilityCd);
            s.Carry = a.Carry;
            s.CarryAmount = a.CarryAmount;
            s.RespawnIn = a.Alive ? 0 : Math.Max(0, global::CriticalMass.Runtime.Flow.MatchSpeed.ToReal(a.RespawnIn));
            s.PlayerX = (float)w.X[localId];
            s.PlayerZ = (float)w.Z[localId];
            s.Kills = a.Kills;
            s.Deaths = a.Deaths;
        }

        static void Place(World w, int me, HudState s)
        {
            Kaiju k = w.Kaiju;
            double r = s.NoHill ? 0 : w.Config.Hill.Radius, hx = w.Map.Hill.X, hz = w.Map.Hill.Z;
            bool up = w.Match.Hatched && k.State != KaijuState.Egg && k.KoIn <= 0;
            s.WildOnHill = up && !s.NoHill && k.State == KaijuState.Berserk && Within(k.X - hx, k.Z - hz, r + (s.WildOnHill ? HudState.HillSlack : 2));
            if (!s.HasPlayer) { s.OffHill = s.BesideHill = s.OnPad = s.KaijuNear = s.AtEgg = s.AtBulb = s.InAFight = s.LowHealth = s.FoeBeside = false; s.FoeAt = double.NegativeInfinity; s.Loose = DemoHooks.LooseLoad.None; return; }
            s.NoBulb = !DemoAsks.BulbLeft(w);
            s.AtEgg = !w.Match.Hatched && Within(w.X[me] - w.Map.Shrine.X, w.Z[me] - w.Map.Shrine.Z, w.Config.KaijuFeed.ShrineInteractRange);
            s.AtBulb = DemoAsks.AtHand(w, me) == HandJob.PickUpBiomass;
            s.Loose = w.Actors[me].CarryAmount > 0 ? DemoHooks.LooseLoad.None : DemoHooks.Loose(w, me);
            s.OffHill = !s.NoHill && !Within(w.X[me] - hx, w.Z[me] - hz, r + (s.OffHill ? 0 : HudState.HillSlack));
            s.BesideHill = !s.NoHill && !s.OffHill && !CriticalMass.Sim.Core.Hill.Inside(w, me);   // no slack: on the rim the line said "you are on the hill" under "nobody is on the hill"
            s.OnPad = HillLead.OnPad(w, me);
            Fight(w, me, s);
            bool foe = k.State == KaijuState.Berserk || k.State == (w.Actors[me].Team == TeamId.Azure ? KaijuState.Crimson : KaijuState.Azure);
            s.KaijuNear = up && foe && Within(w.X[me] - k.X, w.Z[me] - k.Z, s.KaijuNear ? HudState.NearLetsGo : HudState.NearMetres);
        }

        /// <summary>Is he in a fight? The health and the distance let go later than they take hold, so no line flickers.</summary>
        static void Fight(World w, int me, HudState s)
        {
            Actor a = w.Actors[me];
            s.LowHealth = HurtEdge.LowState(s.LowHealth, a.MaxHp > 0 ? (float)(a.Hp / a.MaxHp) : 0f, a.Alive);
            double now = w.Match.Time;
            if (w != s.FoeIn || now < s.FoeAt || !a.Alive)   // another match, or he is out: who stood beside him there is no fight where he comes back
            {
                s.FoeIn = w;
                s.FoeBeside = false;
                s.FoeAt = double.NegativeInfinity;
                if (!a.Alive) { s.InAFight = false; return; }
            }
            double r = s.FoeBeside ? HudState.FoeGone : HudState.FoeNear;
            s.FoeBeside = false;
            for (int i = 0; i < w.ActorCount && !s.FoeBeside; i++)
                s.FoeBeside = w.Actors[i].Alive && w.Actors[i].Team != a.Team && Within(w.X[i] - w.X[me], w.Z[i] - w.Z[me], r) && MapRules.Visible(w, i, me);
            if (s.FoeBeside) s.FoeAt = now;
            s.InAFight = a.Alive && (s.LowHealth || (now >= s.FoeAt && now - s.FoeAt < HudState.FightSeconds));
        }

        static bool Within(double dx, double dz, double r) => dx * dx + dz * dz <= r * r;

        static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}
