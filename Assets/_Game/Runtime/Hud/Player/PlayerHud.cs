using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud.Player
{
    /// <summary>
    /// Player-experience wave (2026-11-22), lane D: the local player's combat HUD, what the player is TOLD. GameHud builds
    /// one at Build (world layer + screen root) and ticks it once per LateUpdate after the camera has moved. It reads the
    /// sim event ring with its own cursor (one pass, allocation-free) and hands each event the local player cares about to
    /// the piece that shows it; every piece reports to the PlayerFeedback ledger at the moment its cue becomes visible.
    /// Threat hierarchy: MY hits, MY hurts, MY kills get the strong cues; other people's events stay quiet.
    /// View only: never writes the sim.
    /// </summary>
    public sealed class PlayerHud
    {
        public static PlayerHud Current { get; private set; }

        public readonly HealthBars Bars;
        public readonly HitMarker Marker;
        public readonly DamageDirection Direction;
        public readonly HurtEdge Hurt;
        public readonly KillConfirm Kills;
        public readonly ActionTags Tags;
        public readonly DamageNumbers Numbers;
        public readonly WorldPops Pops;
        public readonly PlayerTally Tally;
        public readonly ChannelBar Channel;
        /// <summary>Wall clock of my last working defence (dodge / shield): MechanicsHud shows BLOCKED, not STUNNED, then.</summary>
        public float DefendedAt { get; private set; } = -100f;
        public bool DefendedRecently => Time.unscaledTime - DefendedAt < 0.6f;
        /// <summary>Criticals I dealt this match (the tally's CRIT n).</summary>
        public int Criticals { get; private set; }
        World _critWorld;
        int _critMe = -1;
        double _critAlpha = 1.0;

        /// <summary>
        /// Lane S1's CriticalHit (lead's call 12), the ONE entry point. The lead wires the event at the combine in
        /// PlayerHud.OnEvent with: case SimEventType.CriticalHit: ShowCritical(e.A, e.B, (int)e.Value, (float)e.Radius); break;
        /// Mine (attacker = me): the number turns critical (1.9 x, hot pink, punch), COUNTER! / PUNISH! / BACK HIT! above it,
        /// the hit marker's strongest non-kill variant, CRIT n in the tally. On me (victim = me): the arc from the attacker
        /// goes thick and full and COUNTERED / PUNISHED / HIT FROM BEHIND shows over my fighter.
        /// </summary>
        public void ShowCritical(int victim, int attacker, int kind, float bonus)
        {
            World w = _critWorld;
            int me = _critMe;
            if (w == null || me < 0) return;
            if (attacker == me && victim != me)
            {
                Criticals++;
                Numbers.Critical(victim, bonus);
                Tags.OnCriticalDealt(w, victim, kind, bonus);
                if (victim >= 0 && victim < w.ActorCount) Marker.OnMyCritical(w, victim, _critAlpha);
            }
            else if (victim == me)
            {
                Vector3 from = attacker >= 0 && attacker < w.ActorCount ? PxProject.Actor(w, attacker, _critAlpha, 1f) : PxProject.Actor(w, me, _critAlpha, 1f);
                Direction.OnCritical(attacker >= 0 ? attacker : DamageDirection.SourcePoint, from);
                Tags.OnCriticalTaken(w, me, attacker, kind, bonus);
            }
        }
        /// <summary>The letters of the class signs; null without ClassFun.</summary>
        public readonly ClassWords ClassSigns;
        public readonly AssistTracker Assists = new AssistTracker();

        World _world;
        int _epoch = -1;
        int _cursor = -1;
        double _alpha = 1.0;

        /// <summary>Sim events dropped because the HUD fell a whole ring behind (tests).</summary>
        public int Dropped { get; private set; }

        public PlayerHud(RectTransform root, RectTransform world, RectTransform playerCard)
        {
            Bars = new HealthBars(world);
            Marker = new HitMarker(world);
            Direction = new DamageDirection(world);
            Hurt = new HurtEdge(root, playerCard);
            Kills = new KillConfirm(root);
            Tags = new ActionTags(world);
            Numbers = new DamageNumbers(world);
            Pops = new WorldPops(world);
            if (CriticalMass.Runtime.View.ClassFun.On) ClassSigns = new ClassWords(world);
            Channel = new ChannelBar(world);
            Tally = playerCard != null ? new PlayerTally(playerCard) : null;
            Current = this;
        }

        /// <summary>One frame: events since the last frame, then every piece's animation and placement.</summary>
        /// <param name="head">the world's event head, passed in by GameHud (the one allowed reader of the event ring here,
        /// WorldReactionsTests.NoNewReaderOfWorldEventsOutsideTheBus)</param>
        /// <summary>Within this of an enemy (any class's reach, 2.3 u, plus a step) the fight is on.</summary>
        public const double EngageReach = 3.0;

        /// <summary>
        /// Review fix round 3 (pass-3 defect 2: the prompt stack was still up through the FIRST swing, PxFight began at the
        /// first hit): I am in a fight from my attack press (a swing winding up), or while a living enemy is within reach of
        /// me, or an enemy winding up a swing is that close. Read only.
        /// </summary>
        public static bool Engaged(World w, int me)
        {
            if (w == null || me < 0 || me >= w.ActorCount || !w.Actors[me].Alive) return false;
            if (w.Actors[me].SwingPending) return true;
            CriticalMass.Sim.Config.TeamId team = w.Actors[me].Team;
            double mx = w.X[me], mz = w.Z[me], r2 = EngageReach * EngageReach;
            for (int i = 0; i < w.ActorCount; i++)
            {
                if (i == me) continue;
                Actor a = w.Actors[i];
                if (!a.Alive || a.Team == team) continue;
                double dx = w.X[i] - mx, dz = w.Z[i] - mz;
                if (dx * dx + dz * dz <= r2) return true;
            }
            return false;
        }

        public void Tick(World w, HudState s, double alpha, UnityEngine.Camera cam, float scale, float dt, int head)
        {
            if (w == null || cam == null) return;
            int me = HudBinder.LocalActor;
            _alpha = alpha;
            _critWorld = w;
            _critMe = me;
            _critAlpha = alpha;
            if (Engaged(w, me)) PxFight.Mark();   // review fix round 3: the fight starts before the first hit lands
            if (!ReferenceEquals(w, _world) || w.Epoch != _epoch)
            {
                _world = w;
                _epoch = w.Epoch;
                _cursor = head;
                Bars.Clear();
                Marker.Clear();
                Direction.Clear();
                Hurt.Clear();
                Kills.Clear();
                Tags.Clear();
                Numbers.Clear();
                Pops.Clear();
                ClassSigns?.Clear();
                Channel.Clear();
                Tally?.Clear();
                Assists.Clear();
                Criticals = 0;
                Tags.Rock.Clear();
                _answered = false;
            }
            if (_cursor < 0 || _cursor > head) _cursor = head;
            if (head - _cursor > World.EventCapacity)
            {
                Dropped += head - World.EventCapacity - _cursor;
                RuntimeCounters.HudEventsDropped += head - World.EventCapacity - _cursor;   // DG-60 (was GameHud's loop)
                _cursor = head - World.EventCapacity;
            }
            ScanBlasts(w, head);
            Pops.BeforeEvents(w, me);
            for (; _cursor < head; _cursor++) OnEvent(w, w.Events[_cursor % World.EventCapacity], me);
            if (DemoHud.Active) EdgeFall.Watch(w, me);
            Bars.Tick(w, me, alpha, cam, scale, dt);
            Marker.Tick(w, me, alpha, cam, scale, dt);
            Direction.Tick(w, me, alpha, cam, scale, dt);
            Kills.Tick(dt);
            Tags.Tick(w, alpha, cam, scale, dt);
            Numbers.Tick(w, alpha, cam, scale, dt);
            Pops.Tick(w, me, alpha, cam, scale, dt);
            ClassSigns?.Tick(w, me, alpha, cam, scale, dt);
            Tally?.Tick(w, me, Assists, Criticals);
            Channel.Tick(w, me, alpha, cam, scale, dt);
            Hurt.SetBearing(Direction.LastBearing);
            Hurt.Tick(me, s != null && s.HasPlayer ? s.Hp01 : 1f, s != null && s.HasPlayer && s.Alive, dt);
        }

        bool _answered;   // something took my blow: what comes before its AttackContact in the same tick

        void OnEvent(World w, SimEvent e, int me)
        {
            Pops.OnEvent(w, e, me);
            if (e.A == me && DemoHud.Active)
            {
                if (e.Type is SimEventType.StructureHit or SimEventType.WallBreak or SimEventType.KaijuDamaged or SimEventType.Topple or SimEventType.ToppleHit or SimEventType.Terraform) _answered = true;
                else if (e.Type == SimEventType.AttackStart) _answered = false;
                else if (e.Type == SimEventType.AttackContact)
                {
                    if (!_answered && e.Value <= 0)
                    {
                        if (RockAnswer.Touched(w, me, e.DirX, e.DirZ, out double rx, out double rz)) Tags.OnCantBreak(w, rx, rz, PlayerReasons.StructureSolid);
                        else if (Tags.Rock.FellShort(w, me, e.DirX, e.DirZ)) Tags.OnRefused(w, me, ActionTags.StepCloser, PlayerReasons.RefusedBlockedPlace, 970);
                    }
                    _answered = false;
                }
            }
            if (e.A == me)
            {
                if (e.Type == SimEventType.WorldAction && e.Value <= 0) Channel.OnStart(e.B, (float)e.Radius, me);
                else if (e.Type == SimEventType.Gather || e.Type == SimEventType.SourceGather) Channel.OnComplete(true);
                else if (e.Type == SimEventType.OreMined && e.Value >= 0) Channel.OnComplete(false);
            }
            switch (e.Type)
            {
                case SimEventType.Hit:
                    if (e.A >= 0 && e.B >= 0) Assists.OnHit(e.A, e.B, w.Match.Time);
                    if (e.B == me && e.A != me && e.A >= 0)
                    {
                        PxFight.Mark();
                        Bars.OnMyHit(e.A, w.Match.Time);
                        Marker.OnMyHit(w, e.A, e.Tier, _alpha);
                        if (e.Cause != DamageCause.Explosion) MoveHints.HitSomebody();
                        if (CriticalMass.Runtime.View.ClassFun.On && e.Cause != DamageCause.Explosion && CriticalMass.Runtime.View.ClassFun.AtHome(w, me)) Numbers.NextScale = CriticalMass.Runtime.View.ClassFun.HomeNumber;
                        Numbers.Add(e.A, PxProject.Actor(w, e.A, _alpha, DamageNumbers.NumberLift), (float)e.Value,
                            e.Tier >= 2 || BigBangHit(w, e) ? DamageNumbers.Kind.Crit : e.Tier == 1 ? DamageNumbers.Kind.Heavy : DamageNumbers.Kind.Hit);
                    }
                    else if (e.A == me && e.B != me && me >= 0 && me < w.ActorCount) { PxFight.Mark(); OnHurt(w, e, me); }
                    break;
                case SimEventType.Death:
                {
                    bool assist = Assists.OnDeath(e.A, e.B, w.Match.Time, me, me);
                    if (e.B == me && e.A != me && e.A >= 0)
                    {
                        Marker.OnMyKill(w, e.A, e.X, e.Z);
                        Kills.OnMyKill(w, e.A);
                    }
                    else if (assist && e.A != me) Kills.OnMyAssist(w, e.A);
                    break;
                }
                case SimEventType.HitBlocked:
                    if (e.B == me && e.A != me) Tags.OnBlocked(w, e.A, (int)e.Value, e.X, e.Z, e.Radius);
                    else if (e.A == me && e.B != me)
                    {
                        Tags.OnDefended(w, me, e.B, (int)e.Value, e.Radius, e.Tier);
                        if (ActionTags.IsDefence((int)e.Value)) DefendedAt = Time.unscaledTime;
                        PxFight.Mark();
                    }
                    break;
                case SimEventType.AttackCancel:
                    if (e.A == me) Tags.OnInterrupted(w, me);
                    break;
                case SimEventType.Feint:
                    if (e.A == me && e.Value < 1.5) Tags.OnFeint(w, me);
                    break;
                case SimEventType.ActionRefused:
                    if (e.A == me) Tags.OnActionRefused(w, me, e.B, (int)e.Value);
                    break;
                case SimEventType.OreMined:
                    if (e.A == me && e.Value < 0) { int code = (int)e.Value; Tags.OnRefused(w, me, ActionTags.OreRefusal(code, out int why), why, 900 - code); }
                    break;
                case SimEventType.WallBuilt:
                    if (e.A == me && e.Value < 0) { int code = (int)e.Value; Tags.OnRefused(w, me, WhyNot.Wall(w, me, code, e.X, e.Z, out int why), why, 920 - code); }
                    break;
                case SimEventType.Terraform:   // the Miner's press that dug nothing said nothing at all; a blast or a blow that opens no ground is no press
                    if (e.A == me && e.Value < 0 && DemoHud.Active && PlayerSeat.Pressed(w, me, PlayerReasons.ButtonDigPlace) && w.Actors[me].Cls != Sim.Config.ClassId.Demolitions)
                    {
                        int code = (int)e.Value;
                        Tags.OnRefused(w, me, WhyNot.Dig(w, me, code, e.B, out int why), why, 980 - code);
                    }
                    break;
                case SimEventType.DeliverRefused:
                    if (e.A == me) Tags.OnRefused(w, me, ActionTags.DeliverRefusal(e.B), PlayerReasons.RefusedNotYourClass, 940 + e.B);
                    break;
                case SimEventType.JumpRefused:
                    if (e.A == me) Tags.OnRefused(w, me, EdgeFall.Refused(w, me, (int)e.Value), PlayerReasons.RefusedBlockedPlace, 950 + (int)e.Value);
                    break;
                case SimEventType.BridgeRepaired:
                    if (e.A == me && e.Value <= -1.5) Tags.OnRefused(w, me, ActionTags.NeedWoodRepair, PlayerReasons.RefusedNoResource, 960);
                    break;
                case SimEventType.StructureHit:
                    if (e.A == me && (e.B == PlayerReasons.StructureSolid || e.B == PlayerReasons.StructureBlock) && e.Value <= 0) Tags.OnCantBreak(w, e.X, e.Z, e.B);
                    if (e.A == me && e.Value > 0)
                    {
                        Bars.OnStructureHit(w, e.X, e.Z, (float)e.Radius, e.B);
                        Marker.OnMyHitAt(PxProject.Point(w, e.X, e.Z, 1.2f), 0);
                        if (e.B != PlayerReasons.StructureBlock)   // a block counts swings, not damage: its bar says how many are left
                            Numbers.Add(-1, PxProject.Point(w, e.X, e.Z, 1.9f), (float)e.Value, DamageNumbers.Kind.Structure);
                    }
                    break;
                case SimEventType.KaijuDamaged:
                    if (e.A == me)
                    {
                        CriticalMass.Runtime.View.KaijuMoments.OnMyHit();
                        Marker.OnMyHitAt(PxProject.Point(w, e.X, e.Z, 1.6f), e.Value >= 20 ? 1 : 0);
                        Numbers.Add(-1, PxProject.Point(w, e.X, e.Z, 2.6f), (float)e.Value, DamageNumbers.Kind.Kaiju);
                    }
                    break;
                case SimEventType.HealLanded:
                    if (e.B == me && e.A != me) Numbers.AddHeal(e.A, (float)e.Value);
                    if (e.A == me) Numbers.AddHeal(me, (float)e.Value);
                    break;
                case SimEventType.Heal:
                    if (e.A == me) Numbers.AddHeal(me, (float)e.Value);
                    break;
                case SimEventType.CriticalHit:
                    ShowCritical(e.A, e.B, (int)e.Value, (float)e.Radius);
                    break;
                case SimEventType.AutopilotChanged:
                    // lane S3: the sim's idle autopilot took the local fighter (Value 1) or handed it back (0); the plate in
                    // B16MechHud holds while it drives, this tag marks both edges over the fighter.
                    // review fix round (defect 11): autopilot is told ONE way, by the plate (B16MechHud) / the guard's banner;
                    // no extra tag over the fighter (it stacked 'You have control' on 'Autopilot on' for a frame)
                    break;
            }
        }

        // ---- the receiving end

        const int BlastCap = 8;
        readonly int[] _blastOwner = new int[BlastCap];
        readonly double[] _blastX = new double[BlastCap], _blastZ = new double[BlastCap];
        readonly bool[] _blastTnt = new bool[BlastCap];
        int _blasts;

        /// <summary>This batch's explosions first (a blast's hits may precede its Explosion event in the ring).</summary>
        void ScanBlasts(World w, int head)
        {
            _blasts = 0;
            for (int k = _cursor; k < head && _blasts < BlastCap; k++)
            {
                SimEvent e = w.Events[k % World.EventCapacity];
                if (e.Type != SimEventType.Explosion) continue;
                _blastOwner[_blasts] = e.A;
                _blastX[_blasts] = e.X;
                _blastZ[_blasts] = e.Z;
                _blastTnt[_blasts] = e.B == Demolitions.ExplosionTnt;
                _blasts++;
            }
        }

        /// <summary>-bigBang: this hit of mine is a TNT's and takes more than any plain swing, so its number is a hard hit's.</summary>
        bool BigBangHit(World w, SimEvent e)
        {
            if (e.Cause != DamageCause.Explosion || e.Value < BigBang.HardFrom || !DemoHooks.BigBang(w)) return false;
            for (int i = 0; i < _blasts; i++) if (_blastTnt[i] && _blastOwner[i] == e.B) return true;
            return false;
        }

        void OnHurt(World w, SimEvent e, int me)
        {
            float share = w.Actors[me].MaxHp > 0 ? (float)(e.Value / w.Actors[me].MaxHp) : 0.1f;
            int src = DamageDirection.SourcePoint;
            Vector3 point = PxProject.Point(w, e.X - e.DirX * 2.0, e.Z - e.DirZ * 2.0, 1.0f);
            int blast = -1;
            if (e.Cause == DamageCause.Explosion)
                for (int i = 0; i < _blasts; i++) if (_blastOwner[i] == e.B || blast < 0) blast = i;
            if (blast >= 0) point = PxProject.Point(w, _blastX[blast], _blastZ[blast], 1.0f);
            else if (e.B == Damage.KaijuSource || e.B == Damage.KaijuSlamSource || e.Cause == DamageCause.KaijuMelee || e.Cause == DamageCause.KaijuSlam) src = DamageDirection.SourceKaiju;
            else if (e.B >= 0 && e.B < w.ActorCount) src = e.B;
            Direction.OnHurt(src, point, share);
            Hurt.OnHurt(me, share);
        }
    }
}
