using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Demo.Rows;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using AnimLod = CriticalMass.Runtime.View.Anim.AnimLod;
using CameraView = CriticalMass.Runtime.Camera.CameraView;
using GroundView = CriticalMass.Runtime.Camera.GroundView;

namespace CriticalMass.Runtime.PlayTests.Demo
{
    /// <summary>
    /// Demo tools, lane 5, on the real game: in a sandbox match every class's weapon travels a clear distance from the held
    /// wind-up to the hit, and on again after it, in the world and on screen, from both cameras. These numbers prove the weapon
    /// moves; only a person can say whether it feels good.
    /// </summary>
    public sealed class FeelPlayTests
    {
        /// <summary>Least travel of the weapon's far end (u, and pixels at 1080p for the high and the behind-the-back camera).</summary>
        const float WorldBefore = 0.6f, WorldAfter = 0.4f, TopBefore = 25f, TopAfter = 10f, ThirdBefore = 40f, ThirdAfter = 40f;

        SanityWorld _w;

        [TearDown]
        public void TearDown()
        {
            GroundView.ViewOverride = null;
            SanityWorld.Reset();
            _w = null;
        }

        IEnumerator Sandbox(ClassId cls, CameraView view)
        {
            GroundView.ViewOverride = view;
            MatchSetupChoice c = MatchSetupChoice.Default;
            c.Team = TeamId.Azure;
            c.Class = cls;
            GameFlow.QueueMatch(PlayModes.ToChoice(MatchMode.Sandbox, c, 5), SanityWorld.SanitySeed);
            _w = new SanityWorld();
            yield return _w.Load();
            Assert.IsTrue(DemoHooks.On(_w.W), "a sandbox match");
            Assert.AreEqual(cls, _w.W.Actors[0].Cls);
        }

        [UnityTest]
        public IEnumerator TheWeaponTravelsBeforeAndAfterTheHit(
            [Values(ClassId.Warrior, ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer)] ClassId cls,
            [Values(CameraView.TopDown, CameraView.ThirdPerson)] CameraView view)
        {
            yield return Sandbox(cls, view);
            World w = _w.W;
            for (int i = 1; i < w.ActorCount; i++) w.Actors[i].Hp = w.Actors[i].MaxHp;   // nobody to mend: the Healer swings
            HumanInputState inp = _w.HumanInput;
            ActorAnimator anim = _w.Views.AnimatorOf(0);
            Assert.IsNotNull(anim);
            Actor me = w.Actors[0];
            int before = me.SwingTick;
            inp.ButtonDown(HumanInputState.HumanButton.Attack);
            _w.Tick(1);
            inp.ButtonUp(HumanInputState.HumanButton.Attack);
            for (int t = 0; t < 4 && me.SwingTick == before; t++) _w.Tick(1);
            Assert.AreNotEqual(before, me.SwingTick, "the press started a swing");

            double perSecond = _w.Cfg.SimHz * w.Dur.Pace;
            int hit = me.SwingTick + me.SwingWindup, strike = (int)Math.Ceiling(FeelBeat.StrikeOf(me.SwingWindup / perSecond) * perSecond) + 1;
            var tip = new Dictionary<int, Vector3>();
            var px = new Dictionary<int, Vector2>();
            int end = hit + me.SwingRecovery;
            while (w.Tick < end)
            {
                _w.Tick(1);
                Vector3 foot = _w.ActorModel(0).position;
                tip[w.Tick] = anim.FarTipWorld - foot;   // relative to the body: walking and shoves do not count
                UnityEngine.Camera cam = UnityEngine.Camera.main;
                if (cam != null) px[w.Tick] = ((Vector2)cam.WorldToScreenPoint(anim.FarTipWorld) - (Vector2)cam.WorldToScreenPoint(foot)) * (1080f / Mathf.Max(1, cam.pixelHeight));
            }
            int coil = hit - strike;
            Assert.IsTrue(tip.ContainsKey(coil) && tip.ContainsKey(hit), "sampled from the held wind-up to the end");
            float a = Vector3.Distance(tip[coil], tip[hit]), b = 0f, pa = 0f, pb = 0f;
            foreach (KeyValuePair<int, Vector3> k in tip) if (k.Key > hit) b = Mathf.Max(b, Vector3.Distance(k.Value, tip[hit]));
            if (px.Count > 0)
            {
                pa = Vector2.Distance(px[coil], px[hit]);
                foreach (KeyValuePair<int, Vector2> k in px) if (k.Key > hit) pb = Mathf.Max(pb, Vector2.Distance(k.Value, px[hit]));
            }
            Debug.Log($"[Feel] {cls} {view}: weapon travels {a:0.00} u ({pa:0} px) into the hit, {b:0.00} u ({pb:0} px) after it; wind-up {me.SwingWindup} ticks");
            Assert.GreaterOrEqual(a, WorldBefore, "from the held wind-up to the hit (u)");
            Assert.GreaterOrEqual(b, WorldAfter, "after the hit (u)");
            if (px.Count == 0) yield break;
            bool top = view == CameraView.TopDown;
            Assert.GreaterOrEqual(pa, top ? TopBefore : ThirdBefore, "into the hit (px)");
            Assert.GreaterOrEqual(pb, top ? TopAfter : ThirdAfter, "after the hit (px)");
        }

        /// <summary>
        /// The class a player switches to in the middle of a match, standing still: his body idles, winds up, strikes and comes
        /// back. The models keep the animator settings the game gave them (no SanityWorld.Tick here), because a second animator
        /// rule once froze the switched-to Miner in the built game while every test that overrode it passed. Local turns of the
        /// arms and legs are measured: the spine, chest and head also carry springs, and the arms of five classes a swing pose
        /// on top of the clip, so the idle second is the part only a playing clip can pass.
        /// </summary>
        [UnityTest]
        public IEnumerator AfterAClassSwitchAStandingBodyIdlesAndSwings(
            [Values(ClassId.Warrior, ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer)] ClassId cls)
        {
            yield return Sandbox(cls == ClassId.Warrior ? ClassId.Farmer : ClassId.Warrior, CameraView.TopDown);
            World w = _w.W;
            Actor me = w.Actors[0];
            bool was = AnimLod.Enabled;
            AnimLod.Enabled = false;   // nothing is on screen without graphics: pose him anyway, with the game's own animator settings
            try
            {
                Assert.IsTrue(RosterRows.Play(w, 0, cls), "the class switch was taken");
                for (int t = 0; t < _w.Ticks(1.0); t++) Step();
                Assert.AreEqual(cls, me.Cls, "the class changed");
                for (int i = 1; i < w.ActorCount; i++) w.Actors[i].Hp = w.Actors[i].MaxHp;   // nobody to mend: the Healer swings
                Transform body = _w.ActorModel(0);
                Assert.IsNotNull(body, "a model is drawn");
                Transform[] limbs = Limbs(body);
                Assert.GreaterOrEqual(limbs.Length, 10, "arms and legs");

                Quaternion[] first = Pose(limbs);
                float idle = 0f;
                for (int t = 0; t < _w.Ticks(1.0); t++) { Step(); idle = Mathf.Max(idle, Turned(limbs, first)); }
                Assert.Less(_w.Speed(0), 0.05, "he stands still");

                int before = me.SwingTick;
                _w.HumanInput.ButtonDown(HumanInputState.HumanButton.Attack);
                Step();
                _w.HumanInput.ButtonUp(HumanInputState.HumanButton.Attack);
                for (int t = 0; t < 4 && me.SwingTick == before; t++) Step();
                Assert.AreNotEqual(before, me.SwingTick, "the press started a swing");
                double perSecond = _w.Cfg.SimHz * w.Dur.Pace;
                int hit = me.SwingTick + me.SwingWindup, strike = (int)Math.Ceiling(FeelBeat.StrikeOf(me.SwingWindup / perSecond) * perSecond) + 1;
                while (w.Tick < hit - strike) Step();
                Quaternion[] held = Pose(limbs);
                Vector3 heldTip = Tip(body);
                while (w.Tick < hit) Step();
                float swing = Turned(limbs, held), travel = Vector3.Distance(heldTip, Tip(body)), back = 0f, after = 0f;
                Quaternion[] struck = Pose(limbs);
                Vector3 hitTip = Tip(body);
                while (w.Tick < hit + me.SwingRecovery) { Step(); back = Mathf.Max(back, Turned(limbs, struck)); after = Mathf.Max(after, Vector3.Distance(hitTip, Tip(body))); }
                Debug.Log($"[Feel] {cls} after a switch: idle turns {idle:0.0} deg; into the hit {swing:0.0} deg and {travel:0.00} u, after it {back:0.0} deg and {after:0.00} u");
                Assert.AreSame(body, _w.ActorModel(0), "one body all along");
                Assert.GreaterOrEqual(idle, 1f, "the idle moves within a second (deg)");
                Assert.GreaterOrEqual(swing, 10f, "the body moves from the held wind-up to the hit (deg)");
                Assert.GreaterOrEqual(travel, 0.3f, "the weapon moves from the held wind-up to the hit (u)");
                Assert.GreaterOrEqual(back, 10f, "the body moves on after the hit (deg)");
                Assert.GreaterOrEqual(after, 0.2f, "the weapon moves on after the hit (u)");
            }
            finally { AnimLod.Enabled = was; }

            void Step() { _w.Driver.StepTicks(1); _w.Views.Sync(0f); }
            Vector3 Tip(Transform body) => _w.Views.AnimatorOf(0).FarTipWorld - body.position;
        }

        static Transform[] Limbs(Transform body)
        {
            var found = new List<Transform>();
            foreach (Transform t in body.GetComponentsInChildren<Transform>(true))
                foreach (string bone in new[] { "upperarm.", "lowerarm.", "hand.", "upperleg.", "lowerleg.", "foot." })
                    if (t.name == bone + "l" || t.name == bone + "r") found.Add(t);
            return found.ToArray();
        }

        static Quaternion[] Pose(Transform[] bones)
        {
            var q = new Quaternion[bones.Length];
            for (int i = 0; i < q.Length; i++) q[i] = bones[i].localRotation;
            return q;
        }

        /// <summary>The largest turn of any of the bones since a pose, in degrees.</summary>
        static float Turned(Transform[] bones, Quaternion[] since)
        {
            float most = 0f;
            for (int i = 0; i < bones.Length; i++) most = Mathf.Max(most, Quaternion.Angle(bones[i].localRotation, since[i]));
            return most;
        }

        [UnityTest]
        public IEnumerator TheHealersMendIsSeen()
        {
            yield return Sandbox(ClassId.Healer, CameraView.TopDown);
            World w = _w.W;
            int friend = -1;
            for (int i = 1; i < w.ActorCount && friend < 0; i++) if (w.Actors[i].Alive && w.Actors[i].Team == w.Actors[0].Team) friend = i;
            Assert.GreaterOrEqual(friend, 0);
            w.X[friend] = w.PrevX[friend] = w.X[0] + 1.2;
            w.Z[friend] = w.PrevZ[friend] = w.Z[0];
            w.Actors[friend].Hp = 20;
            HumanInputState inp = _w.HumanInput;
            inp.ButtonDown(HumanInputState.HumanButton.Attack);
            _w.Tick(2);
            inp.ButtonUp(HumanInputState.HumanButton.Attack);
            Assert.AreEqual(FeelCast.Mend, w.Demo.Feel.LastCast[0], "a mend is being wound up");
            float most = 0f;
            for (int t = 0; t < 14; t++) { _w.Tick(1); most = Mathf.Max(most, _w.Views.AnimatorOf(0).DemoPoseWeight); }
            Assert.GreaterOrEqual(most, 0.9f, "her body does the mend");
            Assert.Greater(w.Actors[friend].Hp, 20);
        }

        [UnityTest]
        public IEnumerator ANormalMatchNeverUsesTheSandboxPoses()
        {
            _w = new SanityWorld();
            yield return _w.Load(ClassId.Warrior);
            _w.HumanInput.ButtonDown(HumanInputState.HumanButton.Attack);
            for (int t = 0; t < 40; t++) { _w.Tick(1); Assert.AreEqual(0f, _w.Views.AnimatorOf(0).DemoPoseWeight); }
            Assert.IsFalse(HitFeelDemo.Active);
        }
    }
}
