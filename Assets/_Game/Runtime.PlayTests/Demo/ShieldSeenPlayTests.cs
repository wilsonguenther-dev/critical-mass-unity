using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Skills;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using CameraView = CriticalMass.Runtime.Camera.CameraView;
using GroundView = CriticalMass.Runtime.Camera.GroundView;

namespace CriticalMass.Runtime.PlayTests.Demo
{
    /// <summary>
    /// In the played match the shield was pressed at 1:40 and understood at 6:12. Here in a demo match: it is out in front of the Warrior
    /// with the press and stays there through a swing, and the first blow it stops says so large.
    /// </summary>
    public sealed class ShieldSeenPlayTests
    {
        SanityWorld _w;

        [TearDown]
        public void TearDown()
        {
            GroundView.ViewOverride = null;
            ShieldHold.EyeForTests = null;
            SanityWorld.Reset();
            _w = null;
        }

        IEnumerator Demo()
        {
            GroundView.ViewOverride = CameraView.TopDown;
            MatchSetupChoice c = MatchSetupChoice.Default;
            c.Team = TeamId.Azure;
            c.Class = ClassId.Warrior;
            GameFlow.QueueMatch(PlayModes.ToChoice(MatchMode.Sandbox, c, 5), SanityWorld.SanitySeed);
            _w = new SanityWorld();
            yield return _w.Load();
            Assert.IsTrue(DemoHooks.On(_w.W), "a demo match");
            Assert.AreEqual(ArtMapping.WarriorNew, _w.Views.ModelOf(0).Entry.Key);
            Run(20);
        }

        void Run(int ticks)
        {
            World w = _w.W;
            for (int t = 0; t < ticks; t++)
            {
                _w.HumanInput.SetAim(w.X[0] + 4, w.Z[0]);
                _w.Tick(1);
            }
        }

        void Press(HumanInputState.HumanButton b)
        {
            _w.HumanInput.ButtonDown(b);
            Run(1);
            _w.HumanInput.ButtonUp(b);
        }

        void RaiseShield()
        {
            Press(HumanInputState.HumanButton.Ability);
            for (int t = 0; t < 4 && !(_w.W.Actors[0].AbilityActive > 0); t++) Run(1);
            Assert.Greater(_w.W.Actors[0].AbilityActive, 0, "the press raised the shield");
        }

        [UnityTest]
        public IEnumerator TheShieldIsOutInFrontWithThePressAndStaysThereThroughASwing()
        {
            yield return Demo();
            ModelView m = _w.Views.ModelOf(0);
            Transform slot = m.Bone(ShieldHold.Slot);
            Vector3 rest = slot.localScale;
            Quaternion before = Quaternion.Inverse(m.Transform.rotation) * slot.rotation;
            Actor me = _w.W.Actors[0];
            RaiseShield();
            var bad = new List<string>();
            Quaternion held = Quaternion.identity;
            int tick = 0, swing = me.SwingTick;
            while (me.AbilityActive > 0.05 && tick < 200)
            {
                Vector3 sim = SanityRig.SimDir(me.Facing), off = slot.position - m.Transform.position;
                float ahead = off.x * sim.x + off.z * sim.z;
                Quaternion now = Quaternion.Inverse(m.Transform.rotation) * slot.rotation;
                if (ahead < 0.35f) bad.Add($"tick {tick}: the shield hand is {ahead:0.00} u ahead of him");
                if (slot.localScale.x < rest.x * 1.2f) bad.Add($"tick {tick}: the shield is {slot.localScale.x / rest.x:0.00} of its size");
                if (tick == 2) held = now;
                if (tick > 2 && Quaternion.Angle(held, now) > 5f) bad.Add($"tick {tick}: the shield's face turned {Quaternion.Angle(held, now):0} degrees away");
                if (SkillFxView.Active != null && SkillFxView.Active.isActiveAndEnabled && tick == 2)
                {
                    yield return null;
                    Assert.GreaterOrEqual(SkillFxView.Active.Core.ShieldsDrawn, 1, "the wall of light stands");
                }
                if (tick == 8) Press(HumanInputState.HumanButton.Attack); else Run(1);
                tick++;
            }
            Assert.Greater(tick, 30, "it was up for its whole time");
            Assert.AreNotEqual(swing, me.SwingTick, "he swung while it was up");
            Assert.Greater(Quaternion.Angle(before, held), 20f, "up is not how he carries it");
            CollectionAssert.IsEmpty(bad, string.Join("\n", bad));
            Run(30);
            Assert.AreEqual(rest.x, slot.localScale.x, 1e-3f, "down again, its own size");
        }

        /// <summary>Eight facings under the high camera and under one behind him in third person: a big round, clear of his head, before him.</summary>
        [UnityTest]
        public IEnumerator FromEverySideItIsABigRoundBesideHisHead()
        {
            yield return Demo();
            ModelView m = _w.Views.ModelOf(0);
            ActorAnimator anim = _w.Views.AnimatorOf(0);
            Transform head = m.Bone("head"), slot = m.Bone(ShieldHold.Slot);
            Vector3 at = slot.localPosition;
            var bad = new List<string>();
            foreach (float above in new[] { 55f, 14f })
                for (int k = 0; k < 8; k++)
                {
                    _w.W.Actors[0].AbilityCd = 0;
                    RaiseShield();
                    float a = k * 45f * Mathf.Deg2Rad, p = above * Mathf.Deg2Rad, far = above > 50f ? 23.4f : 4.4f;
                    Vector3 feet = m.Transform.position, way = new Vector3(Mathf.Cos(p) * Mathf.Cos(a), Mathf.Sin(p), Mathf.Cos(p) * Mathf.Sin(a));
                    ShieldHold.EyeForTests = feet + Vector3.up * (above > 50f ? 1.1f : 2.2f) + way * far;
                    Run(15);
                    Assert.IsTrue(ShieldHold.Where(0, out Vector3 middle), "drawn");
                    Vector3 eye = (ShieldHold.EyeForTests.Value - middle).normalized, front = ShieldHold.Front(m) * Vector3.forward;
                    Vector3 skull = head.position + Vector3.up * 0.25f, seen = (ShieldHold.EyeForTests.Value - skull).normalized, off = middle - skull;
                    string where = $"{above:0} up, {k * 45} round: ";
                    float round = Mathf.Abs(Vector3.Dot(ShieldHold.Front(m) * ShieldHold.Face(anim.ShieldView), eye));
                    if (round < 0.55f) bad.Add(where + $"{round:0.00} of the round is seen");
                    float ahead = Vector3.Dot(middle - feet, front);
                    if (ahead < 0.5f) bad.Add(where + $"its middle is {ahead:0.00} u before him");
                    if (off.magnitude < 0.6f) bad.Add(where + $"its middle is {off.magnitude:0.00} u from his head");
                    float beside = (off - seen * Vector3.Dot(off, seen)).magnitude;
                    if (Vector3.Dot(seen, front) < -0.5f && beside < 0.4f) bad.Add(where + $"it stands behind his head, {beside:0.00} u beside it");
                    for (int t = 0; t < 200 && _w.W.Actors[0].AbilityActive > 0; t++) Run(1);
                    Run(30);
                    if ((slot.localPosition - at).magnitude > 1e-4f) bad.Add(where + "down again, the shield is not back in his hand");
                }
            CollectionAssert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>He turns once round and back with the shield up, the eye in third person: wherever he stops it is a big round. Straight beside
        /// him it is the front with the stone; a little further behind him the back.</summary>
        [UnityTest]
        public IEnumerator TurningWithItUpLeavesABigRoundWhereverHeStops()
        {
            yield return Demo();
            ModelView m = _w.Views.ModelOf(0);
            ActorAnimator anim = _w.Views.AnimatorOf(0);
            var bad = new List<string>();
            RaiseShield();
            for (int step = 0; step <= 72; step++)
            {
                int around = (step <= 36 ? step : 72 - step) * 10;
                float a = around * Mathf.Deg2Rad, p = 14f * Mathf.Deg2Rad;
                ShieldHold.EyeForTests = m.Transform.position + Vector3.up * 2.2f + new Vector3(Mathf.Cos(p) * Mathf.Cos(a), Mathf.Sin(p), Mathf.Cos(p) * Mathf.Sin(a)) * 4.4f;
                _w.W.Actors[0].AbilityActive = 2;   // it stays up for the whole turn
                Run(15);
                Assert.IsTrue(ShieldHold.Where(0, out Vector3 middle), "drawn");
                float round = Mathf.Abs(Vector3.Dot(ShieldHold.Front(m) * ShieldHold.Face(anim.ShieldView), (ShieldHold.EyeForTests.Value - middle).normalized));
                if (around % 180 == 90 && anim.ShieldView.Inner) bad.Add($"{around} round, {(step <= 36 ? "turning on" : "turning back")}: straight beside him he shows its plain back");
                if (round < 0.55f) bad.Add($"{around} round, {(step <= 36 ? "turning on" : "turning back")}: {round:0.00} of the round is seen");
            }
            CollectionAssert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>With the button held a swing at nothing leaves the shield where it is, for an eye from anywhere: its face does not turn on his
        /// body, it does not change between front and back (two of these eyes stand right behind that place), and his body does not swing round with it.</summary>
        [UnityTest]
        public IEnumerator ASwingAtNothingLeavesTheShieldWhereItIs()
        {
            yield return Demo();
            ModelView m = _w.Views.ModelOf(0);
            ActorAnimator anim = _w.Views.AnimatorOf(0);
            Actor me = _w.W.Actors[0];
            var bad = new List<string>();
            RaiseShield();
            foreach ((float above, float around) in new[] { (55f, 30f), (55f, 130f), (14f, 90f), (14f, 100f), (14f, 180f), (14f, 260f) })
            {
                float a = around * Mathf.Deg2Rad, p = above * Mathf.Deg2Rad;
                Vector3 from = Vector3.up * (above > 50f ? 1.1f : 2.2f) + new Vector3(Mathf.Cos(p) * Mathf.Cos(a), Mathf.Sin(p), Mathf.Cos(p) * Mathf.Sin(a)) * (above > 50f ? 23.4f : 4.4f);
                void Tick()
                {
                    ShieldHold.EyeForTests = m.Transform.position + from;   // the camera goes along with him
                    me.AbilityActive = 2;
                    Run(1);
                }
                for (int t = 0; t < 40; t++) Tick();
                Vector3 face = ShieldHold.Face(anim.ShieldView), ahead = ShieldHold.Front(m) * Vector3.forward;
                bool inner = anim.ShieldView.Inner;
                int swing = me.SwingTick;
                me.AttackCd = 0;
                _w.HumanInput.ButtonDown(HumanInputState.HumanButton.Attack);
                Tick();
                _w.HumanInput.ButtonUp(HumanInputState.HumanButton.Attack);
                for (int t = 0; t < 40; t++)
                {
                    Tick();
                    Vector3 now = ShieldHold.Front(m) * Vector3.forward;
                    float turned = Vector3.Angle(face, ShieldHold.Face(anim.ShieldView)), body = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, Mathf.Atan2(now.x, now.z) * Mathf.Rad2Deg));
                    string where = $"{above:0} up, {around:0} round, tick {t}: ";
                    if (turned > 5f) bad.Add(where + $"its face turned {turned:0} degrees on his body");
                    if (body > 5f) bad.Add(where + $"his body turned {body:0} degrees with it");
                    if (inner != anim.ShieldView.Inner) bad.Add(where + "it changed between front and back");
                }
                Assert.AreNotEqual(swing, me.SwingTick, "he swung");
            }
            CollectionAssert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>What there was instead of the word: the blows the sim told of, the words up, the length of the last frame.</summary>
        string Seen()
        {
            World w = _w.W;
            var told = new List<string>();
            for (int n = Math.Max(0, w.EventHead - 60); n < w.EventHead; n++)
            {
                SimEvent e = w.Events[n % World.EventCapacity];
                if (e.Type == SimEventType.HitBlocked && e.A == 0) told.Add($"{e.B}:{e.Value:0}");
            }
            return $"blocked {string.Join(" ", told)}; {PlayerHud.Current.Tags.Words.ActiveCount} words up; last frame {Time.unscaledDeltaTime:0.00} s; "
                + string.Join(", ", UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Where(t => t.isActiveAndEnabled && t.transform.parent != null && t.transform.parent.name.StartsWith("Action Tag")).Select(t => t.text));
        }

        static Text Word(string s) => UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None).FirstOrDefault(t => t.isActiveAndEnabled && t.text == s);

        IEnumerator Blow()
        {
            World w = _w.W;
            int foe = Enumerable.Range(1, w.ActorCount - 1).First(i => w.Actors[i].Alive && w.Actors[i].Team == TeamId.Crimson);
            w.X[foe] = w.PrevX[foe] = w.X[0] + 1.4 * Math.Cos(w.Actors[0].Facing);
            w.Z[foe] = w.PrevZ[foe] = w.Z[0] + 1.4 * Math.Sin(w.Actors[0].Facing);
            w.Actors[0].Hp = w.Actors[0].MaxHp;
            w.Actors[0].SpawnProtect = 0;
            LoudOrder.Clear();   // nothing louder has the moment
            Assert.Greater(Damage.ApplyDamage(w, 0, 20, foe, w.X[foe], w.Z[foe], DamageCause.Melee), 0);
            Run(1);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheFirstBlockOfAMatchSaysSoLargeAndTheNextOneSmall()
        {
            yield return Demo();
            RaiseShield();
            yield return Blow();
            Text big = Word("Blocked!");
            Assert.IsNotNull(big, "the first block says Blocked!");
            Assert.AreEqual(ActionTags.FirstBlockScale, big.transform.parent.localScale.x, 1e-3f, "twice the size of a word at a fighter");
            if (SkillFxView.Active != null && SkillFxView.Active.isActiveAndEnabled) Assert.GreaterOrEqual(SkillFxView.Active.Core.SparksDrawn, 1, "a flash on the shield");
            PlayerHud.Current.Tags.Words.Clear();
            Run(5);
            Assert.Greater(_w.W.Actors[0].AbilityActive, 0, "still up");
            yield return Blow();
            Assert.IsNull(Word("Blocked!"), "once in a match");
            Text small = Word(MenuWords.Sentence(ActionTags.IBlocked));   // the demo says who blocked
            Assert.IsNotNull(small, "the next one is the small word: " + Seen());
            Assert.AreEqual(1f, small.transform.parent.localScale.x, 1e-3f);
        }
    }
}
