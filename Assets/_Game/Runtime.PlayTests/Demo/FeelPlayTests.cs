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

        /// <summary>
        /// One match, late in it, every class twice, each swing after another one: the clip's own time runs into the hit and on after it,
        /// and the weapon travels. In the built game every swing but a match's first stood still on its clip's last moment: when the sim
        /// took the press on the frame it was made, the clip was held at the time the last swing had ended on. Five classes hid it
        /// under their hand-made pose; the new Miner has none. The other tests here cannot see it: they swing once, and with the
        /// input reader off no press is ever shown before the sim's own swing. Here the reader is on, and so is the throttle (the
        /// view behind the back poses the player's own body on every frame, on screen or not).
        /// </summary>
        [UnityTest]
        public IEnumerator EverySwingAfterTheFirstPlaysItsClip()
        {
            yield return Sandbox(ClassId.Warrior, CameraView.ThirdPerson);
            World w = _w.W;
            Actor me = w.Actors[0];
            HumanInputState inp = _w.HumanInput;
            ActorAnimator anim = _w.Views.AnimatorOf(0);
            var wrong = new List<string>();
            bool was = AnimLod.Enabled;
            try
            {
                Assert.IsTrue(DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.RemoveAllEnemies)) && DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.ClearOtherBots)), "an empty field");
                _w.Driver.StepTicks(900);
                Assert.IsTrue(me.Alive, "still standing late in the match");
                // From here to the end no frame passes, so the reader never reads a real device.
                _w.Source.enabled = true;
                AnimLod.Enabled = true;
                Step();
                Assert.IsTrue(AnimLod.Pinned(0), "the game poses its own fighter on every view update in this view");
                int predicted = 0;
                Swing("first", true);
                foreach (bool drawnBeforeTheTick in new[] { false, true })
                    foreach (ClassId cls in new[] { ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer, ClassId.Warrior })
                    {
                        Assert.IsTrue(RosterRows.Play(w, 0, cls), "the class switch was taken");
                        for (int t = 0; t < _w.Ticks(1.0); t++) Step();
                        Assert.AreEqual(cls, me.Cls, "the class changed");
                        Swing(cls + " after a switch", drawnBeforeTheTick);
                        Swing(cls + " again", drawnBeforeTheTick);
                    }
                Assert.Greater(predicted, 0, "the press was drawn on its own frame at least once, or this test proves nothing");
                Assert.IsEmpty(wrong, string.Join("\n", wrong));

                void Swing(string name, bool drawnFirst)
                {
                    for (int t = 0; t < _w.Ticks(6.0) && !(Combat.AttackReady(w, 0) && anim.ActionClipNow == null); t++) Step();
                    if (anim.ActionClipNow != null) wrong.Add(name + ": the swing before it never let go of the body");
                    int before = me.SwingTick;
                    inp.ButtonDown(HumanInputState.HumanButton.Attack);
                    if (drawnFirst) { _w.Views.Sync(0f); if (anim.Predicting) predicted++; }
                    Step();
                    if (CriticalMass.Runtime.View.ActorViews.PressSeenPredicted) predicted++;
                    inp.ButtonUp(HumanInputState.HumanButton.Attack);
                    for (int t = 0; t < 4 && me.SwingTick == before; t++) Step();
                    if (me.SwingTick == before) { wrong.Add(name + ": the press started no swing"); return; }
                    double perSecond = _w.Cfg.SimHz * w.Dur.Pace;
                    int hit = me.SwingTick + me.SwingWindup, end = hit + me.SwingRecovery;
                    int coil = hit - (int)Math.Ceiling(FeelBeat.StrikeOf(me.SwingWindup / perSecond) * perSecond) - 1;
                    double start = anim.ActionTimeNow, last = start, atHit = double.NaN, most = 0;
                    Vector3 held = Tip(), struck = Vector3.zero;
                    float into = 0f, after = 0f;
                    bool back = false;
                    while (w.Tick < end)
                    {
                        Step();
                        if (anim.ActionClipNow == null) break;
                        double now = anim.ActionTimeNow;
                        back |= now < last - 1e-6;
                        last = now;
                        most = Math.Max(most, now);
                        if (w.Tick <= coil) held = Tip();
                        if (w.Tick == hit) { atHit = now; struck = Tip(); into = Vector3.Distance(held, struck); }
                        if (w.Tick > hit) after = Mathf.Max(after, Vector3.Distance(struck, Tip()));
                    }
                    string said = $"{name}: clip {start:0.000} s at the start, {atHit:0.000} at the hit, {most:0.000} at the end; the weapon {into:0.00} u into the hit, {after:0.00} u after it";
                    Debug.Log("[Feel] " + said);
                    if (!(atHit - start >= 0.1) || !(most - atHit >= 0.05) || back || into < 0.3f || after < 0.2f) wrong.Add(said + (back ? " (the clip stepped back)" : ""));
                }
            }
            finally
            {
                _w.Source.enabled = false;
                AnimLod.Enabled = was;
            }

            void Step() { _w.Driver.StepTicks(1); _w.Views.Sync(0f); }
            Vector3 Tip() => anim.FarTipWorld - _w.ActorModel(0).position;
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

        /// <summary>How much of the body the mend has: the new Healer's own healing clip, or the pose over the old one's cast.</summary>
        static float Mending(CriticalMass.Runtime.View.Anim.ActorAnimator a) => a.ActionClipNow == CriticalMass.Runtime.View.Art.ArtMapping.Mend ? a.ActionWeightNow : a.DemoPoseWeight;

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
            for (int t = 0; t < 14; t++) { _w.Tick(1); most = Mathf.Max(most, Mending(_w.Views.AnimatorOf(0))); }
            Assert.GreaterOrEqual(most, 0.9f, "her body does the mend");
            Assert.Greater(w.Actors[friend].Hp, 20);
        }

        /// <summary>The pose over the throw was laid on along the model root's own forward, which is his back (2027-01-01).</summary>
        [UnityTest]
        public IEnumerator TheTntIsThrownForward()
        {
            yield return Sandbox(ClassId.Demolitions, CameraView.TopDown);
            World w = _w.W;
            HumanInputState inp = _w.HumanInput;
            for (int t = 0; t < 20; t++) { inp.SetAim(w.X[0] + 4, w.Z[0]); _w.Tick(1); }
            inp.ButtonDown(HumanInputState.HumanButton.DigPlace);
            _w.Tick(2);
            inp.ButtonUp(HumanInputState.HumanButton.DigPlace);
            Assert.AreEqual(FeelCast.Throw, w.Demo.Feel.LastCast[0], "a throw is being wound up");
            CriticalMass.Runtime.View.Art.ModelView m = _w.Views.ModelOf(0);
            Transform hand = m.Bone("hand.r"), shoulder = m.Bone("upperarm.r");
            int at = w.Demo.Feel.CastAt[0];
            float ahead = float.NegativeInfinity, posed = 0f;
            while (w.Tick < at + 3)
            {
                inp.SetAim(w.X[0] + 4, w.Z[0]);
                _w.Tick(1);
                posed = Mathf.Max(posed, _w.Views.AnimatorOf(0).DemoPoseWeight);
                if (w.Tick >= at - 1) ahead = Mathf.Max(ahead, Vector3.Dot(hand.position - shoulder.position, SanityRig.SimDir(w.Actors[0].Facing)));
            }
            Assert.Greater(posed, 0.5f, "the throw's pose is on the body");
            Assert.Greater(ahead, 0.2f, "the throwing hand is before the shoulder as the TNT leaves it");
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
