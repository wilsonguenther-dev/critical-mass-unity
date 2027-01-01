// Demo tools: would an attack pressed now land on somebody? The match screen says "hit now" at that moment (MoveHints) and, when the owners want
// it, marks the one it would land on (InReach). A blow lands a third of a second after the press, so being within reach at the press is not enough:
// who walks away is gone by then. It only reads the World, so it is in no fingerprint and the no-Unity tests can play it.
using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Core
{
    public static class ReachCues
    {
        /// <summary>So far inside the reach he must still be when the blow lands, in units: nobody walks in a perfectly straight line.</summary>
        public const double Inside = 0.1;

        /// <summary>The press would be a blow (no throw, no mend) and the sim would take it: now, or as soon as the last one is over (CombatFeelConfig.BufferSeconds).</summary>
        public static bool Ready(World w, int me)
        {
            Actor a = w.Actors[me];
            return Free(w, me) && !a.SwingPending && a.AttackCd <= (CombatFeel.On(w) ? w.Config.Depth.CombatFeel.BufferSeconds : 0);
        }

        /// <summary>Foe is within the blow's reach and arc now, and still is when the blow lands, if both go on as they go: he at his pace, I at the pace a
        /// wind-up leaves me. A blow under way or not over yet counts as the wait before the next. facing: where the next blow would point;
        /// follows: the aim stays on him meanwhile (the aim help does that), so the blow turns after him as fast as a blow can turn.</summary>
        public static bool Lands(World w, int me, int foe, double facing, bool follows = false)
        {
            if (foe < 0 || foe >= w.ActorCount || !Free(w, me)) return false;
            Actor a = w.Actors[me], t = w.Actors[foe];
            if (!t.Alive || t.Team == a.Team || t.SpawnProtect > 0 || Dodge.Active(w, foe)) return false;
            int windup = w.Dur.AttackWindup[(int)a.Cls];
            double dt = SimStep.Dt(w.Config), swing = (windup + 1) * dt, wait = Math.Max(0, a.AttackCd) + swing;
            double slow = (DemoHooks.Cfg(w).Feel.Swings[(int)a.Cls].PlayerWindupWalk * swing + Math.Max(0, a.AttackCd)) / wait;
            double dx = w.X[foe] - w.X[me], dz = w.Z[foe] - w.Z[me];
            if (!Hits(w, a, t, dx, dz, facing, 0) || !SegmentClear.Clear(w.Map, w.X[me], w.Z[me], w.X[foe], w.Z[foe])) return false;
            double vx = w.Vx[foe] - w.Vx[me] * slow, vz = w.Vz[foe] - w.Vz[me] * slow, go = UntilTheyTouch(dx, dz, vx, vz, w.Config.Class(a.Cls).Radius + w.Config.Class(t.Cls).Radius, wait);
            dx += vx * go;
            dz += vz * go;
            double d = Math.Sqrt(dx * dx + dz * dz), into = d > 1e-6 ? (dx * vx + dz * vz) / d : 0;
            if (go < wait && into < 0)   // from there on he slides along me
            {
                vx -= into * dx / d;
                vz -= into * dz / d;
                dx += vx * (wait - go);
                dz += vz * (wait - go);
            }
            if (follows && CombatFeel.On(w))
            {
                CombatFeelConfig f = w.Config.Depth.CombatFeel;
                double most = Math.Max(0, windup - f.SwingTrackLockTicks - 1) * f.SwingTrackDegPerSecond / w.Config.SimHz * Math.PI / 180, off = JsMath.Atan2(dz, dx) - facing;
                while (off > Math.PI) off -= 2 * Math.PI;
                while (off < -Math.PI) off += 2 * Math.PI;
                facing += Math.Max(-most, Math.Min(most, off));
            }
            return Hits(w, a, t, dx, dz, facing, Inside);
        }

        /// <summary>Two bodies do not walk through each other: after so many seconds, at most the wait, they touch.</summary>
        static double UntilTheyTouch(double dx, double dz, double vx, double vz, double touch, double wait)
        {
            double a = vx * vx + vz * vz, b = dx * vx + dz * vz, c = dx * dx + dz * dz - touch * touch;
            if (b >= 0 || a < 1e-9) return wait;
            if (c <= 0) return 0;
            double q = b * b - a * c;
            return q <= 0 ? wait : Math.Min(wait, (-b - Math.Sqrt(q)) / a);
        }

        /// <summary>The blow's reach and arc as they are this moment, whoever moves.</summary>
        public static bool Within(World w, int me, int foe, double facing)
        {
            if (foe < 0 || foe >= w.ActorCount || !w.Actors[me].Alive || !w.Actors[foe].Alive || w.Actors[foe].Team == w.Actors[me].Team) return false;
            return Hits(w, w.Actors[me], w.Actors[foe], w.X[foe] - w.X[me], w.Z[foe] - w.Z[me], facing, 0) && SegmentClear.Clear(w.Map, w.X[me], w.Z[me], w.X[foe], w.Z[foe]);
        }

        /// <summary>He could swing if the last swing were over, and the press is a blow: a Healer beside a hurt friend mends, TNT in hand is thrown.</summary>
        static bool Free(World w, int me)
        {
            Actor a = w.Actors[me];
            if (!a.Alive || a.StandUp > 0 || a.HitStunTicks > 0 || a.AirLen > 0 || Dodge.Active(w, me) || MovesHooks.AttackLocked(w, me)) return false;
            if (a.Cls == ClassId.Demolitions && MovesHooks.OffenceAttackMayThrow(w, me) && w.Tick >= w.Demolitions.TntReadyTick[me] && !Demolitions.PointBlank(w, me)) return false;
            if (a.Cls != ClassId.Healer || Healer.AimsAtEnemy(w, me)) return true;
            bool aim = w.HasAim[me] == 1;
            return Healer.MendTarget(w, me, aim ? w.Inputs[me].AimX : double.NaN, aim ? w.Inputs[me].AimZ : double.NaN) < 0;
        }

        /// <summary>The blow's own shape (Combat.ResolveSwing), he at (dx, dz) from me.</summary>
        static bool Hits(World w, Actor a, Actor t, double dx, double dz, double facing, double inside)
        {
            ClassConfig row = w.Config.Class(a.Cls);
            double r = w.Config.Class(t.Cls).Radius, d = Math.Sqrt(dx * dx + dz * dz), half = row.AttackArcDeg / 2 * Math.PI / 180;
            return d <= row.AttackRange + r - inside && (d <= 1e-6 || (dx * JsMath.Cos(facing) + dz * JsMath.Sin(facing)) / d >= Combat.WidenedCos(half, r, d) - 1e-9);
        }
    }

    /// <summary>
    /// Whom the next blow would land on, one at a time and calm: it comes when a press counts and lands, stays on him through my own swing and its pause while he is within
    /// reach, and keeps to him until another is clearly nearer. One step per tick.
    /// </summary>
    public sealed class ReachSign
    {
        /// <summary>It must have been true for so long before it comes, and untrue for so long before it goes (real seconds); another one must be this much nearer to
        /// take it over (units).</summary>
        public const double SureSeconds = 0.05, GoneSeconds = 0.18, Nearer = 0.5;

        int _next = -1, _sure, _gone;
        WatchGap _gap;

        /// <summary>The one he would hit, or -1.</summary>
        public int Foe { get; private set; } = -1;

        public void Forget() { Foe = _next = -1; _sure = _gone = 0; }

        /// <summary>One tick. follows: as in Lands; hidden: who is not on the picture (fog), null = nobody is.</summary>
        public int Step(World w, int me, double facing, bool follows = false, Func<int, bool> hidden = null)
        {
            if (_gap.Lost(w) || me < 0 || me >= w.ActorCount || (Foe >= 0 && (Foe >= w.ActorCount || !w.Actors[Foe].Alive || !w.Actors[me].Alive || (hidden != null && hidden(Foe))))) Forget();
            if (me < 0 || me >= w.ActorCount) return -1;
            if (!ReachCues.Ready(w, me))
            {
                _next = -1;
                if (Foe >= 0 && !w.Actors[me].SwingPending && !ReachCues.Within(w, me, Foe, facing)) Forget();
                return Foe;
            }
            int best = -1;
            double bestD = double.PositiveInfinity, nowD = double.PositiveInfinity;
            for (int j = 0; j < w.ActorCount; j++)
            {
                if (j == me || !ReachCues.Lands(w, me, j, facing, follows) || (hidden != null && hidden(j))) continue;
                double dx = w.X[j] - w.X[me], dz = w.Z[j] - w.Z[me], d = Math.Sqrt(dx * dx + dz * dz);
                if (j == Foe) nowD = d;
                if (d < bestD) { bestD = d; best = j; }
            }
            if (nowD < double.PositiveInfinity && nowD <= bestD + Nearer) best = Foe;
            if (Foe >= 0 && best == Foe) { _next = -1; _gone = 0; return Foe; }
            if (Foe >= 0 && best < 0 && ++_gone < GoneSeconds * w.Config.SimHz) return Foe;
            Foe = -1;
            _gone = 0;
            if (best < 0) { _next = -1; return -1; }
            if (best != _next) { _next = best; _sure = 0; }
            if (++_sure < SureSeconds * w.Config.SimHz) return -1;
            _next = -1;
            return Foe = best;
        }
    }
}
