using System;
using System.Collections;
using System.Collections.Generic;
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
