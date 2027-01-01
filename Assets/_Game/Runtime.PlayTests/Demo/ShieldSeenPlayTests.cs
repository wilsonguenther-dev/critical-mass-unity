using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.Input;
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
            Text small = Word("Blocked");
            Assert.IsNotNull(small, "the next one is the small word: " + Seen());
            Assert.AreEqual(1f, small.transform.parent.localScale.x, 1e-3f);
        }
    }
}
