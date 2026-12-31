using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CriticalMass.Runtime.PlayTests
{
    /// <summary>
    /// fix/kaiju-alive-1 (2026-11-13): "nothing glides", in the real Boot game. The owner watched the Kaiju glide with no
    /// skeleton motion (its 8 clips had been re-exported as the rest pose) while every name-and-count test passed. This
    /// runs a 16v16 bot match with the Kaiju hatched and provoked, and for every moving actor (each class, bots and the
    /// player, and the Kaiju) measures what is drawn: bones must turn while the body travels (a 1 s window of travel with
    /// almost no bone motion is "frozen"), the planted foot must stay put (foot slide = planted-foot travel / body travel),
    /// and each Kaiju sim event that should start an animation (hatch roar, claw wind-up, slam telegraph, slam, a hit
    /// flinch) shows it within a few ticks. Read-only on the views; it writes the sim only through the human input, the
    /// forced hatch and Kaiju.DamageKaiju (the provocation).
    /// </summary>
    [Category("KaijuAlive")]
    public sealed class NothingGlidesPlayTests
    {
        /// <summary>A window is 30 ticks (1 sim s) of travel above MoveSpeed; frozen when its top bones turn under FrozenDeg.</summary>
        public const int Window = 30;
        public const double MoveSpeed = 0.8;
        public const float FrozenDeg = 4f;
        /// <summary>Most frozen windows tolerated per class (a share: stagger holds, knock-downs, a pooled respawn frame).</summary>
        public const double MaxFrozenShare = 0.10;
        /// <summary>Foot slide limits (planted-foot travel per unit of body travel). A frozen or unmatched stride reads ~1; a
        /// fighter in the crowd is also shoved by separation and knocks (first CI run: 0.30 to 0.65 per class), so its limit
        /// only catches the gross case; the Kaiju walks alone and must plant its feet.</summary>
        /// <summary>Match length: 60 s gives the Kaiju enough walking to measure (40 s gave 2.3 to 2.9 u of planted travel).</summary>
        public const int MatchSeconds = 60;
        public const double KaijuSlideLimit = 0.3, FighterSlideLimit = 0.75;
        /// <summary>Ticks an animation may lag its sim event.</summary>
        public const int EventLagTicks = 3, RoarLagTicks = 30;

        SanityWorld _w;

        [TearDown]
        public void TearDown()
        {
            SanityWorld.Reset();
            _w = null;
        }

        sealed class Track
        {
            public string Label;
            public Transform Root;
            public Transform[] Bones;
            public Quaternion[] Start;
            public float[] Turn;
            public int Ticks;
            public Transform FootL, FootR;
            public float Stance;
            public readonly Vector3[] PL = new Vector3[Window], PR = new Vector3[Window], PB = new Vector3[Window];
            public readonly float[] PY = new float[Window];
        }

        sealed class Tally
        {
            public int Windows, Frozen;
            public double FootTravel, BodyTravel;
            public string Worst = "";
            public float WorstTurn = float.PositiveInfinity;
        }

        readonly Dictionary<int, Track> _tracks = new Dictionary<int, Track>();
        readonly Dictionary<string, Tally> _tally = new Dictionary<string, Tally>();

        /// <summary>The fixed route's minimum planted-foot travel (the route is about 26 u).</summary>
        public const double RouteMinPlantedTravel = 15.0;
        /// <summary>Route stance band (u above the foot's lowest body-relative height in the window).</summary>
        public const float RouteStanceBand = 0.3f;

        /// <summary>
        /// The Kaiju's foot slide, measured the same way every run: the adult is walked along a fixed route (10 u straight,
        /// a 90 degree turn on a 3 u radius, 5 u straight, a 1.5 s stop, a start from rest, 6 u straight) by writing its sim
        /// position each tick after the sim step (its AI is calmed: no target, no attacks). The views see an ordinary walking
        /// Kaiju: speed from the displacement, the facing from its heading. Planted-foot travel per unit of body travel must
        /// stay under KaijuSlideLimit over at least RouteMinPlantedTravel.
        /// </summary>
        [UnityTest]
        public IEnumerator TheKaijuWalksAFixedRouteWithoutSliding()
        {
            _w = new SanityWorld();
            yield return _w.Load(ClassId.Warrior);
            World w = _w.W;
            w.ForceHatch = true;
            for (int i = 0; i < _w.Ticks(6) && w.Kaiju.State == KaijuState.Egg; i++) _w.Tick();
            Assert.AreNotEqual(KaijuState.Egg, w.Kaiju.State, "the forced hatch did not happen");
            if (_w.KaijuModel() == null) Assert.Ignore("the Kaiju has no model (grey-box cube)");
            Kaiju k = w.Kaiju;
            for (int i = 0; i < _w.Ticks(Runtime.View.Art.ArtMapping.HatchlingSeconds + 1.5); i++) { Calm(w); _w.Tick(); }
            yield return null;

            // The route as per-tick positions.
            double dt = 1.0 / w.Config.SimHz, x = k.X, z = k.Z, hd = 0;   // heading 0 = +X (Facing: x = cos, z = sin)
            var route = new List<(double x, double z, double h)>();
            void Leg(double dist, double v0, double v1, double turnDeg)
            {
                double done = 0, v = v0, h0 = hd;
                while (done < dist - 1e-9)
                {
                    v = Math.Min(v1, v + 2.2 / 0.7 * dt);   // accelerate to v1 in 0.7 s
                    double d = Math.Min(v * dt, dist - done);
                    done += d;
                    hd = h0 + turnDeg * Math.PI / 180 * (done / dist);
                    x += Math.Cos(hd) * d;
                    z += Math.Sin(hd) * d;
                    route.Add((x, z, hd));
                }
            }
            Leg(10, 2.2, 2.2, 0);
            Leg(3 * Math.PI / 2, 1.6, 1.6, 90);
            Leg(5, 2.2, 2.2, 0);
            for (int i = 0; i < _w.Ticks(1.5); i++) route.Add((x, z, hd));
            Leg(6, 0, 2.2, 0);

            Transform km = _w.KaijuModel();
            Transform fl = KaijuSole(km, "L"), fr = KaijuSole(km, "R");
            Assert.IsNotNull(fl, "the Kaiju has no foot");
            var pl = new Vector3[Window]; var pr = new Vector3[Window]; var pb = new Vector3[Window]; var py = new float[Window];
            double foot = 0, body = 0, routeLen = 0;
            double px = k.X, pz = k.Z;
            int n = 0;
            foreach (var p in route)
            {
                _w.Driver.StepTicks(1);
                Calm(w);
                k.PrevX = px; k.PrevZ = pz;
                k.X = p.x; k.Z = p.z;
                k.Facing = p.h;
                routeLen += Math.Sqrt((p.x - px) * (p.x - px) + (p.z - pz) * (p.z - pz));
                px = p.x; pz = p.z;
                _w.Sync();
                pl[n] = fl.position; pr[n] = fr.position; pb[n] = km.position; py[n] = km.eulerAngles.y;
                if (++n == Window)
                {
                    n = 0;
                    // The lower foot bears the weight; the band only drops a foot that is clearly in the air. 0.08 u kept
                    // 6.3 of 25.7 u (run 43504194170: the planted ankle rides up and down more than 8 cm in the heavy
                    // stomp), so most of the route went unjudged; RouteStanceBand counts nearly every stance tick.
                    PlantedSlide(pl, pr, pb, RouteStanceBand, out double f, out double b, py);
                    foot += f; body += b;
                }
            }
            double slide = body > 0 ? foot / body : double.PositiveInfinity;
            KaijuAnimator ka = _w.Views.KaijuAnimator;
            string report = $"[KaijuRoute] route {routeLen:0.0} u, planted body travel {body:0.0} u, planted foot travel {foot:0.00} u, " +
                            $"slide {slide:0.00} u/u (limit {KaijuSlideLimit}); stride {ka.LastStrideMetres:0.00} m per cycle, " +
                            $"{ka.Steps} footfalls";
            Debug.Log(report);
            Assert.GreaterOrEqual(body, RouteMinPlantedTravel, "too little planted travel on the route to judge\n" + report);
            Assert.Less(slide, KaijuSlideLimit, "the Kaiju's planted foot slides\n" + report);
        }

        /// <summary>What of a Kaiju's foot is on the ground while it bears the weight. The old bodies end in Foot. The painted ones roll over
        /// their toes: from the landing to the lift the Foot joint of Walk rises 0.26 u and goes 0.44 u forward with the toes down, while the
        /// Toes joint rises 0.06 u at most (the clip's own data, all five walks alike). Foot read that roll as a slide.</summary>
        static Transform KaijuSole(Transform km, string side) => SanityRig.Find(km, "Toes_" + side) ?? SanityRig.Find(km, "Toe_" + side) ?? SanityRig.Find(km, "Foot_" + side);

        static void Calm(World w)
        {
            Kaiju k = w.Kaiju;
            k.MeleeCd = Math.Max(k.MeleeCd, 1000); k.SlamCd = Math.Max(k.SlamCd, 1000);
            k.TargetId = -1; k.MeleeTargetId = -1; k.MeleeWindupIn = 0; k.TelegraphIn = 0;
            for (int i = 0; i < k.Threat.Length; i++) k.Threat[i] = 0;
        }

        [UnityTest]
        public IEnumerator EveryMovingActorAnimatesAndTheKaijuReactsToItsEvents()
        {
            _w = new SanityWorld();
            yield return _w.Load(ClassId.Warrior);
            World w = _w.W;
            w.ForceHatch = true;
            for (int i = 0; i < _w.Ticks(6) && w.Kaiju.State == KaijuState.Egg; i++) _w.Tick();
            Assert.AreNotEqual(KaijuState.Egg, w.Kaiju.State, "the forced hatch did not happen");
            KaijuAnimator ka = _w.Views.KaijuAnimator;
            if (_w.KaijuModel() == null) Assert.Ignore("the Kaiju has no model (grey-box cube)");

            var pending = new List<(int due, string what, Func<bool> ok)>();
            var missed = new List<string>();
            var seen = new Dictionary<string, int>();
            int roarsAtHatch = ka.Roars;
            pending.Add((w.Tick + RoarLagTicks, "hatch roar", () => ka.Roars > roarsAtHatch));
            int cursor = w.EventHead;
            int total = _w.Ticks(MatchSeconds);
            for (int t = 0; t < total; t++)
            {
                // Provoke: once a second the nearest fighter the Kaiju may target (away from its pad, no spawn shield) wounds
                // it, so the neutral Kaiju remembers a threat, walks to it, claws and flinches; the provoker changes as the
                // crowd moves, so the Kaiju keeps walking.
                if (t % 30 == 0 && w.Kaiju.KoIn <= 0)
                {
                    int src = -1;
                    double best = double.PositiveInfinity;
                    for (int i = 0; i < w.ActorCount; i++)
                    {
                        if (!w.Actors[i].Alive || w.Actors[i].SpawnProtect > 0 || Kaiju.NearOwnPad(w, i)) continue;
                        double ex = w.X[i] - w.Kaiju.X, ez = w.Z[i] - w.Kaiju.Z, e2 = ex * ex + ez * ez;
                        // Prefer a provoker at least 8 u away (the Kaiju walks to it, then claws), else the nearest: with the
                        // nearest only, the Kaiju stood clawing and walked ~3 u in 60 s (run 43496938662), too little to judge.
                        double rank = e2 >= 64 ? e2 : e2 + 1e6;
                        if (rank < best) { best = rank; src = i; }
                    }
                    if (src >= 0) Kaiju.DamageKaiju(w, src, 5);
                }
                _w.Tick();

                for (; cursor < w.EventHead; cursor++)
                {
                    SimEvent e = w.Events[cursor % World.EventCapacity];
                    int now = w.Tick;
                    switch (e.Type)
                    {
                        case SimEventType.KaijuMeleeWindup:
                            pending.Add((now + 2 * EventLagTicks, "claw wind-up -> Swipe", () => ka.Dominant == "Swipe" || ka.Dominant == "SwipeWindup" ||
                                w.Kaiju.KoIn > 0 || w.Kaiju.TelegraphIn > 0));   // a KO or a slam overrides the claw
                            Count(seen, "KaijuMeleeWindup");
                            break;
                        case SimEventType.KaijuTelegraph:
                            pending.Add((now + EventLagTicks, "slam telegraph -> SlamWindup", () => ka.Dominant == "SlamWindup"));
                            Count(seen, "KaijuTelegraph");
                            break;
                        case SimEventType.KaijuSlam:
                            pending.Add((now + EventLagTicks, "slam -> Slam", () => ka.Dominant == "Slam"));
                            Count(seen, "KaijuSlam");
                            break;
                        case SimEventType.KaijuDamaged:
                        {
                            // The views may already have posed this tick before the event is read: compare with the event's
                            // sim time, not with the flinch time seen now.
                            double at = (double)(now - 1) / w.Config.SimHz - 1e-6;
                            pending.Add((now + EventLagTicks, "hit -> flinch", () => ka.LastFlinchAt >= at || w.Kaiju.KoIn > 0));
                            Count(seen, "KaijuDamaged");
                            break;
                        }
                    }
                }
                // Satisfied checks leave; overdue ones are misses.
                for (int p = pending.Count - 1; p >= 0; p--)
                {
                    if (pending[p].ok()) { pending.RemoveAt(p); continue; }
                    if (w.Tick > pending[p].due) { missed.Add(pending[p].what + " (due tick " + pending[p].due + ")"); pending.RemoveAt(p); }
                }

                Sample(w, ka);
            }

            var sb = new StringBuilder("[NothingGlides]");
            foreach (KeyValuePair<string, Tally> kv in _tally)
            {
                Tally y = kv.Value;
                double slide = y.BodyTravel > 1e-6 ? y.FootTravel / y.BodyTravel : 0;
                sb.Append($"\n  {kv.Key}: {y.Windows} moving windows, {y.Frozen} frozen (least bone turn {y.WorstTurn:0.0} deg {y.Worst}), foot slide {slide:0.00} over {y.BodyTravel:0.0} u" + (kv.Key == "Kaiju" ? " (judged on the route test)" : ""));
            }
            sb.Append("\n  events:");
            foreach (KeyValuePair<string, int> kv in seen) sb.Append(' ').Append(kv.Key).Append(' ').Append(kv.Value);
            sb.Append($"\n  Kaiju: {ka.Roars} roars, {ka.Steps} footfalls, walk rate {ka.WalkRate:0.00}, measured stride {ka.LastStrideMetres:0.00} m per cycle ({ka.LastWalkSpeed:0.00} m/s planted-foot speed)");
            Debug.Log(sb.ToString());

            var bad = new List<string>(missed);
            Assert.IsTrue(_tally.ContainsKey("Kaiju") && _tally["Kaiju"].Windows >= 3, $"the Kaiju barely walked in {MatchSeconds} s of being provoked; nothing to measure\n" + sb);
            Assert.IsTrue(seen.ContainsKey("KaijuMeleeWindup"), $"the provoked Kaiju never wound up a claw in {MatchSeconds} s\n" + sb);
            foreach (KeyValuePair<string, Tally> kv in _tally)
            {
                Tally y = kv.Value;
                bool kaiju = kv.Key == "Kaiju";
                if (y.Windows == 0) continue;
                double share = y.Frozen / (double)y.Windows;
                if (kaiju ? y.Frozen > 0 : share > MaxFrozenShare)
                    bad.Add($"{kv.Key}: {y.Frozen} of {y.Windows} moving windows had frozen bones (least turn {y.WorstTurn:0.0} deg): it glides");
                    // The Kaiju's foot slide is judged on its fixed route (TheKaijuWalksAFixedRouteWithoutSliding): how far it
                // happens to walk in a live match is noise (2.3 to 2.9 u of planted travel over five runs). Here it only has
                // to animate and react.
                if (kaiju) continue;
                double slide = y.BodyTravel > 2 ? y.FootTravel / y.BodyTravel : 0;
                if (slide > (kaiju ? KaijuSlideLimit : FighterSlideLimit))
                    bad.Add($"{kv.Key}: the planted foot slides {slide:0.00} u per u travelled (limit {(kaiju ? KaijuSlideLimit : FighterSlideLimit)})");
            }
            Assert.Greater(ka.Steps, 0, "the walking Kaiju raised no footfall from its clip contacts\n" + sb);
            Assert.IsEmpty(bad, string.Join("\n", bad) + "\n" + sb);
        }

        static void Count(Dictionary<string, int> d, string k) => d[k] = d.TryGetValue(k, out int n) ? n + 1 : 1;

        void Sample(World w, KaijuAnimator ka)
        {
            for (int i = 0; i < w.ActorCount; i++)
            {
                Transform m = _w.ActorModel(i);
                // Ground speed from the drawn displacement (a fighter running into a wall has velocity but goes nowhere).
                double sp = Math.Sqrt((w.X[i] - w.PrevX[i]) * (w.X[i] - w.PrevX[i]) + (w.Z[i] - w.PrevZ[i]) * (w.Z[i] - w.PrevZ[i])) * w.Config.SimHz;
                string label = i == 0 ? "Player " + w.Actors[i].Cls : w.Actors[i].Cls.ToString();
                Step(i, m, label, sp, "toes.l", "toes.r");
            }
            Transform km = _w.KaijuModel();
            Kaiju k = w.Kaiju;
            double ksp = Math.Sqrt((k.X - k.PrevX) * (k.X - k.PrevX) + (k.Z - k.PrevZ) * (k.Z - k.PrevZ)) * w.Config.SimHz;
            Step(-2, km, "Kaiju", ksp, "Foot_L", "Foot_R");
        }

        void Step(int id, Transform model, string label, double speed, string footL, string footR)
        {
            _tracks.TryGetValue(id, out Track tr);
            if (model == null || speed < MoveSpeed)
            {
                if (tr != null) tr.Ticks = 0;
                return;
            }
            if (tr == null || tr.Root != model)
            {
                tr = new Track { Root = model, Label = label };
                var list = new List<Transform>();
                foreach (Transform t in model.GetComponentsInChildren<Transform>(false))
                    if (t != model && t.GetComponent<Renderer>() == null) list.Add(t);
                tr.Bones = list.ToArray();
                tr.Start = new Quaternion[tr.Bones.Length];
                tr.Turn = new float[tr.Bones.Length];
                tr.FootL = id == -2 ? KaijuSole(model, "L") : SanityRig.Find(model, footL);
                tr.FootR = id == -2 ? KaijuSole(model, "R") : SanityRig.Find(model, footR);
                tr.Stance = id == -2 ? 0.08f : 0.03f;
                _tracks[id] = tr;
            }
            tr.Label = label;
            if (!_tally.TryGetValue(label, out Tally y)) _tally[label] = y = new Tally();

            int idx = tr.Ticks;
            if (idx == 0)
                for (int b = 0; b < tr.Bones.Length; b++) { tr.Start[b] = tr.Bones[b].localRotation; tr.Turn[b] = 0f; }
            else
                for (int b = 0; b < tr.Bones.Length; b++)
                    tr.Turn[b] = Mathf.Max(tr.Turn[b], Quaternion.Angle(tr.Start[b], tr.Bones[b].localRotation));
            bool feet = tr.FootL != null && tr.FootR != null;
            if (feet)
            {
                tr.PL[idx] = tr.FootL.position;
                tr.PR[idx] = tr.FootR.position;
                tr.PB[idx] = model.position;
                tr.PY[idx] = model.eulerAngles.y;
            }
            tr.Ticks++;
            if (tr.Ticks < Window) return;
            tr.Ticks = 0;
            // The mean of the 5 most-turned bones: one twitching bone does not make a walk.
            float[] s = (float[])tr.Turn.Clone();
            Array.Sort(s);
            float top = 0f;
            int n = Math.Min(5, s.Length);
            for (int q = 0; q < n; q++) top += s[s.Length - 1 - q];
            top = n > 0 ? top / n : 0f;
            y.Windows++;
            if (top < FrozenDeg) y.Frozen++;
            if (top < y.WorstTurn) { y.WorstTurn = top; y.Worst = "(" + label + ")"; }
            // Foot slide over the window (the MotionSanity reading): a foot is planted within Stance of its lowest height in
            // the window, and only consecutive planted samples of the same foot count.
            if (!feet) return;
            PlantedSlide(tr.PL, tr.PR, tr.PB, tr.Stance, out double foot, out double body, tr.PY);
            if (body < 2.0 * Window / 30.0 * 6.0)   // no respawn or teleport inside the window (6 u/s is faster than anyone runs)
            {
                y.FootTravel += foot;
                y.BodyTravel += body;
            }
        }

        /// <summary>Planted-foot travel and the body's travel over the same sample pairs (FacingMotionSanity's definition,
        /// with the stance height a parameter: the Kaiju's ankle bones ride higher than a fighter's toes).</summary>
        public static void PlantedSlide(Vector3[] left, Vector3[] right, Vector3[] body, float stance, out double footTravel, out double bodyTravel,
            float[] yaw = null)
        {
            footTravel = bodyTravel = 0;
            for (int f = 0; f < 2; f++)
            {
                Vector3[] p = f == 0 ? left : right;
                // Heights relative to the body's root (on the ground under the body), not world y: a 30-tick window that crosses
                // a slope or a bridge put the window's lowest world height on one end, and the feet on the other end never
                // read as planted (CI run 43489741589: the Kaiju had 1.2 u of planted travel in 6 moving windows).
                float min = float.PositiveInfinity;
                for (int t = 0; t < p.Length; t++) min = Mathf.Min(min, p[t].y - body[t].y);
                for (int t = 1; t < p.Length; t++)
                {
                    if (p[t].y - body[t].y > min + stance || p[t - 1].y - body[t - 1].y > min + stance) continue;
                    // The planted foot is the LOWER foot: a low swing (the Kaiju lifts its feet about 0.1 u) dips within the
                    // stance band mid-stride and was counted as planted while it travelled at twice the body's speed (CI run
                    // 43487360396 read 1.14 u/u over 2.6 u). Only the foot that bears the weight at both samples counts.
                    Vector3[] o = f == 0 ? right : left;
                    if (p[t].y > o[t].y || p[t - 1].y > o[t - 1].y) continue;
                    // A pivot (the drawn body turning more than 2 degrees in a tick) swings the planted feet round the body:
                    // that is a turn, measured as one, not a glide.
                    if (yaw != null && Mathf.Abs(Mathf.DeltaAngle(yaw[t], yaw[t - 1])) > 2f) continue;
                    Vector3 df = p[t] - p[t - 1], db = body[t] - body[t - 1];
                    footTravel += new Vector2(df.x, df.z).magnitude;
                    bodyTravel += new Vector2(db.x, db.z).magnitude;
                }
            }
        }
    }
}
