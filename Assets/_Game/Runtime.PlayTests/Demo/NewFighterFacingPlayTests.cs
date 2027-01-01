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
            _w.HumanInput.SetAim(w.X[0] + 4 * dx, w.Z[0] + 4 * dz);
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

        void Check(string doing, double angle, bool feet)
        {
            World w = _w.W;
            SanityWorld.FromScreenIntent(Math.Cos(angle), Math.Sin(angle), out double dx, out double dz);
            Vector3 sim = SanityRig.SimDir(w.Actors[0].Facing);
            float off = SanityRig.AngleDeg(sim, SimSpace.ToWorld(dx, 0, dz));
            if (off > 2f) _bad.Add($"{doing}: the sim faces {off:0} degrees away from the aim");
            Vector3 chest = Bone("chest").rotation * Quaternion.Inverse(_chestRest) * Vector3.forward;
            chest.y = 0f;
            float lag = SanityRig.AngleDeg(chest.normalized, sim);
            if (lag > Chest) _bad.Add($"{doing}: the chest points {lag:0} degrees away from the aim {FacingSanityPlayTests.PoseDiag(_w, 0)}");
            if (!feet || !SanityRig.TryFront(_w.ActorModel(0), out Vector3 front, out string cue)) return;
            float err = SanityRig.AngleDeg(front, sim);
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
                Check(cls + " standing, aiming " + k, to, true);
            }
            // Walking up the screen and aiming left and right of it: the legs run along the way he goes, the chest is on the aim.
            _w.HumanInput.SetMove(0, 1);
            Run(Math.PI / 2, 12);
            for (int k = 0; k < 4; k++)
            {
                double to = Math.PI / 2 + (k % 2 == 0 ? 1 : -1) * Math.PI / 3;
                Run(to, 4);
                Check(cls + " walking, aiming " + k, to, false);
            }
            _w.HumanInput.SetMove(0, 0);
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
                Check(cls + " after the change to " + view, 0, true);
                Run(Math.PI, 5);   // right round, the longest way: two ticks more than a quarter turn
                Check(cls + " turned round after the change to " + view, Math.PI, true);
                Run(Math.PI / 2, 3);
                Check(cls + " aiming left after the change to " + view, Math.PI / 2, true);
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
