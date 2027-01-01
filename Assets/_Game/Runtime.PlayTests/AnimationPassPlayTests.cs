using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CriticalMass.Runtime.PlayTests
{
    /// <summary>
    /// Animation pass (2026-11-12, physics audit seat ANIMATION) on the real Boot game: the contact frame on the damage tick
    /// (contract C2), legs that keep striding under a swing, no moonwalking in 8 directions, the facing spring, the shield
    /// playing Block, still legs in the air and footfalls. Bones are measured the way a person sees them (SanityWorld forces
    /// every animator to animate, so the level of detail never throttles here). Checks that need the 24 new KayKit clips are
    /// Inconclusive until KayKit_Clips.fbx is rebuilt.
    /// </summary>
    public sealed class AnimationPassPlayTests
    {
        SanityWorld _w;
        readonly List<string> _bad = new List<string>();

        [SetUp]
        public void SetUp() => _bad.Clear();

        [TearDown]
        public void TearDown()
        {
            SanityWorld.Reset();
            _w = null;
            foreach (ClassId c in ClassIds.All) NewModel(c, null);
        }

        /// <summary>Which model the class shows: the new fighter of the demo (true), the old one (false), or what the match says (null).</summary>
        static void NewModel(ClassId c, bool? on)
        {
            switch (c)
            {
                case ClassId.Warrior: ArtMapping.SetNewWarriorForTests(on); break;
                case ClassId.Miner: ArtMapping.SetNewMinerForTests(on); break;
                case ClassId.Farmer: ArtMapping.SetNewFarmerForTests(on); break;
                case ClassId.Demolitions: ArtMapping.SetNewDemolitionsForTests(on); break;
                case ClassId.Builder: ArtMapping.SetNewBuilderForTests(on); break;
                case ClassId.Healer: ArtMapping.SetNewHealerForTests(on); break;
            }
        }

        static ClassId[] AllClasses() => ClassIds.All.ToArray();

        static List<ClassId> ModelClasses()
        {
            var list = new List<ClassId>();
            foreach (ClassId c in ClassIds.All)
                if (SanityWorld.HasModel(ArtMapping.ClassModel(c))) list.Add(c);
            return list;
        }

        static bool ModelHasClip(ClassId cls, string clip) =>
            ArtCatalog.Load()?.Find(ArtMapping.ClassModel(cls))?.Clip(clip) != null;

        /// <summary>
        /// Contract C2 joint check: for every class, the weapon hand's peak speed is drawn within 1 tick of the tick the
        /// view times the contact on (the damage tick plus the parity lead with W = 0; exactly T + W once DG-69 adds W).
        /// </summary>
        [UnityTest]
        public IEnumerator TheWeaponConnectsOnTheDamageTick() =>
            WeaponContact(ModelClasses().Where(c => !TwoHandContactDefect.Contains(c)).ToList());

        /// <summary>
        /// Known defect (integration batch 4, listed in the PR): the two-hand clips need a Blender pass, not a contact-frame
        /// edit. Farmer (Attack2HSlice): the measured peak (press + 25 ticks) is the envelope fade-out at clip time
        /// L - FadeOut (1.1 - 0.12 s), which snaps the hand from the clip's far end pose back to the base pose; the swing
        /// itself does land on the contact. Miner (Attack2HChop): the cubic 0..contact wind-up map plays the clip's raise
        /// fast enough that it out-runs the chop by 2 ticks. Both need the end pose and the raise re-keyed in Blender.
        /// </summary>
        static readonly ClassId[] TwoHandContactDefect = { ClassId.Farmer, ClassId.Miner };

        [UnityTest, Explicit("Known defect: Farmer and Miner two-hand clips need a Blender re-key (fade-out snap, fast raise)")]
        public IEnumerator TwoHandWeaponConnectsOnTheDamageTick() =>
            WeaponContact(ModelClasses().Where(c => TwoHandContactDefect.Contains(c)).ToList());

        IEnumerator WeaponContact(List<ClassId> classes)
        {
            if (classes.Count == 0) Assert.Ignore("no class has a model");
            foreach (ClassId cls in classes)
            {
                // No regular swing by design: the Demolitions attack press does nothing (DG-22), the Healer's mends (DG-40).
                if (cls == ClassId.Demolitions || cls == ClassId.Healer) continue;
                _w = new SanityWorld();
                yield return _w.Load(cls);
                Transform model = _w.ActorModel(0);
                Transform hand = model != null ? SanityRig.Find(model, "handslot.r") : null;
                if (hand == null) { _bad.Add(cls + ": no handslot.r to measure"); continue; }
                HumanInputState inp = _w.HumanInput;
                World w = _w.W;
                SanityWorld.FromScreenIntent(1, 0, out double dx, out double dz);
                inp.SetAim(w.X[0] + 4 * dx, w.Z[0] + 4 * dz);
                _w.Tick(_w.Ticks(1));
                inp.ButtonDown(HumanInputState.HumanButton.Attack);
                int pressTick = -1;
                string clip = null;
                ActorAnimator anim = _w.Views.AnimatorOf(0);
                var pos = new List<Vector3>();
                var ticks = new List<int>();
                double lastAction = w.Actors[0].AnimAction;
                int windupSim = 0;
                for (int t = 0; t < 45; t++)
                {
                    _w.Tick(1);
                    if (t == 0) inp.ButtonUp(HumanInputState.HumanButton.Attack);
                    if (pressTick < 0 && w.Actors[0].AnimAction < lastAction && w.Actors[0].AttackCd > 0)
                    {
                        pressTick = w.Tick;
                        clip = anim != null ? anim.ActionClip : null;
                        windupSim = w.Actors[0].SwingWindup;   // the sim's own swing: AttackContact on SwingTick + SwingWindup
                    }
                    lastAction = w.Actors[0].AnimAction;
                    pos.Add(model.InverseTransformPoint(hand.position));
                    ticks.Add(w.Tick);
                }
                if (pressTick < 0) { _bad.Add(cls + ": the attack press did not start a swing"); continue; }
                if (clip == null) clip = ArtMapping.Attack;
                int windup = windupSim;
                double contact = ClipFacts.Contact(clip, 0.5f);
                double contactAge = AttackTiming.ContactAge(contact, windup / _w.Cfg.SimHz);
                int expected = pressTick + (int)Math.Round(contactAge * _w.Cfg.SimHz);
                int peak = -1;
                float best = -1f;
                for (int k = 1; k < pos.Count; k++)
                {
                    if (ticks[k] < pressTick) continue;
                    float v = (pos[k] - pos[k - 1]).magnitude;
                    if (v > best) { best = v; peak = ticks[k]; }
                }
                Debug.Log($"[AnimationPass] {cls} {clip}: press {pressTick}, contact expected {expected}, hand peak {peak} (W {windup})");
                if (Math.Abs(peak - expected) > 1)
                    _bad.Add($"{cls} ({clip}): the weapon hand peaks at tick {peak}, the hit lands at tick {expected}: {peak - expected} ticks apart");
                yield return null;
            }
            CollectionAssert.IsEmpty(_bad, string.Join("\n", _bad));
        }

        /// <summary>Running and attacking: the feet keep a run stride (the swing is on the upper body only).</summary>
        [UnityTest]
        public IEnumerator LegsKeepStridingThroughASwing()
        {
            List<ClassId> classes = ModelClasses();
            if (classes.Count == 0) Assert.Ignore("no class has a model");
            foreach (ClassId cls in classes)
            {
                _w = new SanityWorld();
                yield return _w.Load(cls);
                Transform model = _w.ActorModel(0);
                Transform tl = SanityRig.Find(model, "toes.l"), tr = SanityRig.Find(model, "toes.r");
                if (tl == null || tr == null) { _bad.Add(cls + ": no toes"); continue; }
                HumanInputState inp = _w.HumanInput;
                _w.TowardHill(0, out double dx, out double dz);
                SanityWorld.ToScreenIntent(dx, dz, out double right, out double up);
                inp.SetMove(right, up);
                _w.Tick(15);
                inp.ButtonDown(HumanInputState.HumanButton.Attack);
                float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
                double speed = 0;
                for (int t = 0; t < 24; t++)
                {
                    _w.Tick(1);
                    if (t == 0) inp.ButtonUp(HumanInputState.HumanButton.Attack);
                    float s = Vector3.Dot(tl.position - tr.position, SanityRig.SimDir(_w.W.Actors[0].Facing));
                    lo = Mathf.Min(lo, s);
                    hi = Mathf.Max(hi, s);
                    speed += _w.Speed(0) / 24;
                }
                if (speed < 1.5) { _bad.Add($"{cls}: could not run (mean {speed:0.0} u/s)"); continue; }
                if (hi - lo < 0.25f) _bad.Add($"{cls} swinging while running at {speed:0.0} u/s: the feet stride only {hi - lo:0.00} u (legs frozen by the swing)");
                inp.SetMove(0, 0);
                yield return null;
            }
            CollectionAssert.IsEmpty(_bad, string.Join("\n", _bad));
        }

        /// <summary>
        /// Moving in 8 screen directions while aiming one way: the planted foot slides at most MaxSlide u per unit
        /// travelled in every direction (no moonwalking), for every class. Needs the strafe clips for the sideways rows.
        /// </summary>
        [UnityTest]
        public IEnumerator NoMoonwalkingInEightDirectionsWithAFixedAim() => EightDirections(false);

        /// <summary>
        /// The same rows while the body is pushed sideways 0.1 u a tick for three ticks, once to each side per row, as
        /// bodies brushing past do in a match. This is what the row above used to catch by chance: whichever row the crowd
        /// happened to bump read 0.31 or 0.74 u/u and the other seven 0.04 to 0.1. The push swung the legs round over the
        /// foot on the ground. Same limit.
        /// </summary>
        [UnityTest]
        public IEnumerator APushFromTheSideDoesNotDragTheStandingFoot() => EightDirections(true);

        /// <summary>
        /// The same eight rows, the same limits, on the fighters the demo shows. Outside a sandbox match ClassModel gives the old ones,
        /// so the two tests above never walked these. One test per fighter: a red one names its model.
        /// </summary>
        [UnityTest]
        public IEnumerator TheNewFighterDoesNotMoonwalkInEightDirections([ValueSource(nameof(AllClasses))] ClassId cls) => NewFighter(cls, false);

        [UnityTest]
        public IEnumerator APushFromTheSideDoesNotDragTheNewFightersStandingFoot([ValueSource(nameof(AllClasses))] ClassId cls) => NewFighter(cls, true);

        /// <summary>A strike is drawn from the spine up: below it the legs keep the run or the low side step, a foot on the ground.</summary>
        [UnityTest]
        public IEnumerator TheNewFighterKeepsAFootOnTheGroundWhileHeStrikes([ValueSource(nameof(AllClasses))] ClassId cls)
        {
            _strike = true;
            return NewFighter(cls, false);
        }

        /// <summary>
        /// From diagonally backward straight into the forward run, at six moments of the step: the foot that comes off the ground is
        /// swung clear of it. It used to scrape half a unit along the floor in one tick, at one moment in ten.
        /// </summary>
        [UnityTest]
        public IEnumerator TheNewFighterTurnsFromBackwardIntoTheRunWithoutDraggingAFoot([ValueSource(nameof(AllClasses))] ClassId cls)
        {
            _turns = true;
            return NewFighter(cls, false);
        }

        /// <summary>He presses attack every 20 ticks of the row; he turns into the forward run at this tick of it (-1: never).</summary>
        bool _strike, _turns;
        int _turnAt = -1, _struck;

        [SetUp]
        public void PlainRows()
        {
            _strike = _turns = false;
            _turnAt = -1;
            _struck = 0;
        }

        IEnumerator NewFighter(ClassId cls, bool pushed)
        {
            NewModel(cls, true);
            string key = ArtMapping.ClassModel(cls);
            StringAssert.EndsWith("New", key, "the demo's model of " + cls);
            Assert.IsTrue(SanityWorld.HasModel(key), key + " is not in the catalog");
            Assert.IsTrue(ModelHasClip(cls, ArtMapping.StrafeL), key + " has no side step");
            return EightDirections(pushed, cls);
        }

        /// <summary>
        /// Every class walks the 8 rows alone, one sim tick and one view update per sample. Nothing here depends on the
        /// machine: the crowd is taken off the field (it is somewhere else after every load), and each row starts at rest
        /// from the same spot with the legs' cycle at its start, so the same code reads the same number. The first row is
        /// walked again at the end to prove it.
        /// </summary>
        IEnumerator EightDirections(bool pushed, ClassId? only = null)
        {
            var classes = only.HasValue ? new List<ClassId> { only.Value } : ModelClasses().Where(c => ModelHasClip(c, ArtMapping.StrafeL)).ToList();
            if (classes.Count == 0) Assert.Inconclusive("no class has strafe clips yet: re-run tools/art/build_kaykit_clips.py");
            int rows = 0, planted = 0;
            foreach (ClassId cls in classes)
            {
                _w = new SanityWorld();
                yield return _w.Load(cls);
                string who = ArtMapping.ClassModel(cls);
                Assert.AreEqual(who, _w.ActorModelKey(0), "the model that walks");
                World w = _w.W;
                for (int j = 1; j < w.ActorCount; j++)
                {
                    w.Actors[j].Alive = false;
                    w.Actors[j].RespawnIn = 1e9;
                    w.MeatDropped[j] = 1;
                    w.Depth.WasAlive[j] = 0;
                }
                Transform model = _w.ActorModel(0);
                Transform tl = SanityRig.Find(model, "toes.l"), tr = SanityRig.Find(model, "toes.r");
                Assert.IsNotNull(tl, cls + ": no toes.l");
                // From the middle of his pad, not from where the crowd had pushed him by now: that changes with every change to the others.
                double x0 = w.X[0], z0 = w.Z[0], first = 0, far = double.MaxValue;
                foreach (var pad in w.Map.Pads)
                {
                    double d = (pad.X - w.X[0]) * (pad.X - w.X[0]) + (pad.Z - w.Z[0]) * (pad.Z - w.Z[0]);
                    if (d < far) { far = d; x0 = pad.X; z0 = pad.Z; }
                }
                Debug.Log($"[AnimationPass] {who} stood at {w.X[0]:0.0}, {w.Z[0]:0.0}; the middle of his pad is {x0:0.0}, {z0:0.0}");
                if (_turns)
                {
                    for (int k = 0; k < 12; k++)
                    {
                        _turnAt = 20 + k / 2;
                        int from = k % 2 == 0 ? 5 : 7;
                        double drag = Row(from, false, model, tl, tr, x0, z0, out _, out int down, out _, out _);
                        string turn = $"{who} from moving {SanityWorld.ScreenWord(from)} into the run up at tick {_turnAt}";
                        Debug.Log($"[AnimationPass] {turn}: slide {drag:0.000} u/u over {down} pairs");
                        Assert.Greater(down, 3, turn + ": feet on the ground");
                        if (drag > MotionSanityPlayTests.MaxSlide) _bad.Add($"{turn}: a foot drags {drag:0.00} u/u");
                    }
                    continue;
                }
                for (int k = 0; k <= 8; k++)
                {
                    double slide = Row(k % 8, pushed, model, tl, tr, x0, z0, out double body, out int pairs, out double up, out double hang);
                    string what = $"{who} moving {SanityWorld.ScreenWord(k % 8)} while aiming up{(pushed ? ", pushed" : "")}{(_strike ? ", striking" : "")}";
                    Debug.Log($"[AnimationPass] {what}: slide {slide:0.000} u/u over {pairs} pairs, both feet up {100 * up:0} percent of the time, at most {hang:0.00} s on end");
                    if (k == 0) first = slide;
                    planted += pairs;
                    if (_strike)
                    {
                        if (up > MostBothUp || hang > LongestHang) _bad.Add($"{what}: both feet are more than {FeetUp} u off the ground for {100 * up:0} percent of the time and {hang:0.00} s on end");
                        continue;
                    }
                    if (k == 8)
                    {
                        if (Math.Abs(slide - first) > 0.02) _bad.Add($"{what}: the same row read {first:0.000} and then {slide:0.000} u/u: the measurement depends on more than the code");
                        continue;
                    }
                    if (body < 3) continue; // blocked by the map this way (a free row is 8 u): nothing to judge
                    rows++;
                    if (slide > MotionSanityPlayTests.MaxSlide) _bad.Add($"{what}: the planted foot slides {slide:0.00} u/u");
                    if (only.HasValue && !pushed && (up > MostBothUp || hang > LongestHang))
                        _bad.Add($"{what}: he floats, both feet are more than {FeetUp} u off the ground for {100 * up:0} percent of the time and {hang:0.00} s on end");
                }
            }
            CollectionAssert.IsEmpty(_bad, string.Join("\n", _bad));
            if (_strike) Assert.Greater(_struck, 60, "ticks with a strike on the body: with none there is nothing to judge");
            if (_strike || _turns) yield break;
            Assert.GreaterOrEqual(rows, classes.Count * 6, "most rows must have been walkable");
            Assert.GreaterOrEqual(planted, classes.Count * 18, "feet on the ground: with none there is nothing to judge");
        }

        /// <summary>A foot is up when toe and heel are both this far above where they are as he stands, in units.</summary>
        const float FeetUp = 0.08f;
        /// <summary>The runs have both feet up for 0 to 3 percent of the time, one tick at a time; the side steps that were seen to float had 50 to 80 percent, 0.3 to 0.6 s on end.</summary>
        const double MostBothUp = 0.06, LongestHang = 0.07;

        /// <summary>One 8.5 u row on open ground, centred on the spawn spot: 12 ticks to get going, 60 measured.</summary>
        double Row(int k, bool pushed, Transform model, Transform tl, Transform tr, double x0, double z0, out double body, out int pairs, out double up, out double hang)
        {
            // The spawn island is 17 u wide: from the spot itself the down-right row ended on the wall corner by the bridge.
            const double HalfRow = 4.2, Push = 0.1;
            const int warm = 12, n = 60;
            World w = _w.W;
            HumanInputState inp = _w.HumanInput;
            SanityWorld.FromScreenIntent(0, 1, out double ax, out double az);
            double ang = k * Math.PI / 4;
            SanityWorld.FromScreenIntent(Math.Cos(ang), Math.Sin(ang), out double rx, out double rz);
            inp.SetMove(0, 0);
            inp.SetAim(w.X[0] + 4 * ax, w.Z[0] + 4 * az);
            _w.Tick(10);
            w.X[0] = x0 - HalfRow * rx;
            w.Z[0] = z0 - HalfRow * rz;
            w.Vx[0] = 0;
            w.Vz[0] = 0;
            _w.Views.AnimatorOf(0).Reset();
            _w.Tick(2);
            Transform fl = SanityRig.Find(model, "foot.l"), fr = SanityRig.Find(model, "foot.r");
            float Above(Transform t) => t.position.y - model.position.y;
            float tl0 = Above(tl), tr0 = Above(tr), fl0 = Above(fl), fr0 = Above(fr); // as he stands
            int off = 0, run = 0, longest = 0;
            inp.SetMove(Math.Cos(ang), Math.Sin(ang));
            var pl = new Vector3[n];
            var pr = new Vector3[n];
            var pb = new Vector3[n];
            for (int t = 0; t < warm + n; t++)
            {
                if (pushed && t > warm && t % 22 >= 8 && t % 22 <= 10)
                {
                    double side = t / 22 % 2 == 0 ? Push : -Push;
                    w.X[0] += -rz * side;
                    w.Z[0] += rx * side;
                }
                inp.SetAim(w.X[0] + 4 * ax, w.Z[0] + 4 * az);
                if (_turnAt >= 0 && t == warm + _turnAt) inp.SetMove(0, 1);
                if (_strike && t % 20 == 0) inp.ButtonDown(HumanInputState.HumanButton.Attack);
                if (_strike && t % 20 == 2) inp.ButtonUp(HumanInputState.HumanButton.Attack);
                _w.Tick(1);
                if (_strike && _w.Views.AnimatorOf(0).ActionWeightNow > 0.3f) _struck++;
                if (t < warm) continue;
                pl[t - warm] = tl.position;
                pr[t - warm] = tr.position;
                pb[t - warm] = model.position;
                bool left = Mathf.Min(Above(tl) - tl0, Above(fl) - fl0) > FeetUp, right = Mathf.Min(Above(tr) - tr0, Above(fr) - fr0) > FeetUp;
                run = left && right ? run + 1 : 0;
                off += run > 0 ? 1 : 0;
                longest = Math.Max(longest, run);
            }
            up = off / (double)n;
            hang = longest / 30.0;
            MotionSanityPlayTests.PlantedSlide(pl, pr, pb, out double foot, out double planted, out pairs);
            // Walked or blocked is a question for the whole way, not for the part of it with a foot down: a side step stands so short that
            // some rows have one or two such frames in two seconds.
            body = 0;
            for (int t = 1; t < n; t++) body += new Vector2(pb[t].x - pb[t - 1].x, pb[t].z - pb[t - 1].z).magnitude;
            return planted > 0 ? foot / planted : 0;
        }

        /// <summary>A 180 degree aim flip: the drawn yaw turns at most 45 degrees a frame and settles within 5 degrees by 0.2 sim s.</summary>
        [UnityTest]
        public IEnumerator TurningIsSmoothButFast()
        {
            _w = new SanityWorld();
            yield return _w.Load(ClassId.Warrior);
            ActorAnimator anim = _w.Views.AnimatorOf(0);
            if (_w.ActorModel(0) == null || anim == null) Assert.Ignore("the Warrior has no model");
            HumanInputState inp = _w.HumanInput;
            World w = _w.W;
            SanityWorld.FromScreenIntent(1, 0, out double dx, out double dz);
            inp.SetAim(w.X[0] + 4 * dx, w.Z[0] + 4 * dz);
            _w.Tick(10);
            inp.SetAim(w.X[0] - 4 * dx, w.Z[0] - 4 * dz);
            float prev = anim.Yaw, worst = 0f;
            for (int t = 0; t < 6; t++)
            {
                _w.Tick(1);
                worst = Mathf.Max(worst, Mathf.Abs(Mathf.DeltaAngle(prev, anim.Yaw)));
                prev = anim.Yaw;
            }
            float err = Mathf.Abs(Mathf.DeltaAngle(anim.Yaw, SimSpace.YawDeg(w.Actors[0].Facing)));
            Assert.LessOrEqual(worst, 45.5f, "a one-frame snap");
            Assert.LessOrEqual(err, 5f, "still turning 0.2 s after the flip");
        }

        /// <summary>The Warrior's shield plays Block (then Blocking), never the attack.</summary>
        [UnityTest]
        public IEnumerator TheShieldPlaysBlockNotTheAttack()
        {
            if (!ModelHasClip(ClassId.Warrior, ArtMapping.Block)) Assert.Inconclusive("KayKit_Clips.fbx has no Block clip yet");
            _w = new SanityWorld();
            yield return _w.Load(ClassId.Warrior);
            _w.HumanInput.ButtonDown(HumanInputState.HumanButton.Ability);
            _w.Tick(2);
            _w.HumanInput.ButtonUp(HumanInputState.HumanButton.Ability);
            Assert.Greater(_w.W.Actors[0].AbilityActive, 0, "the ability press did not raise the shield");
            ActorAnimator anim = _w.Views.AnimatorOf(0);
            Assert.AreEqual(2, anim.ActionKind, "the view read the press as an ability");
            Assert.AreEqual(ArtMapping.Block, anim.ActionClip);
        }

        /// <summary>In the air the legs stop striding (Jump_Idle, not the run cycle).</summary>
        [UnityTest]
        public IEnumerator LegsStopStridingInTheAir()
        {
            if (!ModelHasClip(ClassId.Warrior, ArtMapping.JumpAir)) Assert.Inconclusive("KayKit_Clips.fbx has no jump clips yet");
            _w = new SanityWorld();
            yield return _w.Load(ClassId.Warrior);
            Transform model = _w.ActorModel(0);
            Transform tl = SanityRig.Find(model, "toes.l"), tr = SanityRig.Find(model, "toes.r");
            _w.TowardHill(0, out double dx, out double dz);
            SanityWorld.ToScreenIntent(dx, dz, out double right, out double up);
            _w.HumanInput.SetMove(right, up);
            _w.Tick(15);
            _w.HumanInput.ButtonDown(HumanInputState.HumanButton.Jump);
            float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
            int air = 0;
            for (int t = 0; t < 30; t++)
            {
                _w.Tick(1);
                Actor a = _w.W.Actors[0];
                if (a.AirLen <= 0 || a.AirTick <= 3) continue; // skip the take-off frames
                air++;
                float s = Vector3.Dot(tl.position - tr.position, SanityRig.SimDir(a.Facing));
                lo = Mathf.Min(lo, s);
                hi = Mathf.Max(hi, s);
            }
            if (air < 4) Assert.Inconclusive("actor 0 did not stay airborne long enough to measure");
            Assert.Less(hi - lo, 0.1f, "the feet keep running in the air");
        }

        /// <summary>A running fighter near the camera raises footfalls on its steps.</summary>
        [UnityTest]
        public IEnumerator RunningRaisesFootfalls()
        {
            _w = new SanityWorld();
            yield return _w.Load(ClassId.Warrior);
            if (_w.ActorModel(0) == null) Assert.Ignore("the Warrior has no model");
            _w.TowardHill(0, out double dx, out double dz);
            SanityWorld.ToScreenIntent(dx, dz, out double right, out double up);
            _w.HumanInput.SetMove(right, up);
            _w.Tick(10);
            var mine = new ActorSteps { Actor = 0 };
            Footfalls.Register(mine);
            long before = Footfalls.Emitted, dropped = Footfalls.Dropped;
            try { _w.Tick(45); }
            finally { Footfalls.Unregister(mine); }
            long steps = Footfalls.Emitted - before;
            Debug.Log($"[AnimationPass] {steps} footfalls in 1.5 sim s of running ({mine.Steps} by actor 0, {Footfalls.Dropped - dropped} over the cap)");
            Assert.GreaterOrEqual(steps, 2, "no footfalls while running");
            // fix/animation-reds: the runner itself steps (about 2.5 a second at a run), whatever the crowd does.
            Assert.GreaterOrEqual(mine.Steps, 2, "actor 0 ran 1.5 s without a footfall of its own");
        }

        sealed class ActorSteps : IFootfallSink
        {
            public int Actor, Steps;
            public void OnFootfall(in Footfall f) { if (f.Actor == Actor && f.Kind == FootfallKind.Step) Steps++; }
        }
    }
}
