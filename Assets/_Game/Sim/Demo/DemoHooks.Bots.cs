// Demo tools: how the computer fighters of a sandbox match carry themselves. Written for five a side: the full game's rules for waiting,
// holding and chasing were tuned at sixteen, where three bodies are a small group; here they are most of the team. Outside a sandbox
// match every hook hands back what it was given.
using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Config
{
    /// <summary>How hard the other side plays against a player (BotsDemoConfig.Play). Off: always Easy. BalancedBefore: Balanced as the
    /// first newcomers played it. BalancedSecond: the one after it, without the scout and the call to the hill. BalancedThird:
    /// the one after that, without the first life. BalancedFourth: the next one, in which enemies could circle the player without a blow.</summary>
    public enum BotMix { Off, Gentle, Balanced, Hard, BalancedBefore, BalancedSecond, BalancedThird, BalancedFourth }

    /// <summary>The settings and their numbers (DemoConfig.Bots).</summary>
    public sealed class BotsDemoConfig
    {
        /// <summary>Computer fighters step in: a short wait for company well outside the circle instead of up to ten seconds at its
        /// edge, a fight with whoever is at arm's length, and a step out to an enemy just off the circle.</summary>
        public bool StepIn = true;
        /// <summary>They wait for company between these two distances from the middle of the hill; nearer than that they go on in.</summary>
        public double WaitFrom = 10, WaitTo = 12.5;
        public double WaitSeconds = 2.5;
        /// <summary>This many together are enough to go in.</summary>
        public int WaitGroup = 2;
        /// <summary>A holder goes for an enemy this far outside the circle.</summary>
        public double StepOut = 3;
        /// <summary>On an errand, with an enemy this near: he turns and fights him instead of running on with him at his heels.</summary>
        public double TurnOnChaser = 2.6;
        /// <summary>In reach of each other they circle at this share of a full run, so that blows line up.</summary>
        public double CirclePace = 0.6;

        /// <summary>They see a fight through: with an enemy within FightOnRange a fighter does not go back to his post because he has taken a
        /// hit, nor turn his back to run while the other can reach him; and he stands at StandShare of his weapon's reach, where his
        /// own blow lands, going round his man only at Circle of a run.</summary>
        public bool FightOn = false;
        public bool FightOnEnemiesOnly = false;
        public double FightOnRange = 3, RunFrom = 2.2, StandShare = 0.8, Circle = 0.25;

        /// <summary>The enemies come back to a hill they have lost together: those on their way wait for each other just outside it, in
        /// sight, until RegroupSize of them (or all who are on their feet and coming) are there, or the first has waited RegroupSeconds.</summary>
        public bool Regroup = false;
        public int RegroupSize = 3;
        public double RegroupSeconds = 8;
        /// <summary>... and at most this many of them see to a hostile kaiju; the others come to the hill.</summary>
        public int KaijuFighters = 1;

        /// <summary>While the player's side is behind by more than this many points, the enemies neither regroup nor fight on.</summary>
        public double EaseBehind = 1000;

        /// <summary>A side, either one, that is this many points behind before the hatch leaves the bushes and the egg and comes to the hill,
        /// everybody, until it is less than half as far behind. 0 = off.</summary>
        public double CallBehind = 0;
        /// <summary>A visitor who sees him past the end of a wall walks round it, to the place nearest to him; else back towards the hill, where he
        /// loses sight of him, and so to and fro.</summary>
        public bool VisitRound = false;
        /// <summary>Away from the hill an enemy who has fought the player this long, s, leaves him for LetGoRest and does his own work. 0 = never.</summary>
        public double LetGoAfter = 0;
        public double LetGoRest = 6;
        /// <summary>... and only the time within this distance of him counts, not the way to him. 0 = all of it.</summary>
        public double LetGoNear = 0;
        /// <summary>... except this many, who go on feeding the egg.</summary>
        public int CallLeaves = 0;

        /// <summary>Against Easy enemies: this many of them, the first in the line-up, play at Normal all the same. 0 = off.</summary>
        public int SharpEnemies = 0;

        /// <summary>The number of sharper enemies follows the score instead: one more for every FollowStep points the player's side leads by,
        /// from FollowFrom on and up to FollowMost (once all of them play at Normal, one more at a time at Hard), and one fewer again once
        /// the lead has shrunk by FollowBack more than that. Only how
        /// well they play; health, damage, speed, sight and points stay as they are. 0 = off.</summary>
        public int FollowMost = 0;
        public double FollowFrom = 10, FollowStep = 20, FollowBack = 10;
        /// <summary>No change before this many seconds of the match, and at most one in FollowEvery seconds.</summary>
        public double FollowAfter = 60, FollowEvery = 15;
        /// <summary>Besides at a return, a fighter changes this far from the player and out of a fight, where nobody sees it.</summary>
        public double FollowUnseen = 25;

        /// <summary>Enemies come for the player in waves: once he has had no living enemy within VisitNear for VisitAfter seconds, the
        /// Visitors nearest ones who carry nothing go for him, from up to VisitRange away. VisitStay seconds after the first has reached
        /// him they go back to the match, and for VisitRest seconds nobody is sent. 0 = off.</summary>
        public double VisitAfter = 0;
        public double VisitNear = 8, VisitRange = 40, VisitStay = 8, VisitRest = 10;
        public int Visitors = 1;
        /// <summary>They know only what they see: where he is while one of them has a clear line to him within SightRange; after that, the
        /// place where he was seen last; and once that is SightMemory seconds old, the bushes of his side nearest to it, one after another, but never those round his base.</summary>
        public bool VisitBySight = false;
        public double SightRange = 18, SightMemory = 10;
        /// <summary>When none of them has seen him for this long after he came to life, one goes to look: at the egg, where the food goes, then
        /// at the bushes of his side. 0 = off.</summary>
        public double ScoutAfter = 0;

        /// <summary>For this many seconds of the match, or until the player has knocked out an enemy: one enemy at a time fights him, the nearest and
        /// easiest within FirstNear, or the one who strikes him; the others keep to their own work and to his friends; and no more than FirstLevel
        /// of the steps of FollowMost are taken. 0 = off.</summary>
        public double FirstLife = 0;
        public double FirstNear = 10;
        public int FirstLevel = 0;
        /// <summary>... and this many against a Farmer, whose first minute is the food and the egg, not the hill.</summary>
        public int FirstFarmer = 0;
        /// <summary>A Farmer: this many seconds of the match an enemy lets him go when he runs (FarmerRuns) and a friend comes to help (FarmerHelp).</summary>
        public double FarmerCare = 0;
        /// <summary>Seconds he has to keep away from the enemy who is after him until that one gives up. 0 = never.</summary>
        public double FarmerRuns = 0;
        /// <summary>A friend within this distance comes when an enemy is at him, u. 0 = nobody.</summary>
        public double FarmerHelp = 0;
        /// <summary>Seconds after a knock-out in which the enemies leave him alone at the place where it happened (FarmerSpareNear, u), never at the hill. 0 = off.</summary>
        public double FarmerSpare = 0;
        public double FarmerSpareNear = 12;
        /// <summary>An enemy who has the player in reach holds his blow no longer than this, s. 0 = as long as his skill says.</summary>
        public double Patience = 0;
        /// <summary>Then this share of them springs back for FeintSeconds and comes again with a blow; FeintsFirst in the player's first life.</summary>
        public double Feints = 0, FeintsFirst = 0, FeintSeconds = 0.5;
        /// <summary>An enemy at the player who is a little too far for his blow runs up to him, instead of creeping after him at the pace he circles at.</summary>
        public bool StepsUp = false;
        /// <summary>In the player's first life: after one enemy's blow at him every other one holds his for this long, s. 0 = off.</summary>
        public double SecondWaits = 0;
        /// <summary>Seconds from the beginning of a fight with the player in which a friend beside him does not leave, unless he has less than StayLife of his life. 0 = off.</summary>
        public double StayWith = 0;
        public double StayLife = 0.15;
        /// <summary>After his first knock-out the others come only this many seconds later.</summary>
        public double FirstBreath = 45;
        /// <summary>... and the limit of FirstLevel holds this much longer, s.</summary>
        public double FirstEasy = 35;
        /// <summary>With this many knock-outs he needs none of it any more: all of it ends at once.</summary>
        public int FirstEnough = 3;
        /// <summary>FirstBreath and FirstEasy in full for who needed FirstSlow seconds of the match for his first knock-out, nothing for who needed
        /// FirstQuick, in between by share.</summary>
        public double FirstQuick = 15, FirstSlow = 20;
        /// <summary>This many of his friends, the first in the line-up, start at Easy like the enemies, and go to their own level once that limit is
        /// over, each at a return or out of sight.</summary>
        public int FirstFriends = 0;
        /// <summary>The player is a Farmer: the first look at the egg after this many seconds already. 0 = as ScoutAfter.</summary>
        public double ScoutFarmer = 0;
        /// <summary>Who goes to look at a place by a guess goes all the way and waits there for SightMemory seconds.</summary>
        public bool ScoutStays = false;
        /// <summary>He comes back after a knock-out: an enemy goes to meet him MeetBack u before the hill, on the way from his base. 0 = off.</summary>
        public double MeetBack = 0;
        /// <summary>... only while the hill is theirs, and somebody can be spared.</summary>
        public bool MeetOwners = false;

        /// <summary>Before the hatch they fight for the egg: of each side, the nearest fighter with free hands goes for an enemy carrying
        /// food within HuntRange. In the last HuntLate seconds he comes from up to HuntLateRange for one who is at the egg.</summary>
        public bool EggFights = false;
        public double HuntRange = 12, HuntLate = 90, HuntLateRange = 30;

        /// <summary>Computer Builders and Miners change the ground: a Builder of the side on the hill walls off the way the enemies come,
        /// for WallCrowd of them within WallRange of the middle; a Miner on the run, or behind an enemy
        /// carrier, digs away the ground between them every DigEvery seconds. By the same rules as a player's press.</summary>
        public bool GroundWork = false;
        public int WallCrowd = 1;
        public double WallRange = 18, DigRange = 6, DigEvery = 6;

        /// <summary>The settings to choose from. In all of them the enemies play better when the player's side leads and ease off when it falls
        /// behind, and both sides fight for the egg. In Gentle, Balanced and Hard they also come back to a lost hill together, look for a player
        /// who has been alone, and nobody turns his back on an enemy beside him; the side that falls behind, his own too, comes to the hill with
        /// everybody, and one enemy looks for a player nobody has seen. In all but Hard the player's first life is an easier one (FirstLife).
        /// BalancedBefore, BalancedSecond, BalancedThird and BalancedFourth: see BotMix.</summary>
        public void Play(BotMix mix)
        {
            BotMix old = mix == BotMix.BalancedBefore || mix == BotMix.BalancedSecond || mix == BotMix.BalancedThird || mix == BotMix.BalancedFourth ? BotMix.Balanced : mix;
            FollowMost = old == BotMix.Off ? 0 : old == BotMix.Gentle ? 3 : 5;
            FollowFrom = old == BotMix.Gentle ? 0 : old == BotMix.Balanced ? -20 : 10;
            FollowStep = old == BotMix.Gentle ? 10 : old == BotMix.Balanced ? 5 : 20;
            FollowBack = old == BotMix.Off ? 10 : 6;
            FollowEvery = old == BotMix.Balanced || old == BotMix.Hard ? 8 : 15;
            EggFights = old != BotMix.Off;

            bool present = old != BotMix.Off && mix != BotMix.BalancedBefore;
            var usual = new BotsDemoConfig();
            FightOn = Regroup = VisitBySight = present;
            FightOnEnemiesOnly = mix == BotMix.Hard;
            EaseBehind = present && mix != BotMix.Hard ? 0 : usual.EaseBehind;
            VisitAfter = present ? 5 : 0;
            VisitStay = present && mix != BotMix.Hard ? 6 : usual.VisitStay;
            VisitRest = present && mix != BotMix.Hard ? 4 : usual.VisitRest;
            bool awake = present && mix != BotMix.BalancedSecond;
            ScoutAfter = awake ? 8 : 0;
            CallBehind = awake ? 15 : 0;
            VisitRound = awake;
            LetGoAfter = awake ? 12 : 0;
            bool young = awake && mix != BotMix.BalancedThird && mix != BotMix.Hard;
            LetGoNear = young ? 8 : 0;
            ScoutFarmer = young ? 2 : 0;
            ScoutStays = MeetOwners = young;
            MeetBack = young ? 15 : 0;
            FirstLife = young ? 60 : 0;
            FirstFriends = young && old == BotMix.Balanced ? 4 : 0;
            FirstFarmer = young && old == BotMix.Balanced ? 3 : 0;
            FarmerCare = young ? 150 : 0;
            FarmerRuns = young ? 1.5 : 0;
            FarmerHelp = young ? 35 : 0;
            FarmerSpare = young ? 70 : 0;
            bool real = mix == BotMix.Balanced;
            Patience = real ? 0.7 : 0;
            Feints = real ? 0.3 : 0;
            FeintsFirst = real ? 1 : 0;
            StayWith = real ? 4 : 0;
            StepsUp = real;
            SecondWaits = real ? 1 : 0;
            FollowAfter = awake && mix != BotMix.Gentle ? 0 : usual.FollowAfter;
            if (mix == BotMix.Hard)
            {
                FollowMost = 10;
                FollowFrom = -20;
                FollowStep = 5;
            }
            if (!present || old != BotMix.Balanced) return;
            VisitAfter = 4;
            VisitRest = 3;
            FollowMost = 10;
            FollowFrom = awake ? -12.5 : 10;
            FollowStep = awake ? 2 : 2.5;
            FollowBack = awake ? 4 : 6;
            FollowEvery = awake ? 3 : 5;
        }

        public BotsDemoConfig Clone() => (BotsDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    /// <summary>What the following mix remembers.</summary>
    public sealed class BotsDemoState
    {
        /// <summary>How many of the enemies should play at Normal now, and World.Tick of the last change of that number.</summary>
        public int Level, LevelTick;
        /// <summary>Per fighter: 1 = it plays at Normal, 2 = at Hard.</summary>
        public byte[] Sharp = new byte[0];
        /// <summary>Steps since an enemy was near the player; the steps the wave still runs once it has met him; the steps of rest left.</summary>
        public int Alone, Stay, Rest;
        /// <summary>Where the enemies saw the player last, World.Tick of that (NeverTick = not since he came to life; then nobody is sent), and the bush they look at next.</summary>
        public double SeenX, SeenZ;
        public int SeenTick, LookAt;
        /// <summary>Steps since he came to life without one of them having seen him.</summary>
        public int Unseen;
        /// <summary>First life: he has had his first knock-out; the enemy who is with him (-1 nobody); the one who struck him last and when; events read so far.</summary>
        public bool FirstDone;
        /// <summary>Per friend: he already plays at his own level.</summary>
        public bool[] Awake = new bool[0];
        public int One = -1, Struck = -1, StruckTick, EventsRead, DoneTick, KnockOuts;
        /// <summary>He has been knocked out and is on his way back; nobody has met him yet.</summary>
        public bool Back;
        /// <summary>SeenX, SeenZ is a guess, and nobody has been there yet.</summary>
        public bool Guess;
        /// <summary>Where and when he was knocked out last (NeverTick = not yet), and whether he is down now.</summary>
        public double DownX, DownZ;
        public int DownTick = World.NeverTick;
        public bool Down;
        /// <summary>A Farmer who runs: steps he has kept away from the one who is after him, and how far that one was a step ago.</summary>
        public int Runs;
        public double RunWay;
        /// <summary>Per enemy: steps beside the player without a blow, steps he still springs back, and whether he has and owes a blow.</summary>
        public int[] Beside = new int[0], StepBack = new int[0];
        public bool[] Feinted = new bool[0];
        /// <summary>An enemy is at the player, away from the hill: since when, and when last (NeverTick = not yet).</summary>
        public int FoeSince, FoeLast = World.NeverTick;
        /// <summary>Per fighter: World.Tick of a computer Miner's last dig.</summary>
        public int[] DigTick = new int[0];
        /// <summary>Per fighter: steps he has fought the player away from the hill; below 0 the steps he still leaves him alone.</summary>
        public int[] Chase = new int[0];
        /// <summary>Per side: it is behind and everybody is called to the hill.</summary>
        public bool[] Called = new bool[2];
        /// <summary>A wave is on its way or with him.</summary>
        public bool Wave;

        public void Init(World w)
        {
            Sharp = new byte[w.Actors.Length];
            DigTick = new int[w.Actors.Length];
            Chase = new int[w.Actors.Length];
            Awake = new bool[w.Actors.Length];
            Beside = new int[w.Actors.Length];
            StepBack = new int[w.Actors.Length];
            Feinted = new bool[w.Actors.Length];
        }

        public void Reset()
        {
            Level = LevelTick = Alone = Stay = Rest = LookAt = 0;
            SeenX = SeenZ = 0;
            SeenTick = World.NeverTick;
            Unseen = StruckTick = EventsRead = DoneTick = KnockOuts = 0;
            One = Struck = -1;
            DownX = DownZ = RunWay = 0;
            FoeSince = 0;
            FoeLast = World.NeverTick;
            Array.Clear(Beside, 0, Beside.Length);
            Array.Clear(StepBack, 0, StepBack.Length);
            Array.Clear(Feinted, 0, Feinted.Length);
            DownTick = World.NeverTick;
            Down = false;
            Runs = 0;
            FirstDone = Back = Guess = false;
            Called[0] = Called[1] = false;
            Wave = false;
            Array.Clear(Sharp, 0, Sharp.Length);
            Array.Clear(Chase, 0, Chase.Length);
            Array.Clear(Awake, 0, Awake.Length);
            for (int i = 0; i < DigTick.Length; i++) DigTick[i] = World.NeverTick;
        }
    }

    public static partial class DemoHooks
    {
        static bool StepsIn(World w) => w.Demo != null && Cfg(w).Bots.StepIn;

        /// <summary>TeamBrain: how near the hill a bot walks before it waits for company.</summary>
        internal static double WaitRadius(World w, double normal) => StepsIn(w) ? Cfg(w).Bots.WaitTo : normal;

        /// <summary>TeamBrain: how long it waits.</summary>
        internal static double WaitSeconds(World w, double normal) => StepsIn(w) ? Cfg(w).Bots.WaitSeconds : normal;

        /// <summary>TeamBrain: how many go in together.</summary>
        internal static int WaitGroup(World w, int normal) => StepsIn(w) ? Cfg(w).Bots.WaitGroup : normal;

        /// <summary>TeamBrain: a bot already this near walks on in: at the edge of the circle there is nothing to wait for.</summary>
        internal static bool TooNearToWait(World w, double d2) => StepsIn(w) && d2 < Cfg(w).Bots.WaitFrom * Cfg(w).Bots.WaitFrom;

        /// <summary>BotFsm: how much a bot on hill duty wants to fight the enemy it has picked. At arm's length, or for a holder just off
        /// the circle, more than it wants to go on holding (hold), whatever his health, down to where he runs: holding used to win for
        /// anybody who had taken a hit, and the two stood side by side.</summary>
        internal static double HillFight(World w, int id, int enemy, double enemyD2, bool holding, double fight, double hold)
        {
            if (!StepsIn(w) || fight > hold) return fight;
            if (enemyD2 <= BotFsm.UrgentRange * BotFsm.UrgentRange) return hold + 0.01;
            if (!holding) return fight;
            double dx = w.X[enemy] - w.Map.Hill.X, dz = w.Z[enemy] - w.Map.Hill.Z, r = w.Map.Hill.R + Cfg(w).Bots.StepOut;
            return dx * dx + dz * dz <= r * r ? hold + 0.01 : fight;
        }

        /// <summary>BotFsm: the same for one who gathers, carries or walks with a carrier (going = how much he wants to go on).</summary>
        internal static double ErrandFight(World w, double enemyD2, double fight, double going) =>
            StepsIn(w) && fight <= going && enemyD2 <= Cfg(w).Bots.TurnOnChaser * Cfg(w).Bots.TurnOnChaser ? going + 0.01 : fight;

        /// <summary>BotFsm: this bot is one of those who go for the player now. Not at his own base, and not while he cannot be hurt.</summary>
        public static bool VisitsPlayer(World w, int id)
        {
            if (w.Demo == null) return false;
            BotsDemoConfig k = Cfg(w).Bots;
            if (!(k.VisitAfter > 0) || !w.Demo.Bots.Wave) return false;
            Actor p = w.Actors[0];
            if (!p.Alive || p.SpawnProtect > 0 || !CanVisit(w, id)) return false;
            if (AtHome(w) || LeavesHim(w, id)) return false;
            double mine = VisitWay(w, id);
            if (mine > k.VisitRange) return false;
            int before = 0;
            for (int j = 0; j < w.ActorCount; j++)
            {
                if (j == id || !CanVisit(w, j)) continue;
                double way = VisitWay(w, j);
                if ((way < mine || (way == mine && j < id)) && ++before >= k.Visitors) return false;
            }
            return true;
        }

        static bool AtHome(World w)
        {
            PadDef pad = w.Map.Pads[(int)w.Actors[0].Team];
            double x = w.X[0] - pad.X, z = w.Z[0] - pad.Z, safe = pad.R + 6;
            return x * x + z * z < safe * safe;
        }

        /// <summary>BeginStep: what the enemies see of the player.</summary>
        static void SightStep(World w)
        {
            BotsDemoConfig k = Cfg(w).Bots;
            if (!k.VisitBySight) return;
            BotsDemoState s = w.Demo.Bots;
            if (!w.Actors[0].Alive)
            {
                s.SeenTick = World.NeverTick;
                s.LookAt = s.Unseen = 0;
                s.Back = k.MeetBack > 0;
                s.Guess = false;
                return;
            }
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (!a.Alive || a.Team == w.Actors[0].Team || Benched(w, i)) continue;
                double dx = w.X[i] - w.X[0], dz = w.Z[i] - w.Z[0];
                if (dx * dx + dz * dz > k.SightRange * k.SightRange || !SegmentClear.Clear(w.Map, w.X[i], w.Z[i], w.X[0], w.Z[0])) continue;
                s.SeenX = w.X[0];
                s.SeenZ = w.Z[0];
                s.SeenTick = w.Tick;
                s.LookAt = 0;
                s.Back = s.Guess = false;
                return;
            }
            if (s.Back && s.SeenTick == World.NeverTick && (!k.MeetOwners || w.Match.HillState == (w.Actors[0].Team == TeamId.Azure ? HillState.Crimson : HillState.Azure)))
            {
                PadDef pad = w.Map.Pads[(int)w.Actors[0].Team];   // not seen: where everybody comes along who comes back
                double bx = pad.X - w.Map.Hill.X, bz = pad.Z - w.Map.Hill.Z, b = Math.Sqrt(bx * bx + bz * bz);
                s.SeenX = w.Map.Hill.X + bx / b * k.MeetBack;
                s.SeenZ = w.Map.Hill.Z + bz / b * k.MeetBack;
                s.SeenTick = w.Tick - 1;
                s.Guess = k.ScoutStays;
            }
            double scout = k.ScoutFarmer > 0 && w.Actors[0].Cls == ClassId.Farmer ? k.ScoutFarmer : k.ScoutAfter;
            if (s.SeenTick == World.NeverTick && k.ScoutAfter > 0 && ++s.Unseen >= scout * w.Config.SimHz)
            {
                s.SeenX = w.Map.Shrine.X;   // not seen: a guess
                s.SeenZ = w.Map.Shrine.Z;
                s.SeenTick = w.Tick - 1;
                s.Guess = k.ScoutStays;
            }
            if (s.SeenTick == World.NeverTick || (!s.Guess && w.Tick - s.SeenTick <= k.SightMemory * w.Config.SimHz)) return;
            LooksFor(w, out double x, out double z, out _);
            for (int i = 0; i < w.ActorCount; i++)   // one of them stands there and sees nobody: the next place
            {
                if (!w.Actors[i].Alive || w.Actors[i].Team == w.Actors[0].Team || Benched(w, i)) continue;
                double dx = w.X[i] - x, dz = w.Z[i] - z;
                if (dx * dx + dz * dz > 9) continue;
                if (s.Guess)   // he waits there; for a Farmer he goes on at once, towards the bush he brings his food from (never after a knock-out)
                {
                    s.Guess = false;
                    s.SeenTick = w.Tick - 1 - (k.ScoutFarmer > 0 && !s.Back && w.Actors[0].Cls == ClassId.Farmer ? (int)(k.SightMemory * w.Config.SimHz) : 0);
                    return;
                }
                s.LookAt++;
                return;
            }
        }

        /// <summary>Where the enemies think the player is, and the walking field that leads there.</summary>
        static void LooksFor(World w, out double x, out double z, out int field)
        {
            x = w.X[0];
            z = w.Z[0];
            field = BotFields.FieldHill;
            BotsDemoConfig k = Cfg(w).Bots;
            if (!k.VisitBySight) return;
            BotsDemoState s = w.Demo.Bots;
            x = s.SeenX;
            z = s.SeenZ;
            bool old = !s.Guess && w.Tick - s.SeenTick > k.SightMemory * w.Config.SimHz;
            int[] fieldOf = BotBrain.GetBotsState(w).Fields.FieldOfNode;
            int node = -1, skip = s.LookAt;
            double after = -1;
            PadDef home = w.Map.Pads[(int)w.Actors[0].Team], away = w.Map.Pads[1 - (int)w.Actors[0].Team];
            int bushes = 0;
            for (int i = 0; i < w.Nodes.Length; i++) if (OnHisSide(w, i, home, away)) bushes++;
            if (bushes > 0) skip %= bushes;
            for (int turn = 0; turn <= skip; turn++)   // the bush that is turn-th nearest to where he was seen
            {
                double best = double.PositiveInfinity;
                int pick = -1;
                for (int i = 0; i < w.Nodes.Length; i++)
                {
                    if (!OnHisSide(w, i, home, away)) continue;
                    double dx = w.Nodes[i].X - s.SeenX, dz = w.Nodes[i].Z - s.SeenZ, d = dx * dx + dz * dz + i * 1e-6;
                    if (d > after && d < best) { best = d; pick = i; }
                }
                if (pick < 0) break;
                node = pick;
                after = best;
            }
            double hx = s.SeenX - w.Map.Hill.X, hz = s.SeenZ - w.Map.Hill.Z, sx = s.SeenX - w.Map.Shrine.X, sz = s.SeenZ - w.Map.Shrine.Z;
            double hill = hx * hx + hz * hz, egg = sx * sx + sz * sz, bush = double.PositiveInfinity;
            if (node >= 0)
            {
                double bx = w.Nodes[node].X - s.SeenX, bz = w.Nodes[node].Z - s.SeenZ;
                bush = bx * bx + bz * bz;
            }
            if (old && node >= 0)
            {
                x = w.Nodes[node].X;
                z = w.Nodes[node].Z;
                field = fieldOf[node];
            }
            else field = egg < hill && egg < bush ? BotFields.FieldShrine : bush < hill ? fieldOf[node] : BotFields.FieldHill;
        }

        /// <summary>The enemies look for nobody within this distance of his pad.</summary>
        const double BaseRound = 20;

        static bool OnHisSide(World w, int node, PadDef home, PadDef away)
        {
            ResourceNode r = w.Nodes[node];
            if (r.Kind != NodeKind.Biomass) return false;
            double ax = r.X - home.X, az = r.Z - home.Z, bx = r.X - away.X, bz = r.Z - away.Z;
            double d = ax * ax + az * az;
            return d < bx * bx + bz * bz && d > BaseRound * BaseRound;
        }

        /// <summary>BotSteer: this fighter is after the player and nobody on his side sees him: the place to look.</summary>
        public static bool LooksForPlayer(World w, int id, out double x, out double z, out int field)
        {
            x = z = 0;
            field = BotFields.FieldHill;
            if (w.Demo == null || !Cfg(w).Bots.VisitBySight || w.Actors[id].Team == w.Actors[0].Team || w.Demo.Bots.SeenTick == w.Tick || !VisitsPlayer(w, id)) return false;
            LooksFor(w, out x, out z, out field);
            return true;
        }

        /// <summary>BotSteer: he sees the player, and the straight way is blocked: the field to walk along.</summary>
        internal static int WayRound(World w, int id, int normal)
        {
            if (w.Demo == null || !Cfg(w).Bots.VisitRound || !Cfg(w).Bots.VisitBySight || w.Actors[id].Team == w.Actors[0].Team || !VisitsPlayer(w, id)) return normal;
            LooksFor(w, out _, out _, out int field);
            return field;
        }

        /// <summary>TeamBrain: the hill is lost and this side comes back together.</summary>
        internal static bool Regroups(World w, int team, int own, int other) =>
            WaitsFromTheRing(w, team) && other > own;

        /// <summary>TeamBrain: somebody's patience runs from his arrival outside the hill, not from his return.</summary>
        internal static bool WaitsFromTheRing(World w, int team) => w.Demo != null && Cfg(w).Bots.Regroup && team != (int)w.Actors[0].Team && !Eased(w);

        static bool Eased(World w) => PlayersLead(w) < -Cfg(w).Bots.EaseBehind;

        internal static int KaijuFighters(World w, int team, int normal) => WaitsFromTheRing(w, team) ? Math.Min(normal, Cfg(w).Bots.KaijuFighters) : normal;

        /// <summary>TeamBrain: how long they wait, and for how many (need).</summary>
        internal static double RegroupWait(World w, int team, double normal, ref int need)
        {
            if (!WaitsFromTheRing(w, team)) return normal;
            BotsState st = BotBrain.GetBotsState(w);
            int coming = 0;
            for (int i = 0; i < w.ActorCount; i++)
                if (w.Actors[i].Alive && (int)w.Actors[i].Team == team && !Benched(w, i) && (st.Rally[i] != TeamBrain.RallyNone || w.Actors[i].AiState == AiState.ToHill)) coming++;
            need = Math.Min(Cfg(w).Bots.RegroupSize, Math.Max(2, coming));
            return Cfg(w).Bots.RegroupSeconds;
        }

        /// <summary>BeginStep: when a wave starts, and when it is over.</summary>
        static void WaveStep(World w)
        {
            BotsDemoConfig k = Cfg(w).Bots;
            if (!(k.VisitAfter > 0)) return;
            BotsDemoState s = w.Demo.Bots;
            double hz = w.Config.SimHz;
            if (!w.Actors[0].Alive || AtHome(w))
            {
                s.Alone = s.Stay = 0;
                s.Wave = false;
                return;
            }
            bool near = false;
            for (int i = 0; i < w.ActorCount && !near; i++)
            {
                if (!w.Actors[i].Alive || w.Actors[i].Team == w.Actors[0].Team || Benched(w, i)) continue;
                double dx = w.X[i] - w.X[0], dz = w.Z[i] - w.Z[0];
                near = dx * dx + dz * dz <= k.VisitNear * k.VisitNear;
            }
            s.Alone = near ? 0 : s.Alone + 1;
            if (s.Rest > 0) s.Rest--;
            if (!s.Wave)
            {
                if (((s.Rest == 0 && s.Alone >= k.VisitAfter * hz) || (s.Back && s.Guess)) && (!k.VisitBySight || s.SeenTick != World.NeverTick))
                {
                    s.Wave = true;
                    s.Stay = 0;
                }
                return;
            }
            if (near || s.Stay > 0) s.Stay++;
            if (s.Stay < k.VisitStay * hz) return;
            s.Wave = false;
            s.Rest = (int)(k.VisitRest * hz);
        }

        static void LetGoStep(World w)
        {
            BotsDemoConfig k = Cfg(w).Bots;
            if (!(k.LetGoAfter > 0)) return;
            int[] chase = w.Demo.Bots.Chase;
            BotsState st = BotBrain.GetBotsState(w);
            for (int i = 1; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (a.Team == w.Actors[0].Team) continue;
                if (!a.Alive) chase[i] = 0;
                else if (chase[i] < 0) chase[i]++;
                else if (a.AiState == AiState.Fight && st.Target[i] == 0 && !ByTheHill(w) && (k.LetGoNear <= 0 || Way(w, i) <= k.LetGoNear))
                {
                    if (++chase[i] >= k.LetGoAfter * w.Config.SimHz) chase[i] = -(int)(k.LetGoRest * w.Config.SimHz);
                }
                else if (chase[i] > 0) chase[i]--;
            }
        }

        static bool ByTheHill(World w)
        {
            double dx = w.X[0] - w.Map.Hill.X, dz = w.Z[0] - w.Map.Hill.Z, r = w.Map.Hill.R + 3;
            return dx * dx + dz * dz <= r * r;
        }

        /// <summary>BotFsm: this enemy has chased the player long enough and leaves him alone for now; never round the hill.</summary>
        public static bool LetsGo(World w, int id) => w.Demo != null && Cfg(w).Bots.LetGoAfter > 0 && w.Demo.Bots.Chase[id] < 0 && !ByTheHill(w);

        static bool CanVisit(World w, int id)
        {
            Actor a = w.Actors[id];
            return a.Alive && a.Team != w.Actors[0].Team && !Benched(w, id) && a.CarryAmount == 0 && a.Cls != ClassId.Healer && !LetsGo(w, id);
        }

        /// <summary>How far he is; one who is already on his way counts as 6 u nearer, or two would swap the job at every step.</summary>
        static double VisitWay(World w, int id)
        {
            LooksFor(w, out double px, out double pz, out _);
            double dx = w.X[id] - px, dz = w.Z[id] - pz, d = Math.Sqrt(dx * dx + dz * dz);
            return w.Actors[id].AiState == AiState.Fight && BotBrain.GetBotsState(w).Target[id] == 0 ? d - 6 : d;
        }

        static double PlayersLead(World w) =>
            w.Actors[0].Team == TeamId.Azure ? w.Match.HillSeconds.Azure - w.Match.HillSeconds.Crimson : w.Match.HillSeconds.Crimson - w.Match.HillSeconds.Azure;

        /// <summary>BotDirector, TeamBrain: nobody of this side feeds, mines or builds elsewhere now.</summary>
        internal static bool AllToHill(World w, TeamId team) => w.Demo != null && Cfg(w).Bots.CallBehind > 0 && w.Demo.Bots.Called[(int)team];

        static void CallStep(World w)
        {
            double k = Cfg(w).Bots.CallBehind;
            if (k <= 0) return;
            double lead = PlayersLead(w);
            for (int t = 0; t < 2; t++)
            {
                double behind = t == (int)w.Actors[0].Team ? -lead : lead;
                w.Demo.Bots.Called[t] = !w.Match.Hatched && behind >= (w.Demo.Bots.Called[t] ? k / 2 : k);
            }
        }

        /// <summary>BeginStep: the mix follows the score, one fighter at a time and where the player cannot see it.</summary>
        static void BotsStep(World w)
        {
            BotsDemoConfig k = Cfg(w).Bots;
            if (k.FollowMost <= 0) return;
            BotsDemoState s = w.Demo.Bots;
            if (w.Match.Time < k.FollowAfter) return;
            double lead = PlayersLead(w);
            if (w.Tick - s.LevelTick >= k.FollowEvery * w.Config.SimHz)
            {
                int step = s.Level < k.FollowMost && lead >= k.FollowFrom + k.FollowStep * s.Level ? 1
                    : s.Level > 0 && lead < k.FollowFrom + k.FollowStep * (s.Level - 1) - k.FollowBack ? -1 : 0;
                if (step != 0)
                {
                    s.Level += step;
                    s.LevelTick = w.Tick;
                }
            }
            int sharp = 0, level = FirstEasy(w) ? Math.Min(w.Actors[0].Cls == ClassId.Farmer ? k.FirstFarmer : k.FirstLevel, s.Level) : s.Level;   // in his first life it counts on, and waits
            for (int i = 0; i < w.ActorCount; i++) sharp += s.Sharp[i];
            if (sharp == level) return;
            int step1 = sharp < level ? 1 : -1, from = step1 > 0 ? 2 : 0;   // up: the weakest first; down: the strongest first
            for (int i = 0; i < w.ActorCount; i++)
                if (w.Actors[i].Team != w.Actors[0].Team && !Benched(w, i)) from = step1 > 0 ? Math.Min(from, s.Sharp[i]) : Math.Max(from, s.Sharp[i]);
            if (from + step1 < 0 || from + step1 > 2) return;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (a.Team == w.Actors[0].Team || s.Sharp[i] != from || Benched(w, i) || !Unseen(w, i, k.FollowUnseen)) continue;
                s.Sharp[i] = (byte)(from + step1);
                return;
            }
        }

        /// <summary>Down, or far from the player and not in a fight.</summary>
        static bool Unseen(World w, int i, double far)
        {
            Actor a = w.Actors[i];
            if (!a.Alive) return true;
            double dx = w.X[i] - w.X[0], dz = w.Z[i] - w.Z[0];
            return a.AiState != AiState.Fight && dx * dx + dz * dz > far * far;
        }

        /// <summary>BotFsm: the enemy carrier this bot goes for.</summary>
        internal static bool HuntsCarrier(World w, int id, out int carrier)
        {
            carrier = -1;
            if (w.Demo == null || !Cfg(w).Bots.EggFights || w.Match.Hatched || !CanHunt(w, id)) return false;
            BotsDemoConfig k = Cfg(w).Bots;
            bool late = w.Match.Time >= w.Config.HatchSeconds - k.HuntLate;
            double best = double.PositiveInfinity;
            for (int j = 0; j < w.ActorCount; j++)
            {
                Actor c = w.Actors[j];
                if (!c.Alive || c.Team == w.Actors[id].Team || c.CarryAmount <= 0 || c.SpawnProtect > 0 || Benched(w, j) || (j == 0 && LeavesHim(w, id))) continue;
                double sx = w.X[j] - w.Map.Shrine.X, sz = w.Z[j] - w.Map.Shrine.Z, mine = HuntWay(w, id, j);
                bool atEgg = sx * sx + sz * sz <= k.HuntRange * k.HuntRange;
                if (mine >= best || mine > (late && atEgg ? k.HuntLateRange : k.HuntRange)) continue;
                bool nearest = true;
                for (int i = 0; i < w.ActorCount && nearest; i++)
                {
                    if (i == id || w.Actors[i].Team != w.Actors[id].Team || !CanHunt(w, i)) continue;
                    double his = HuntWay(w, i, j);
                    nearest = his > mine || (his == mine && i > id);
                }
                if (!nearest) continue;
                best = mine;
                carrier = j;
            }
            return carrier >= 0;
        }

        static bool CanHunt(World w, int i)
        {
            Actor a = w.Actors[i];
            return a.Alive && !a.IsHuman && a.CarryAmount == 0 && a.Cls != ClassId.Healer && a.AiState != AiState.Retreat && !Benched(w, i);
        }

        static double HuntWay(World w, int i, int j)
        {
            double dx = w.X[i] - w.X[j], dz = w.Z[i] - w.Z[j], d = Math.Sqrt(dx * dx + dz * dz);
            return w.Actors[i].AiState == AiState.Fight && BotBrain.GetBotsState(w).Target[i] == j ? d - 4 : d;
        }

        static bool Ground(World w) => w.Demo != null && Cfg(w).Bots.GroundWork;

        /// <summary>BotBuild: how many enemies on their way are worth a wall, and how near they are.</summary>
        internal static double WallCrowd(World w, double normal) => Ground(w) ? Cfg(w).Bots.WallCrowd : normal;
        internal static double WallRange(World w, double normal) => Ground(w) ? Cfg(w).Bots.WallRange : normal;

        /// <summary>BeginStep: computer Miners dig where it holds somebody up.</summary>
        static void DigStep(World w)
        {
            if (!Ground(w)) return;
            BotsDemoConfig k = Cfg(w).Bots;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (a.Cls != ClassId.Miner || !a.Alive || a.IsHuman || a.StandUp > 0 || a.AirLen > 0 || Benched(w, i)) continue;
                if (w.Tick - w.Demo.Bots.DigTick[i] < k.DigEvery * w.Config.SimHz || Terraform.WaitTicks(w, a.Team) > 0) continue;
                int chasers = 0, near = -1;
                double best = k.DigRange * k.DigRange;
                for (int j = 0; j < w.ActorCount; j++)
                {
                    Actor b = w.Actors[j];
                    if (!b.Alive || b.Team == a.Team || Benched(w, j)) continue;
                    double dx = w.X[j] - w.X[i], dz = w.Z[j] - w.Z[i], d2 = dx * dx + dz * dz;
                    if (d2 > k.DigRange * k.DigRange) continue;
                    chasers++;
                    if (b.CarryAmount > 0) d2 *= 0.25;
                    if (d2 < best) { best = d2; near = j; }
                }
                if (near < 0) continue;
                bool running = a.AiState == AiState.Retreat || ((a.AiState == AiState.Deliver || a.AiState == AiState.Gather) && chasers >= 2);
                if (!running && w.Actors[near].CarryAmount == 0) continue;
                double ex = w.X[near] - w.X[i], ez = w.Z[near] - w.Z[i], d = Math.Sqrt(ex * ex + ez * ez);
                if (d < 1.8) continue;
                double x = w.X[i] + ex / d * 1.3, z = w.Z[i] + ez / d * 1.3;
                int cx = JsMath.FloorToInt(x), cz = JsMath.FloorToInt(z);
                if (!MapGrid.InBounds(w.Map, cx, cz) || Terraform.DigRefusal(w, cx, cz) != 0) continue;
                if (Terraform.MinerDig(w, i, x, z) == Terraform.Dug) w.Demo.Bots.DigTick[i] = w.Tick;
            }
        }

        static bool SeesItThrough(World w, Actor a) => w.Demo != null && Cfg(w).Bots.FightOn && (a.Team == w.Actors[0].Team ? !Cfg(w).Bots.FightOnEnemiesOnly : !Eased(w));

        /// <summary>BotFsm: this fighter goes on fighting the enemy he has beside him.</summary>
        public static bool FightsOn(World w, int id, double enemyD2, bool fighting)
        {
            Actor a = w.Actors[id];
            if (!SeesItThrough(w, a)) return false;
            BotsDemoConfig k = Cfg(w).Bots;
            if (a.Cls == ClassId.Healer || a.CarryAmount > 0) return false;
            double r = a.Hp < BotFsm.LowHp(w.Config) * a.MaxHp ? k.RunFrom : k.FightOnRange;
            return enemyD2 <= r * r;
        }

        /// <summary>BotSteer: how far from his man he stands (want), and how fast he goes round him, as a share of a run.</summary>
        internal static double Footing(World w, int id, double range, ref double want)
        {
            if (!SeesItThrough(w, w.Actors[id]) || w.Actors[id].Cls == ClassId.Healer) return 0.6;
            want = Cfg(w).Bots.StandShare * range;
            return Cfg(w).Bots.Circle;
        }

        /// <summary>BotSkill: a few sharper fighters among Easy enemies.</summary>
        internal static BotDifficulty EnemySkill(World w, int id, BotDifficulty d)
        {
            if (d != BotDifficulty.Easy || w.Demo == null) return d;
            if (Cfg(w).Bots.FollowMost > 0) return w.Demo.Bots.Sharp[id] == 2 ? BotDifficulty.Hard : w.Demo.Bots.Sharp[id] == 1 ? BotDifficulty.Normal : d;
            if (Cfg(w).Bots.SharpEnemies <= 0) return d;
            int first = w.Opts.HumanTeam == TeamId.Azure ? w.ActorCount / 2 : 0;
            return id - first < Cfg(w).Bots.SharpEnemies ? BotDifficulty.Normal : d;
        }

        /// <summary>BotSteer: the step of a fighter who has his enemy in reach, as a share of a full run.</summary>
        internal static double CirclePace(World w, bool inReach) => inReach && StepsIn(w) ? Cfg(w).Bots.CirclePace : 1.0;
    }
}
