using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CameraView = CriticalMass.Runtime.Camera.CameraView;
using GroundView = CriticalMass.Runtime.Camera.GroundView;

namespace CriticalMass.Runtime.PlayTests.Demo
{
    /// <summary>
    /// The six new fighters in a demo match, as the player sees them (FacingSanityPlayTests walks the old models of a plain match):
    /// whoever aims left points left, chest at once and feet within a tenth of a second, standing, walking and right after a change of
    /// camera (F5); and who turns and strikes on one and the same tick strikes there.
    /// </summary>
    public sealed class NewFighterFacingPlayTests
    {
        /// <summary>FacingSanityPlayTests' limits for the feet (degrees) and the striking hand (u); the chest may not lag at all: half of it.</summary>
        const float Feet = 30f, Chest = 15f, Ahead = 0.15f;

        SanityWorld _w;
        readonly List<string> _bad = new List<string>();
        Quaternion _chestRest;
        double _aimX, _aimZ;

        static ClassId[] AllClasses() => ClassIds.All.ToArray();

        [SetUp]
        public void SetUp() => _bad.Clear();

        [TearDown]
        public void TearDown()
        {
            GroundView.ViewOverride = null;
            SanityWorld.Reset();
            _w = null;
        }

        IEnumerator Demo(ClassId cls)
        {
            GroundView.ViewOverride = CameraView.TopDown;
            MatchSetupChoice c = MatchSetupChoice.Default;
            c.Team = TeamId.Azure;
            c.Class = cls;
            GameFlow.QueueMatch(PlayModes.ToChoice(MatchMode.Sandbox, c, 5), SanityWorld.SanitySeed);
            _w = new SanityWorld();
            yield return _w.Load();
            Assert.IsTrue(DemoHooks.On(_w.W), "a demo match");
            Assert.AreEqual(cls, _w.W.Actors[0].Cls);
            StringAssert.EndsWith("New", ArtMapping.ClassModel(cls), "the demo's model of " + cls);
            Assert.IsNotNull(Bone("chest"), "the new " + cls + " is drawn");
        }

        Transform Bone(string name) => SanityRig.Find(_w.ActorModel(0), name);

        void Aim(double angle)
        {
            World w = _w.W;
            SanityWorld.FromScreenIntent(Math.Cos(angle), Math.Sin(angle), out double dx, out double dz);
            _aimX = w.X[0] + 4 * dx;
            _aimZ = w.Z[0] + 4 * dz;
            _w.HumanInput.SetAim(_aimX, _aimZ);
        }

        void Run(double angle, int ticks)
        {
            for (int t = 0; t < ticks; t++) { Aim(angle); _w.Tick(1); }
        }

        /// <summary>The chest's turn against the sim's facing while he stands at rest: a stance is not square, and is no fault.</summary>
        void Rest()
        {
            Aim(0);
            Run(0, 20);
            _chestRest = Quaternion.Inverse(Quaternion.LookRotation(SanityRig.SimDir(_w.W.Actors[0].Facing))) * Bone("chest").rotation;
        }

        /// <summary>Degrees the chest is turned right of the sim's facing, against his stance at rest.</summary>
        float ChestTurn()
        {
            Vector3 chest = Bone("chest").rotation * Quaternion.Inverse(_chestRest) * Vector3.forward;
            chest.y = 0f;
            return Vector3.SignedAngle(SanityRig.SimDir(_w.W.Actors[0].Facing), chest.normalized, Vector3.up);
        }

        /// <summary>The chest at a point of the stride, between the two samples on either side of it (phase, degrees).</summary>
        static float At(List<Vector2> stride, float phase)
        {
            Vector2 before = default, after = default;
            float b = 2f, a = 2f;
            foreach (Vector2 s in stride)
            {
                float back = Mathf.Repeat(phase - s.x, 1f), on = Mathf.Repeat(s.x - phase, 1f);
                if (back < b) { b = back; before = s; }
                if (on < a) { a = on; after = s; }
            }
            return b + a < 1e-5f ? before.y : Mathf.Lerp(before.y, after.y, b / (b + a));
        }

        /// <summary>
        /// Running, the chest swings with the stride, 16 degrees to either side and turned towards the way he runs: that is the run, and no
        /// lag. So the chest 4 ticks after a turn is held against the same run at the same point of its stride once the aim has long stood.
        /// </summary>
        void WalkAndAim(ClassId cls)
        {
            _w.TowardHill(0, out double hx, out double hz);   // open ground
            double right = hx * HumanInputState.ScreenRightX + hz * HumanInputState.ScreenRightZ, up = hx * HumanInputState.ScreenUpX + hz * HumanInputState.ScreenUpZ;
            double way = Math.Atan2(up, right);
            ActorAnimator anim = _w.Views.AnimatorOf(0);
            _w.HumanInput.SetMove(Math.Cos(way), Math.Sin(way));
            Run(way, 12);
            var turned = new List<Vector3>();   // side, phase, chest
            var settled = new[] { new List<Vector2>(), new List<Vector2>() };
            for (int k = 0; k < 4; k++)
            {
                int side = k % 2;
                double to = way + (side == 0 ? 1 : -1) * Math.PI / 3;
                Run(to, 1);
                float first = ChestTurn();
                Run(to, 3);
                CheckSim(cls + " walking, aiming " + k);
                turned.Add(new Vector3(side, (float)anim.Phase, ChestTurn()));
                if (k > 1) continue;
                Run(to, 12);
                for (int t = 0; t < 20; t++)
                {
                    Run(to, 1);
                    settled[side].Add(new Vector2((float)anim.Phase, ChestTurn()));
                }
                Assert.Greater(anim.Speed, 2.0, cls + " runs freely");
                // one tick after a turn of 120 degrees he cannot be round yet: the measure has to see that
                if (k == 1) Assert.Greater(settled[1].Min(s => Mathf.Abs(Mathf.DeltaAngle(s.y, first))), Chest, "the measure sees a chest that is not there yet");
            }
            string line = "";
            for (int k = 0; k < turned.Count; k++)
            {
                float lag = Mathf.DeltaAngle(At(settled[(int)turned[k].x], turned[k].y), turned[k].z);
                line += $" {lag:0.0}";
                if (Mathf.Abs(lag) > Chest) _bad.Add($"{cls} walking, aiming {k}: the chest is {lag:0} degrees away from where the same run has it on a steady aim");
            }
            Debug.Log($"[Facing] {cls} running, 4 ticks after each turn of the aim, chest against the settled run:{line}; its sway left {settled[0].Min(s => s.y):0}..{settled[0].Max(s => s.y):0}, right {settled[1].Min(s => s.y):0}..{settled[1].Max(s => s.y):0}");
            _w.HumanInput.SetMove(0, 0);
        }

        /// <summary>He runs sideways to his aim and stops: the feet go where he will stand, not along with the side step that fades out.</summary>
        void StopAndAim(ClassId cls)
        {
            _w.TowardHill(0, out double hx, out double hz);
            double right = hx * HumanInputState.ScreenRightX + hz * HumanInputState.ScreenRightZ, up = hx * HumanInputState.ScreenUpX + hz * HumanInputState.ScreenUpZ;
            double way = Math.Atan2(-up, -right);   // back the way he came
            for (int k = 0; k < 4; k++)
            {
                double side = way + (k % 2 == 0 ? 1 : -1) * Math.PI / 3;
                _w.HumanInput.SetMove(Math.Cos(way), Math.Sin(way));
                Run(side, 9 + 2 * k);
                _w.HumanInput.SetMove(0, 0);
                Run(side, _w.Ticks(_w.Cfg.Movement.BrakeSeconds) + 2);
                double to = side + (k < 2 ? 1 : -1) * Math.PI / 4;
                Run(to, 3);
                // Both feet when both lie flat, else the hips: one foot alone says how he sets that foot (the Healer's right one stands 30 degrees out).
                string cue = "both feet";
                if (!FlatFeet(out Vector3 front)) { Assert.IsTrue(SanityRig.TrySideFront(_w.ActorModel(0), out front)); cue = "hip line"; }
                float err = SanityRig.AngleDeg(front, SanityRig.SimDir(_w.W.Actors[0].Facing));
                if (err > Feet) _bad.Add($"{cls} stopping from a side step, aiming {k}: the front ({cue}) points {err:0} degrees away from the aim {FacingSanityPlayTests.PoseDiag(_w, 0)}");
            }
        }

        bool FlatFeet(out Vector3 front)
        {
            Vector3 l = Bone("toes.l").position - Bone("foot.l").position, r = Bone("toes.r").position - Bone("foot.r").position;
            Vector3 fl = new Vector3(l.x, 0f, l.z), fr = new Vector3(r.x, 0f, r.z);
            front = (fl + fr).normalized;
            return fl.magnitude >= 0.5f * l.magnitude && fr.magnitude >= 0.5f * r.magnitude;
        }

        void CheckSim(string doing)
        {
            World w = _w.W;
            // The aim is a point, set before the tick moved him: from where he is now it lies up to 2 degrees beside the direction asked for.
            float off = SanityRig.AngleDeg(SanityRig.SimDir(w.Actors[0].Facing), SimSpace.ToWorld(_aimX - w.X[0], 0, _aimZ - w.Z[0]));
            if (off > 2f) _bad.Add($"{doing}: the sim faces {off:0} degrees away from the aim");
        }

        void Check(string doing)
        {
            CheckSim(doing);
            float lag = Mathf.Abs(ChestTurn());
            if (lag > Chest) _bad.Add($"{doing}: the chest points {lag:0} degrees away from the aim {FacingSanityPlayTests.PoseDiag(_w, 0)}");
            if (!SanityRig.TryFront(_w.ActorModel(0), out Vector3 front, out string cue)) return;
            float err = SanityRig.AngleDeg(front, SanityRig.SimDir(_w.W.Actors[0].Facing));
            if (err > Feet) _bad.Add($"{doing}: the front ({cue}) points {err:0} degrees away from the aim {FacingSanityPlayTests.PoseDiag(_w, 0)}");
        }

        [UnityTest]
        public IEnumerator HePointsWhereHeAimsStandingWalkingAndAfterAChangeOfCamera([ValueSource(nameof(AllClasses))] ClassId cls)
        {
            yield return Demo(cls);
            Rest();
            for (int k = 1; k <= 8; k++)
            {
                double to = (k % 3 == 2 ? -k : k) * Math.PI / 2;
                Run(to, 3);
                Check(cls + " standing, aiming " + k);
            }
            WalkAndAim(cls);
            Run(0, 30);
            StopAndAim(cls);
            Run(0, 30);

            foreach (CameraView view in new[] { CameraView.ThirdPerson, CameraView.TopDown })
            {
                double was = _w.W.Actors[0].Facing;
                GroundView.ViewOverride = view;
                yield return null;
                yield return null;
                _w.Tick(1);
                Assert.AreEqual(view, GroundView.ActiveView, "the camera changed");
                Assert.AreEqual(0, Math.Atan2(Math.Sin(_w.W.Actors[0].Facing - was), Math.Cos(_w.W.Actors[0].Facing - was)), 0.02, "a change of camera does not turn him");
                Check(cls + " after the change to " + view);
                Run(Math.PI, 5);   // right round, the longest way: two ticks more than a quarter turn
                Check(cls + " turned round after the change to " + view);
                Run(Math.PI / 2, 3);
                Check(cls + " aiming left after the change to " + view);
                Run(0, 20);
            }
            CollectionAssert.IsEmpty(_bad, string.Join("\n", _bad));
        }

        [UnityTest]
        public IEnumerator WhoTurnsAndStrikesOnOneTickStrikesThere([ValueSource(nameof(AllClasses))] ClassId cls)
        {
            yield return Demo(cls);
            World w = _w.W;
            Actor me = w.Actors[0];
            for (int k = 1; k <= 2; k++)
            {
                Run(0, 90);   // at rest, the last swing long over
                for (int i = 1; i < w.ActorCount; i++) w.Actors[i].Hp = w.Actors[i].MaxHp;   // nobody to mend: the Healer swings
                double to = k == 1 ? Math.PI / 2 : Math.PI;
                int before = me.SwingTick;
                _w.HumanInput.ButtonDown(HumanInputState.HumanButton.Attack);
                Run(to, 1);
                _w.HumanInput.ButtonUp(HumanInputState.HumanButton.Attack);
                for (int t = 0; t < 4 && me.SwingTick == before; t++) Run(to, 1);
                Assert.AreNotEqual(before, me.SwingTick, "the press started a swing");
                Transform hand = WeaponProps.Hand(_w.Views.ModelOf(0)), body = _w.ActorModel(0);
                SanityWorld.FromScreenIntent(Math.Cos(to), Math.Sin(to), out double dx, out double dz);
                Vector3 aim = SimSpace.ToWorld(dx, 0, dz);
                float struck = float.NegativeInfinity;
                int hit = me.SwingTick + me.SwingWindup;
                while (w.Tick < hit + 2)
                {
                    Run(to, 1);
                    if (w.Tick >= hit - 1) struck = Mathf.Max(struck, Vector3.Dot(hand.position - body.position, aim));
                    if (w.Tick == hit) Assert.Less(SanityRig.AngleDeg(SanityRig.SimDir(me.SwingFacing), aim), 2f, "the sim strikes where he aims");
                }
                Debug.Log($"[Facing] {cls} turns {to * 180 / Math.PI:0} degrees and strikes: the weapon hand is {struck:0.00} u out on the aim as it lands");
                if (struck < Ahead) _bad.Add($"{cls} turned {to * 180 / Math.PI:0} degrees and struck: the weapon hand is {struck:0.00} u out on the aim as the blow lands");
            }
            CollectionAssert.IsEmpty(_bad, string.Join("\n", _bad));
        }
    }
}
