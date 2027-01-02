// Demo tools: what the goal line of a player's sandbox match says next, until the egg has hatched. It reads the match and never
// writes it, so it is not part of the match's state or fingerprint; it lives beside the rules so that the no-Unity tests can play it.
using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Core
{
    /// <summary>The one thing worth telling the player now. None = the ordinary goal line about the hill.</summary>
    public enum GuideStep
    {
        None,
        /// <summary>The first three seconds: only his fighter, the score and the clock.</summary>
        Quiet,
        /// <summary>Which class he is, and for which team.</summary>
        Who,

        // the first job of each class
        Crown, Ring, Scores,
        Bush,
        Bridge, Dig, PutBack,
        ThrowTnt, LandTnt,
        /// <summary>It went off and made no hole: he has to throw another one.</summary>
        ThrowAgain, Crater,
        Wall, Stack, Walls,
        Friends, Heal, KeepUp,

        /// <summary>A Builder who has built runs into a wall his blows break, and no enemy is near. Said once, with the first jobs or without.</summary>
        BreakOwn,

        // for everybody
        /// <summary>Only for who stands beside one, has been on the hill, and would make a ramp of it from where he stands. Never the first thing.</summary>
        Pillar,
        Follow, Stand, HillWins, EggNews, Gather, Throw, Feed,
        /// <summary>Who the kaiju chose.</summary>
        Hatch,
    }

    /// <summary>What the player has done himself in the matches of this sitting. A step he has done in two of them is passed over;
    /// who he is never is, because the next player may hold the controller.</summary>
    public sealed class GuideMemory
    {
        public const int Enough = 2;
        readonly int[] _matches = new int[(int)GuideStep.Hatch + 1];
        public bool Knows(GuideStep s) => _matches[(int)s] >= Enough;
        public void Did(GuideStep s) => _matches[(int)s]++;
        public void Forget() => Array.Clear(_matches, 0, _matches.Length);
    }

    /// <summary>
    /// The guide of one match, from its first second until the kaiju has chosen: quiet, who you are, one job of your class, then
    /// what everybody does. Nothing locks: a step that is done goes at once, whenever the player did it, and one that has waited
    /// long enough goes too. All times are match time, so a frozen match waits; while he is knocked out the wait stands still.
    /// </summary>
    public sealed class GuidedMatch
    {
        public const double QuietFor = 3, WhoFor = 3;
        /// <summary>How long a line that only tells him something stays.</summary>
        public const double ReadFor = 4;
        /// <summary>A walk to a job gives up after this; a job on the spot after that.</summary>
        public const double WalkWait = 40, HandWait = 20;
        /// <summary>A line of everybody's gives up this long after it came up.</summary>
        public const double StandWait = 40, GatherWait = 45;
        /// <summary>Without the first jobs: for this long there is one thing to do, for every class, and it is the one that wins: the hill.</summary>
        public const double OneThingFor = 30;
        /// <summary>Then the goal of his own class has the line for this long, before the bulbs that everybody is told about: a Healer heard of bulbs first.</summary>
        public const double OwnFor = 30;
        /// <summary>The pillar is worth a line this near to it, and for so long in a match.</summary>
        public const double PillarNear = 4.5, PillarFor = 8;
        /// <summary>A Miner is told of the cracked walls at the first one he comes this near to, for so long in a match, and not when he has long passed them.</summary>
        public const double WallNear = 5, WallSlack = 2, WallFor = 8;
        /// <summary>A Warrior has felt the ring after this; this much scoring counts as having understood the hill.</summary>
        public const double RingDone = 5, StandDone = 10;
        /// <summary>A friend with less than this share of his health is hurt.</summary>
        public const double Hurt = 0.8;
        /// <summary>"The egg hatches in 10".</summary>
        public const double EggWarning = 10;
        /// <summary>How long the hatch line stays.</summary>
        public const double HatchShown = 20;

        public GuideStep Step { get; private set; }

        /// <summary>Goes up by one when the player should be told that the egg hatches in EggWarning seconds.</summary>
        public int Warnings { get; private set; }

        /// <summary>Goes up by one when he has finished the first job of his class.</summary>
        public int JobsDone { get; private set; }

        /// <summary>The first job is still going on: nothing else may take the line but an alarm or an answer.</summary>
        public bool OnTheJob => Step >= GuideStep.Quiet && Step <= GuideStep.KeepUp;

        /// <summary>The first seconds of his match, with the hill as the one thing to do: no other job, mark or tip comes now.</summary>
        public bool OneThing => !_jobs && _last < OneThingFor && (Step == GuideStep.Follow || Step == GuideStep.Stand);

        static readonly GuideStep[][] Jobs =
        {
            new[] { GuideStep.Crown, GuideStep.Ring, GuideStep.Scores },
            new[] { GuideStep.Bush, GuideStep.Throw },
            new[] { GuideStep.Bridge, GuideStep.Dig, GuideStep.PutBack },
            new[] { GuideStep.ThrowTnt, GuideStep.LandTnt, GuideStep.Crater },
            new[] { GuideStep.Wall, GuideStep.Stack, GuideStep.Walls },
            new[] { GuideStep.Friends, GuideStep.KeepUp },
        };
        static readonly GuideStep[] Shared =
            { GuideStep.Follow, GuideStep.Stand, GuideStep.HillWins, GuideStep.EggNews, GuideStep.Gather, GuideStep.Feed };

        World _world;
        GuideMemory _memory;
        bool _fresh, _jobs, _own;
        int _head, _tick, _job, _at, _known, _did, _breakAt;
        ClassId _cls;
        double _last, _whoAt, _since, _hatchedAt, _ring, _healShown, _breakShown, _pillarShown, _flewAt, _ownShown, _wallShown;
        bool _atWall, _pillar, _arrived, _stood, _had, _fed, _dug, _back, _tnt, _crater, _wall, _stack, _healed, _warned, _here, _breakTold;
        // the place of the class's job, and the last square he changed himself
        bool _hasSpot, _hasMine;
        double _spotX, _spotZ, _mineX, _mineZ;
        int _friend = -1;

        /// <summary>He has fed the egg himself in this match.</summary>
        public bool HasFed => _fed;

        /// <summary>True when w is not the match this guide is following (another one, or the same one started again).</summary>
        public bool IsNew(World w) => w != _world || w.Tick < _tick;

        /// <summary>jobs = with the quiet start, who he is, his class's first job and the two sentences about winning. Without: the hill
        /// from the first second, for every class, and then the egg.</summary>
        public void Begin(World w, GuideMemory memory = null, bool jobs = true)
        {
            _jobs = jobs;
            _world = w;
            _memory = memory;
            _head = w.EventHead;
            _tick = w.Tick;
            _last = w.Match.Time;
            _since = _last;
            _whoAt = _last < QuietFor ? QuietFor : _last;   // switched on in the middle of a match: no quiet
            _hatchedAt = -1;
            _ring = _healShown = _breakShown = _pillarShown = _ownShown = _wallShown = 0;
            _atWall = _pillar = _arrived = _stood = _had = _fed = _dug = _back = _tnt = _crater = _wall = _stack = _healed = _warned = _breakTold = false;
            _known = _did = _at = 0;
            _breakAt = -1;
            for (int s = 1; s <= (int)GuideStep.Hatch; s++) if (memory != null && memory.Knows((GuideStep)s)) _known |= 1 << s;
            _fresh = true;
            Step = GuideStep.None;
        }

        /// <summary>Looks at the match as it is now (any number of ticks later) and decides the step for fighter me. ownGoal: the goal of his class is not
        /// done yet and can be done now, so without a step the line is that goal.</summary>
        public void Tick(World w, int me, bool ownGoal = false)
        {
            _tick = w.Tick;
            _own = ownGoal;
            if (me < 0 || me >= w.ActorCount) { Step = GuideStep.None; return; }
            Actor a = w.Actors[me];
            double now = w.Match.Time, dt = Math.Max(0, now - _last);
            _last = now;
            if (_fresh || a.Cls != _cls)
            {
                if (!_fresh) _whoAt = Math.Max(now, QuietFor);   // another class: who he is now, and its own job
                _fresh = false;
                _cls = a.Cls;
                _job = Is(_known, Jobs[(int)_cls][0]) ? Jobs[(int)_cls].Length : 0;
                if (_jobs) { _since = _whoAt + WhoFor; FindSpot(w, me); }
            }
            See(w, me, dt);
            if (!a.Alive) _since += dt;
            if (w.Match.Hatched && _hatchedAt < 0) _hatchedAt = now;
            if (w.Match.Phase == MatchPhase.Ended) Step = GuideStep.None;
            else if (w.Match.Hatched) Step = now - _hatchedAt < HatchShown ? GuideStep.Hatch : TellBreak(w, me, dt) ? GuideStep.BreakOwn : GuideStep.None;
            else Step = BeforeTheHatch(w, me, now, dt);
        }

        static bool Is(int set, GuideStep s) => (set & (1 << (int)s)) != 0;

        void Did(GuideStep s)
        {
            if (Is(_did, s)) return;
            _did |= 1 << (int)s;
            _memory?.Did(s);
        }

        void See(World w, int me, double dt)
        {
            Actor a = w.Actors[me];
            int head = w.EventHead;
            if (head - _head > World.EventCapacity) _head = head - World.EventCapacity;
            for (; _head < head; _head++)
            {
                SimEvent e = w.Events[_head % World.EventCapacity];
                if (e.Type == SimEventType.HealLanded) { _healed |= e.B == me && e.A != me && a.Cls == ClassId.Healer; continue; }
                if (e.A != me) continue;
                switch (e.Type)
                {
                    case SimEventType.Topple: _pillar |= e.Value > 0; break;
                    case SimEventType.DeliverBiomass: _fed |= e.Value > 0; break;
                    case SimEventType.WallBuilt: if (e.Value > 0) { if (!_wall) Mine(e); _wall = true; } break;
                    case SimEventType.Terraform:
                        if (e.Value == Terraform.Dug)
                        {
                            Mine(e);
                            if (a.Cls == ClassId.Demolitions) _crater = true; else _dug = true;
                        }
                        else if (e.Value == Terraform.Placed) { if (a.Cls == ClassId.Builder) _stack = true; else _back = true; }
                        break;
                }
            }
            HillDef hill = w.Map.Hill;
            double dx = w.X[me] - hill.X, dz = w.Z[me] - hill.Z, r = w.Config.Hill.Radius;
            _here = a.Alive && dx * dx + dz * dz < r * r;
            _arrived |= _here;
            if (_here) _ring += dt;
            _stood |= a.HillSeconds >= StandDone;
            if (a.Cls == ClassId.Demolitions)
                foreach (Bomb b in w.Demolitions.Bombs) if (b.Active && b.Owner == me) { _tnt = true; _flewAt = w.Match.Time; }
            _had |= Holds(w, me);
            if (_pillar) Did(GuideStep.Pillar);
            if (_stood) Did(GuideStep.Stand);
            if (_fed) Did(GuideStep.Gather);
            _friend = a.Cls == ClassId.Healer ? Friend(w, me) : -1;
        }

        void Mine(SimEvent e) { _hasMine = true; _mineX = e.X; _mineZ = e.Z; }

        GuideStep BeforeTheHatch(World w, int me, double now, double dt)
        {
            if (!_warned && w.Config.HatchSeconds - now <= EggWarning)
            {
                _warned = true;
                Warnings++;
            }
            GuideStep first = _jobs ? FirstJob(w, me, now, dt) : GuideStep.None;
            if (first != GuideStep.None) return first;
            bool one = !_jobs && now < OneThingFor;
            _atWall = !one && AtAWall(w, me);
            if (_atWall)
            {
                _wallShown += dt;
                _since += dt;
                return GuideStep.None;   // then the line is the goal of his class
            }
            GuideStep aside = one ? GuideStep.None : TellBreak(w, me, dt) ? GuideStep.BreakOwn : TellPillar(w, me, dt) ? GuideStep.Pillar : GuideStep.None;
            if (aside == GuideStep.None) return Common(w, me, now, dt);
            _since += dt;   // the step it stands in front of waits
            return aside;
        }

        /// <summary>He is a Builder, has built, and a wall his blows break (DemoHooks.Breaks) is in the way he is going, with no enemy near: true for
        /// ReadFor seconds, once a match. It goes at once when an enemy comes or the wall falls, and when he leaves the wall and has had time to read it; without that time it may come once more.</summary>
        bool TellBreak(World w, int me, double dt)
        {
            if (_breakTold || !_wall || _cls != ClassId.Builder || w.Demo == null || !DemoHooks.Cfg(w).Breaks.OwnWalls) return false;
            _breakTold = Is(_known, GuideStep.BreakOwn);
            if (_breakTold) return false;
            bool calm = w.Actors[me].Alive && !EnemyNear(w, me);
            if (_breakAt >= 0 && !(calm && DemoHooks.BreaksWallAt(w, me, _breakAt) && (_breakShown < ReadFor * 0.5 || Away(w, me, _breakAt) <= WallLeft)))
            {
                _breakAt = -1;
                _breakTold = _breakShown >= ReadFor * 0.5;
                return false;
            }
            if (_breakAt < 0)
            {
                _breakAt = calm ? WallInTheWay(w, me) : -1;
                if (_breakAt < 0) return false;
                Did(GuideStep.BreakOwn);
                return true;
            }
            _breakShown += dt;
            _breakTold = _breakShown >= ReadFor;
            return !_breakTold;
        }

        /// <summary>His own side's wall is in the way when he pushes against it: he has just built it, and is not to break it for walking up to it. The
        /// other side's already when it lies on his next steps.</summary>
        public const double WallTouch = 0.35, WallSteps = 3, WallLeft = 4, EnemyIsNear = 7;

        /// <summary>The square of the wall fighter me is walking into and can break, -1 when there is none. He has to be walking, and it has to be the first
        /// thing in his way.</summary>
        public static int WallInTheWay(World w, int me)
        {
            Actor a = w.Actors[me];
            double mx = w.Inputs[me].MoveX, mz = w.Inputs[me].MoveZ, len = Math.Sqrt(mx * mx + mz * mz);
            if (!a.Alive || a.AirLen > 0 || len < 0.3) return -1;
            mx /= len;
            mz /= len;
            double body = Collide.ActorRadius(w, me);
            for (double d = 0; d <= body + WallSteps; d += 0.1)
            {
                int cx = JsMath.FloorToInt(w.X[me] + mx * d), cz = JsMath.FloorToInt(w.Z[me] + mz * d);
                if (!MapGrid.InBounds(w.Map, cx, cz)) return -1;
                int i = cz * w.Map.Width + cx;
                if (TerrainHeight.LiftAt(w.Map, cx, cz) > TerrainHeight.ActorLevel(w, me)) return -1;   // raised ground comes first
                if (MapGrid.IsWalkableType(w.Map.Cells[i])) continue;
                return DemoHooks.BreaksWallAt(w, me, i, out bool own) && (!own || d <= body + WallTouch) ? i : -1;
            }
            return -1;
        }

        static double Away(World w, int me, int i)
        {
            double dx = i % w.Map.Width + 0.5 - w.X[me], dz = i / w.Map.Width + 0.5 - w.Z[me];
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Somebody of the other side is a few steps away: not the moment to read about walls and pillars.</summary>
        static bool EnemyNear(World w, int me)
        {
            for (int i = 0; i < w.ActorCount; i++)
            {
                if (!w.Actors[i].Alive || w.Actors[i].Team == w.Actors[me].Team || DemoHooks.Benched(w, i)) continue;
                double dx = w.X[i] - w.X[me], dz = w.Z[i] - w.Z[me];
                if (dx * dx + dz * dz <= EnemyIsNear * EnemyIsNear) return true;
            }
            return false;
        }

        /// <summary>He is a Miner who has not opened a wall yet and comes by one.</summary>
        bool AtAWall(World w, int me) =>
            _own && !_jobs && _cls == ClassId.Miner && !_here && _wallShown < WallFor && w.Actors[me].Alive && w.Actors[me].CarryAmount <= 0 && DemoAsks.HillWallNear(w, me, WallNear + (_atWall ? WallSlack : 0));

        /// <summary>He stands beside a pillar and a blow from here makes a ramp of it: that is worth a line, once he knows the hill.</summary>
        bool TellPillar(World w, int me, double dt)
        {
            if (_pillar || !_arrived || _here || _pillarShown >= PillarFor || Is(_known, GuideStep.Pillar) || !w.Actors[me].Alive || w.Actors[me].CarryAmount > 0) return false;
            int k = Pillar(w, me);
            if (k < 0) return false;
            DecorationDef d = w.Map.Decorations[k];
            double dx = d.Cx + 0.5 - w.X[me], dz = d.Cz + 0.5 - w.Z[me];
            if (dx * dx + dz * dz > PillarNear * PillarNear || Topple.ModeFor(d, w.X[me], w.Z[me]) != Topple.Ramp || EnemyNear(w, me)) return false;
            _pillarShown += dt;
            return true;
        }

        /// <summary>The quiet seconds, who he is and his class's job; None when that is over.</summary>
        GuideStep FirstJob(World w, int me, double now, double dt)
        {
            if (now < _whoAt) return GuideStep.Quiet;
            if (now < _whoAt + WhoFor) return GuideStep.Who;
            GuideStep[] job = Jobs[(int)_cls];
            while (_job < job.Length && JobPassed(w, me, job[_job], now)) { _job++; _since = now; }
            if (_job < job.Length)
            {
                if (job[_job] == GuideStep.Throw && !Holds(w, me)) return GuideStep.Bush;   // his hands are empty and the egg got nothing: once more
                if (job[_job] == GuideStep.LandTnt && _tnt && !_crater && now - _flewAt > 0.5) return GuideStep.ThrowAgain;
                return job[_job] == GuideStep.Friends && HurtFriend(w) ? GuideStep.Heal : job[_job];
            }
            // a Healer whose friends were all well until now: the lesson comes when one is hurt, not by the clock
            if (_cls == ClassId.Healer && !Is(_known, GuideStep.Friends) && !_healed && _healShown < HandWait && HurtFriend(w))
            {
                _healShown += dt;
                _since += dt;
                return GuideStep.Heal;
            }
            return GuideStep.None;
        }

        GuideStep Common(World w, int me, double now, double dt)
        {
            for (; _at < Shared.Length && Passed(w, me, Shared[_at], now); _at++) _since = now;
            if (_at >= Shared.Length) return GuideStep.None;
            if (_own && !_jobs && _cls != ClassId.Farmer && Shared[_at] == GuideStep.Gather && !Holds(w, me) && _ownShown < OwnFor)
            {
                _ownShown += dt;
                _since += dt;   // the bulbs wait for it
                return GuideStep.None;
            }
            return Holds(w, me) && (Shared[_at] == GuideStep.Gather || Shared[_at] == GuideStep.Feed) ? GuideStep.Throw : Shared[_at];
        }

        /// <summary>Is this step of his class's job done, or has it waited long enough?</summary>
        bool JobPassed(World w, int me, GuideStep s, double now)
        {
            double wait = now - _since;
            switch (s)
            {
                case GuideStep.Crown: return _here || wait >= WalkWait;
                case GuideStep.Ring:
                    // "your team scores" is only said while it is true
                    if (_ring >= RingDone) { Finished(s); return Scoring(w, me) || wait >= HandWait; }
                    return !_arrived || wait >= WalkWait;
                case GuideStep.Scores: return _ring < RingDone || !Scoring(w, me) || wait >= ReadFor;
                case GuideStep.Bush: return Holds(w, me) || _fed || wait >= WalkWait;
                case GuideStep.Throw:
                    if (_fed) Finished(s);
                    return _fed || (!Holds(w, me) && (!_had || wait >= WalkWait));   // who never picked anything up is not sent a second time
                case GuideStep.Bridge: return _dug || !_hasSpot || Terraform.CircleHitsCell(w.X[me], w.Z[me], w.Config.Abilities.MinerTerraform.Reach, (int)_spotX, (int)_spotZ) || wait >= WalkWait;
                case GuideStep.Dig:
                    if (_dug) Finished(s);
                    return _dug || !_hasSpot || wait >= HandWait;
                case GuideStep.PutBack: return !_dug || _back || wait >= HandWait;
                case GuideStep.ThrowTnt: return _tnt || _crater || wait >= WalkWait;
                case GuideStep.LandTnt:
                    if (_crater) Finished(s);
                    return _crater || wait >= WalkWait;
                case GuideStep.Crater: return !_crater || wait >= ReadFor;
                case GuideStep.Wall: return _wall || wait >= WalkWait;
                case GuideStep.Stack:
                    if (_wall) Finished(s);
                    return !_wall || _stack || wait >= HandWait;
                case GuideStep.Walls: return !_wall || wait >= ReadFor;
                case GuideStep.Friends:
                    if (_healed) Finished(s);
                    return _healed || wait >= WalkWait;
                default: return !_healed || wait >= ReadFor;   // KeepUp
            }
        }

        void Finished(GuideStep s)
        {
            GuideStep first = Jobs[(int)_cls][0];
            if (Is(_did, first)) return;
            Did(first);
            JobsDone++;
        }

        /// <summary>Done, known from earlier matches, or it has waited long enough. Who fed the egg has learned to carry: he is not
        /// sent back to a bush.</summary>
        bool Passed(World w, int me, GuideStep s, double now)
        {
            double wait = now - _since;
            switch (s)
            {
                case GuideStep.Follow: return _arrived || Is(_known, GuideStep.Stand);
                case GuideStep.Stand:
                    if (!_jobs && now < OneThingFor) return false;   // nothing new before he has found his feet
                    return _stood || Is(_known, s) || (_jobs && _cls == ClassId.Warrior && _ring >= RingDone) || wait >= StandWait;
                case GuideStep.HillWins:
                case GuideStep.EggNews:
                    if (!_jobs || Is(_known, s)) return true;
                    if (wait < ReadFor) return false;
                    Did(s);
                    return true;
                case GuideStep.Gather: return _fed ||   // a throw that missed is not a feeding
                    Is(_known, s) || wait >= GatherWait;
                default: return _fed || Is(_known, GuideStep.Gather);
            }
        }

        static bool Holds(World w, int me) => w.Actors[me].Carry == CarryKind.Biomass && w.Actors[me].CarryAmount > 0;
        static bool Scoring(World w, int me) => w.Match.HillState == (w.Actors[me].Team == TeamId.Azure ? HillState.Azure : HillState.Crimson);

        /// <summary>The friend to stay with: the nearest one that is hurt and in reach, else the nearest one.</summary>
        int Friend(World w, int me)
        {
            double reach = CombatFeel.MendRange(w.Config), best = double.PositiveInfinity;
            int friend = -1;
            _friendHurt = false;
            for (int j = 0; j < w.ActorCount; j++)
            {
                Actor a = w.Actors[j];
                if (j == me || !a.Alive || a.Team != w.Actors[me].Team || DemoHooks.Benched(w, j)) continue;
                double dx = w.X[j] - w.X[me], dz = w.Z[j] - w.Z[me], d = dx * dx + dz * dz;
                bool hurt = a.Hp < a.MaxHp * Hurt && d <= reach * reach;
                if (hurt == _friendHurt ? d >= best : !hurt) continue;
                best = d;
                friend = j;
                _friendHurt = hurt;
            }
            return friend;
        }

        bool _friendHurt;
        bool HurtFriend(World w) => _friend >= 0 && _friendHurt;

        // ---------------------------------------------------------------- where it is

        /// <summary>The nearest place to do the step at. False for a step without one, and for the hill and the egg, which have
        /// their own marks on screen.</summary>
        public bool Place(World w, int me, out double x, out double z)
        {
            x = z = 0;
            if (me < 0 || me >= w.ActorCount) return false;
            double best = double.PositiveInfinity;
            switch (Step)
            {
                case GuideStep.Pillar:
                    int k = Pillar(w, me);
                    if (k < 0) return false;
                    x = w.Map.Decorations[k].Cx + 0.5;
                    z = w.Map.Decorations[k].Cz + 0.5;
                    return true;
                case GuideStep.Bush:
                case GuideStep.Gather:
                    foreach (ResourceNode n in w.Nodes)
                        if (n.Kind == NodeKind.Biomass && n.Charges > 0) Nearer(w, me, n.X, n.Z, ref best, ref x, ref z);
                    return best < double.PositiveInfinity;
                case GuideStep.Bridge:
                case GuideStep.Dig:
                case GuideStep.ThrowTnt:
                case GuideStep.ThrowAgain:
                case GuideStep.LandTnt:
                case GuideStep.Wall:
                    x = _spotX;
                    z = _spotZ;
                    return _hasSpot;
                case GuideStep.PutBack:
                case GuideStep.Stack:
                    x = _mineX;
                    z = _mineZ;
                    return _hasMine;
                case GuideStep.Friends:
                case GuideStep.Heal:
                    if (_friend < 0) return false;
                    x = w.X[_friend];
                    z = w.Z[_friend];
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The same for the ring on the ground: here the hill counts too, by the point of its edge nearest to him.</summary>
        public bool Ground(World w, int me, out double x, out double z)
        {
            if (Place(w, me, out x, out z)) return true;
            // Told to stand in the ring and knocked out of it: the mark shows the way back in.
            bool inRing = Step == GuideStep.Ring || Step == GuideStep.Stand;
            if ((!inRing && Step != GuideStep.Crown && Step != GuideStep.Follow) || me < 0 || me >= w.ActorCount) return false;
            HillDef hill = w.Map.Hill;
            double dx = w.X[me] - hill.X, dz = w.Z[me] - hill.Z, d = Math.Sqrt(dx * dx + dz * dz), r = w.Config.Hill.Radius - 1;
            if (d <= (inRing ? w.Config.Hill.Radius : r)) return false;
            x = hill.X + dx / d * r;
            z = hill.Z + dz / d * r;
            return true;
        }

        static void Nearer(World w, int me, double nx, double nz, ref double best, ref double x, ref double z)
        {
            double dx = nx - w.X[me], dz = nz - w.Z[me], d = dx * dx + dz * dz;
            if (d >= best) return;
            best = d;
            x = nx;
            z = nz;
        }

        /// <summary>The standing pillar nearest the player, or -1.</summary>
        static int Pillar(World w, int me)
        {
            DecorationDef[] all = w.Map.Decorations;
            int best = -1;
            double bestD = double.PositiveInfinity;
            for (int k = 0; all != null && k < all.Length; k++)
            {
                if (w.Topple.Fallen[k] != Topple.Standing) continue;
                double dx = all[k].Cx + 0.5 - w.X[me], dz = all[k].Cz + 0.5 - w.Z[me], d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = k; }
            }
            return best;
        }

        // ---------------------------------------------------------------- the marked square of a job, chosen once

        /// <summary>How far ahead the marked ground lies for a charge and for a wall; how far the charge stays off his team's way to the
        /// hill, so that the first hole never stands in it.</summary>
        public const double TntAhead = 9, WallAhead = 6, OffTheWay = 3.5;
        const int Tries = 40;

        void FindSpot(World w, int me)
        {
            _hasSpot = _hasMine = false;
            if (_cls != ClassId.Miner && _cls != ClassId.Demolitions && _cls != ClassId.Builder) return;
            MapDef map = w.Map;
            double least = -1;
            for (int t = 0; t < Tries; t++)
            {
                // the next best square after the one that was refused
                double best = double.PositiveInfinity;
                int at = -1;
                for (int i = 0; i < map.Cells.Length; i++)
                {
                    if (!Fits(w, me, i, out double cost) || cost <= least || cost >= best) continue;
                    best = cost;
                    at = i;
                }
                if (at < 0) return;
                least = best;
                if (_cls != ClassId.Builder && Terraform.VoidDigRefusal(w, at % map.Width, at / map.Width) != 0) continue;
                _hasSpot = true;
                _spotX = at % map.Width + 0.5;
                _spotZ = at / map.Width + 0.5;
                return;
            }
        }

        /// <summary>Is cell i the kind of square this class needs, and how good is it (less is better; no two are quite the same)?</summary>
        bool Fits(World w, int me, int i, out double cost)
        {
            MapDef map = w.Map;
            int cx = i % map.Width, cz = i / map.Width;
            double dx = cx + 0.5 - w.X[me], dz = cz + 0.5 - w.Z[me], d = Math.Sqrt(dx * dx + dz * dz);
            cost = d + i * 1e-7;
            if (_cls == ClassId.Miner) return map.Cells[i] == Cell.Bridge && !Terraform.LiftDig(w, cx, cz);
            double hx = map.Hill.X - w.X[me], hz = map.Hill.Z - w.Z[me], far = Math.Sqrt(hx * hx + hz * hz);
            if (d > 16 || far < 1) return false;
            double ahead = (dx * hx + dz * hz) / far, aside = Math.Abs(dx * hz - dz * hx) / far;
            bool tnt = _cls == ClassId.Demolitions;
            if (ahead < 3 || (tnt && aside < OffTheWay)) return false;
            cost = Math.Abs(d - (tnt ? TntAhead : WallAhead)) + aside * 0.25 + i * 1e-7;
            for (int oz = -1; oz <= 1; oz++)
                for (int ox = -1; ox <= 1; ox++)
                {
                    int x = cx + ox, z = cz + oz;
                    if (!MapGrid.InBounds(map, x, z) || map.Cells[z * map.Width + x] != Cell.Floor || TerrainHeight.LiftAt(map, x, z) != 0) return false;
                }
            return true;
        }
    }
}
