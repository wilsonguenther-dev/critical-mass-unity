using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// Moving faces for the player and the nearest few fighters: they blink, glance about, look into a turn, grit their teeth in a
    /// swing, wince when hit and smile when their team has won. Everyone further off keeps the painted face of the plain body.
    /// It only reads the match. Cost for each moving face: six small bones, three shape weights and one more draw.
    /// </summary>
    public sealed class LiveFaces : IPostPoseListener
    {
        /// <summary>Moving faces besides the player's own (Low quality and below: none).</summary>
        public const int Others = 3;
        /// <summary>Only fighters this close to the player (u) get one. One who has it keeps it until he is this much further off
        /// than the next, so two fighters at the same distance do not swap it back and forth.</summary>
        public const float NearU = 12f, KeepU = 2f;

        /// <summary>A blink: closing, shut, opening (seconds), and the average time from one blink to the next. The gaps are uneven,
        /// between 2 and 6 seconds, and no two fighters blink together.</summary>
        public const double CloseSeconds = 4.0 / 60, ShutSeconds = 2.0 / 60, OpenSeconds = 7.0 / 60, BlinkEverySeconds = 4;
        /// <summary>Idle eyes pick a new spot this often and jump there this fast; how far they go, in degrees.</summary>
        public const double GlanceEverySeconds = 1.7, GlanceSeconds = 0.05;
        public const float GlanceSideDeg = 14f, GlanceDownDeg = 5f;
        /// <summary>Eyes lead a turn by this many degrees for each degree a second of turning, up to a limit.</summary>
        public const float TurnLead = 0.05f, TurnMaxDeg = 18f;
        /// <summary>How long the swing face and the wince stay on (sim seconds), and how fast an expression comes and goes.</summary>
        public const double EffortSeconds = 0.6, HurtSeconds = 0.45;
        public const float InSeconds = 0.06f, OutSeconds = 0.16f;

        /// <summary>One fighter's expression as it eases in and out.</summary>
        public struct Mood
        {
            public float Effort, Hurt, Cheer, Asleep, Turn;

            /// <summary>Moves toward what is happening to the fighter now (pure).</summary>
            public void Step(in ActorPoseState s, bool won, float dt)
            {
                bool hurt = !s.Corpse && s.HitAge >= 0 && s.HitAge < HurtSeconds;
                bool effort = !s.Corpse && !hurt && s.ActionKind == 1 && s.ActionAge >= 0 && s.ActionAge < EffortSeconds;
                Effort = Ease(Effort, effort, dt);
                Hurt = Ease(Hurt, hurt, dt);
                Cheer = Ease(Cheer, won && !hurt && !effort && !s.Corpse, dt);
                Asleep = Ease(Asleep, s.Corpse, dt);
                Turn = Mathf.MoveTowards(Turn, Mathf.Clamp(s.YawRate * TurnLead, -TurnMaxDeg, TurnMaxDeg), 200f * dt);
            }

            static float Ease(float now, bool on, float dt) => Mathf.MoveTowards(now, on ? 1f : 0f, dt / (on ? InSeconds : OutSeconds));
        }

        readonly Func<World> _world;
        Mood[] _mood = new Mood[0];
        float[] _away = new float[0];
        bool[] _chosen = new bool[0], _next = new bool[0];
        Vector3 _me;
        bool _haveMe;
        int _frame = -1;
        double _afterMatch;

        public LiveFaces(Func<World> world) { _world = world; }

        /// <summary>Fighters with a moving face now, the player included (tests, captures).</summary>
        public int Shown
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _chosen.Length; i++) if (_chosen[i]) n++;
                return n;
            }
        }

        public void OnPostPose(int actor, ModelView mv, in ActorPoseState s)
        {
            if (actor < 0 || mv == null || s.IsKaiju) return;
            World w = _world?.Invoke();
            bool ended = w != null && w.Match != null && w.Match.Phase == MatchPhase.Ended;
            if (Time.frameCount != _frame)
            {
                _frame = Time.frameCount;
                _afterMatch = ended ? _afterMatch + Time.unscaledDeltaTime : 0;
                Choose(_away, _chosen, _next, RenderTier.Level <= FramePolicy.LevelLow ? 0 : Others);
                bool[] old = _chosen;
                _chosen = _next;
                _next = old;
                for (int i = 0; i < _away.Length; i++) _away[i] = float.PositiveInfinity;
            }
            if (!mv.HasLiveFace) return;
            Fit(actor);
            bool me = actor == LocalSeat.Actor;
            Vector3 at = mv.Transform.position;
            if (me) { _me = at; _haveMe = true; }
            else if (_haveMe) _away[actor] = Vector3.Distance(at, _me);   // read next frame, when everyone has been measured
            bool on = me || _chosen[actor];
            mv.SetLiveFace(on);
            if (!on) { _mood[actor] = default; return; }

            // the match clock stands still once it is over, and the winners go on cheering
            float dt = s.DeltaSim > 0 ? (float)s.DeltaSim : ended ? Time.unscaledDeltaTime : 0f;
            bool won = ended && w.Match.Winner == (s.Team == TeamId.Azure ? MatchResult.Azure : MatchResult.Crimson);
            _mood[actor].Step(in s, won, dt);
            FacePose p = Pose(mv.Spec.LiveFace, actor, s.SimTime + _afterMatch, in _mood[actor]);
            mv.PoseFace(in p);
        }

        void Fit(int actor)
        {
            int had = _away.Length;
            if (actor < had) return;
            int n = Math.Max(actor + 1, had * 2);
            Array.Resize(ref _mood, n);
            Array.Resize(ref _away, n);
            Array.Resize(ref _chosen, n);
            Array.Resize(ref _next, n);
            for (int i = had; i < n; i++) _away[i] = float.PositiveInfinity;
        }

        /// <summary>The nearest `limit` fighters within NearU (pure). had: who has a moving face now; he counts as KeepU closer.</summary>
        public static void Choose(float[] away, bool[] had, bool[] next, int limit)
        {
            Array.Clear(next, 0, next.Length);
            for (int k = 0; k < limit; k++)
            {
                int best = -1;
                float bestAt = NearU;
                for (int i = 0; i < away.Length; i++)
                {
                    float d = had[i] ? away[i] - KeepU : away[i];
                    if (next[i] || !(d < bestAt)) continue;
                    best = i;
                    bestAt = d;
                }
                if (best < 0) return;
                next[best] = true;
            }
        }

        /// <summary>The whole face at a moment (pure): the same fighter at the same time always looks the same.</summary>
        public static FacePose Pose(LiveFaceSpec f, int actor, double time, in Mood m)
        {
            float busy = Mathf.Max(Mathf.Max(m.Effort, m.Hurt), m.Asleep), blink = Blink(actor, time);
            Vector2 glance = Glance(actor, time);
            Vector3 lids = Vector3.Max(Vector3.Max(f.Effort * m.Effort, f.Cheer * m.Cheer), f.Hurt * m.Hurt);
            return new FacePose
            {
                LookRight = Mathf.Clamp(glance.x + m.Turn, -TurnMaxDeg, TurnMaxDeg) * (1f - busy),
                LookDown = glance.y * (1f - busy),
                Upper = Mathf.Max(lids.x, Mathf.Max(blink, m.Asleep)),
                Lower = Mathf.Max(lids.y, Mathf.Max(blink, m.Asleep)),
                Tilt = lids.z,
                Effort = m.Effort,
                Hurt = m.Hurt,
                Cheer = m.Cheer,
            };
        }

        /// <summary>How shut a fighter's eyes are from blinking, 0 to 1 (pure).</summary>
        public static float Blink(int actor, double time)
        {
            double t = time + Roll(actor, 0, 1) * BlinkEverySeconds, cell = Math.Floor(t / BlinkEverySeconds);
            double into = t - (cell + Roll(actor, (long)cell, 2) * 0.5) * BlinkEverySeconds;
            if (into < 0 || into >= CloseSeconds + ShutSeconds + OpenSeconds) return 0f;
            if (into < CloseSeconds) return (float)(into / CloseSeconds);
            into -= CloseSeconds + ShutSeconds;
            return into <= 0 ? 1f : 1f - (float)(into / OpenSeconds);
        }

        /// <summary>Where idle eyes look, in degrees right and down (pure). Two times in five: straight ahead.</summary>
        public static Vector2 Glance(int actor, double time)
        {
            double t = time + Roll(actor, 0, 3) * GlanceEverySeconds, cell = Math.Floor(t / GlanceEverySeconds);
            float u = Mathf.Clamp01((float)((t - cell * GlanceEverySeconds) / GlanceSeconds));
            return Vector2.Lerp(Spot(actor, (long)cell - 1), Spot(actor, (long)cell), u);
        }

        static Vector2 Spot(int actor, long cell) => Roll(actor, cell, 4) < 0.4 ? Vector2.zero
            : new Vector2(((float)Roll(actor, cell, 5) * 2f - 1f) * GlanceSideDeg, ((float)Roll(actor, cell, 6) * 2f - 1f) * GlanceDownDeg);

        /// <summary>A number from 0 up to 1 that looks random and is always the same for the same three inputs. Looks only.</summary>
        static double Roll(int actor, long cell, int salt)
        {
            unchecked
            {
                ulong h = (ulong)actor * 0x9E3779B97F4A7C15UL ^ (ulong)cell * 0xC2B2AE3D27D4EB4FUL ^ (ulong)salt * 0x165667B19E3779F9UL;
                h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9UL;
                h = (h ^ (h >> 27)) * 0x94D049BB133111EBUL;
                return ((h ^ (h >> 31)) >> 11) / 9007199254740992.0;
            }
        }
    }
}
