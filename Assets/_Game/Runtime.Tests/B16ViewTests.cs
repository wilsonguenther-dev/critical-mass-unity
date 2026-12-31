using System;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.B16;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>
    /// b16 physics fixes, view half (physics audit 2026-11-21): the facing spring's timing [10], the refused-jump cue [11],
    /// speed-tied footstep dust and the death fling's fallback direction (audit missing list). Each case prints one evidence
    /// line. The ladder foot [14] is LadderClimbTests; the Kaiju x-ray rings [9] are UnderRings:
    /// the sandbox rules are tested here, the look is judged by eye.
    /// </summary>
    [TestFixture]
    public sealed class B16ViewTests
    {
        /// <summary>[10] The drawn fighter yaw settles a 90 degree sim turn to within 10% in 60 to 90 ms; the swing snaps exact on contact.</summary>
        [Test]
        public void FighterFacingSpringSettlesIn60To90MsAndTheSwingContactIsExact()
        {
            double yaw = 0, vel = 0, dt = 1.0 / 240, t = 0;
            double settle = -1;
            for (int k = 0; k < 240 && settle < 0; k++)
            {
                ActorAnimator.StepFacing(ref yaw, ref vel, 90, dt);
                t += dt;
                if (Math.Abs(90 - yaw) <= 9) settle = t;
            }
            Debug.Log($"[b16 facing] 90 deg sim turn: drawn yaw within 10% after {settle * 1000:F0} ms (target 60..90; omega {ActorAnimator.YawOmega})");
            Assert.That(settle, Is.InRange(0.06, 0.09));
            double snapped = double.NaN;
            Assert.IsTrue(ActorAnimator.ContactSnap(0.2, 0.2, 1.0 / 60, ref snapped, 1.0), "the contact frame snaps to the swing direction");
            Assert.IsFalse(ActorAnimator.ContactSnap(0.21, 0.2, 1.0 / 60, ref snapped, 1.0), "once per swing");
        }

        [Test]
        public void FootstepDustRisesWithSpeed()
        {
            float walk = FxScene.FootDust(0.5 * 3.8, 3.8), jog = FxScene.FootDust(0.8 * 3.8, 3.8), run = FxScene.FootDust(3.8, 3.8), dash = FxScene.FootDust(8, 3.8);
            Debug.Log($"[b16 dust] footstep dust scale at 50% / 80% / 100% / dash speed: {walk:F2} / {jog:F2} / {run:F2} / {dash:F2} (was sprint-only)");
            Assert.AreEqual(0f, walk);
            Assert.That(jog, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.AreEqual(1f, run, 1e-5f);
            Assert.That(dash, Is.GreaterThan(1f).And.LessThanOrEqualTo(1.3f));
        }

        static World NewWorld()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            return World.CreateWorld(new WorldOptions { Seed = 7, TeamSize = 4, HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = cfg });
        }

        [Test]
        public void ADeathWithNoDirectionFlingsAwayFromTheKiller()
        {
            World w = NewWorld();
            w.X[1] = 10; w.Z[1] = 10;
            CombatFx.KillerDir(w, 1, 13, 14, out double dx, out double dz);
            Debug.Log($"[b16 death fling] killer at (10, 10), victim at (13, 14): fling direction ({dx:F2}, {dz:F2}) (target (0.60, 0.80))");
            Assert.AreEqual(0.6, dx, 1e-6);
            Assert.AreEqual(0.8, dz, 1e-6);
            CombatFx.KillerDir(w, -1, 13, 14, out dx, out dz);
            Assert.AreEqual(0.0, dx);
            Assert.AreEqual(0.0, dz);
        }

        [Test]
        public void ARefusedJumpStumblesAndHighlightsTheEdgeBriefly()
        {
            World w = NewWorld();
            JumpRefusedView.Scan(w);
            w.Actors[0].Facing = 0;
            World.PushEvent(w, SimEventType.JumpRefused, 0, -1, 20, 20, 1);
            w.Tick++;
            Vector3 shake = JumpRefusedView.Offset(w, 0, 0.1);
            bool edge = JumpRefusedView.Edge(w, 0, 0.3, out double ex, out double ez, out float fade);
            Debug.Log($"[b16 refused jump] stumble offset {shake.magnitude:F3} u, edge highlight {edge} at ({ex:F2}, {ez:F2}) fade {fade:F2}");
            Assert.Greater(shake.magnitude, 0.005f, "the body stumbles");
            Assert.IsTrue(edge, "the edge in front lights up");
            Assert.AreEqual(20 + JumpRefusedView.EdgeAhead, ex, 1e-4);
            w.Tick += 30;
            Assert.AreEqual(Vector3.zero, JumpRefusedView.Offset(w, 0, 0), "the stumble is over within a second");
            Assert.IsFalse(JumpRefusedView.Edge(w, 0, 0, out _, out _, out _), "and the highlight");
        }

        [Test]
        public void TheKaijusFootprintShowsOnlyAtHimAndFadesInAFifthOfASecond()
        {
            const double body = 1.3;
            Assert.IsTrue(UnderRings.AtHim(0, body), "under him");
            Assert.IsTrue(UnderRings.AtHim(body + UnitRings.Radius, body), "touching him");
            Assert.IsFalse(UnderRings.AtHim(2.5, body), "a step away");
            Assert.IsFalse(UnderRings.AtHim(6, body), "across the hill");
            float fade = 0f;
            int frames = 0;
            while (fade < 1f && frames < 100) { fade = UnderRings.Fade(fade, true, 1f / 60); frames++; }
            Assert.That(frames, Is.InRange(11, 13), "in: 0.2 s at 60 frames a second");
            Assert.AreEqual(0.5f, UnderRings.Fade(1f, false, 0.1f), 1e-4f, "half way out after 0.1 s");
            Assert.AreEqual(0f, UnderRings.Fade(0.2f, false, 0.1f), "and gone, never below nothing");
            Assert.AreEqual(1f, UnderRings.Fade(1f, true, 0.1f));
        }

        [Test]
        public void TheKaijusFootprintHasTheColourOfHisSide()
        {
            Assert.AreEqual(0f, UnderRings.SideSlot(KaijuState.Azure));
            Assert.AreEqual(1f, UnderRings.SideSlot(KaijuState.Crimson));
            Assert.AreEqual(2f, UnderRings.SideSlot(KaijuState.Neutral));
            Assert.AreEqual(2f, UnderRings.SideSlot(KaijuState.Berserk));
            Color grey = Hex(UnderRings.NoSideHex(KaijuState.Neutral)), wild = Hex(UnderRings.NoSideHex(KaijuState.Berserk));
            Assert.Less(Mathf.Max(grey.r, grey.g, grey.b) - Mathf.Min(grey.r, grey.g, grey.b), 0.08f, "no side: grey");
            Assert.That(wild.b > wild.r && wild.r > wild.g + 0.15f, "wild: violet");
        }

        static Color Hex(string h) => new Color(Convert.ToInt32(h.Substring(1, 2), 16) / 255f, Convert.ToInt32(h.Substring(3, 2), 16) / 255f, Convert.ToInt32(h.Substring(5, 2), 16) / 255f);

        /// <summary>The match camera (55 degrees down) looks along +z; a ring at x to the right and z away from the camera.</summary>
        static bool Hidden(Vector4[] body, float yaw, float x, float z)
        {
            float a = (float)(CriticalMass.Runtime.Camera.GameplayCamera.PitchDeg * Math.PI / 180);
            var feet = new Vector3(20f, 1f, -30f);
            return UnderRings.Covers(body, 1f, feet, yaw, new Vector3(feet.x + x, feet.y, feet.z + z), new Vector3(0f, Mathf.Sin(a), -Mathf.Cos(a)));
        }

        /// <summary>The places come from the skin of the model files, not from the balls: the ring there is wholly or mostly hidden, or
        /// not hidden at all.</summary>
        [Test]
        public void TheRingsThePaintedKaijuHidesAreFoundAndTheOthersAreLeftAlone()
        {
            Vector4[] grown = UnderRings.GrownBody, young = UnderRings.HatchlingBody;
            foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
            {
                Assert.IsTrue(Hidden(grown, yaw, 0f, 3f), $"grown, yaw {yaw}: 3 u behind him, outside the old 2.0 circle");
                Assert.IsTrue(Hidden(grown, yaw, 0f, 1.5f), $"grown, yaw {yaw}: behind him");
                Assert.IsFalse(Hidden(grown, yaw, 0f, -3f), $"grown, yaw {yaw}: in front of him nothing is hidden");
                Assert.IsFalse(Hidden(grown, yaw, 4.05f, 0f) || Hidden(grown, yaw, -4.05f, 0f), $"grown, yaw {yaw}: well to the side");
                Assert.IsFalse(Hidden(grown, yaw, 0f, 7f), $"grown, yaw {yaw}: far behind");
                Assert.IsTrue(Hidden(young, yaw, 0f, 0f) && Hidden(young, yaw, 0f, 1.5f), $"hatchling, yaw {yaw}: under and behind");
                Assert.IsFalse(Hidden(young, yaw, 3f, 0f) || Hidden(young, yaw, 0f, -3f) || Hidden(young, yaw, 0f, 4.5f), $"hatchling, yaw {yaw}: clear of him");
            }
            // Facing right (+x) the tail is on the left: it hides a ring there, and the snout hides none as far out on the right.
            Assert.IsTrue(Hidden(grown, 90f, -3f, 1.5f), "the tail");
            Assert.IsFalse(Hidden(grown, 90f, 3f, 1.5f), "the snout");
            Assert.IsFalse(UnderRings.Covers(grown, 1f, Vector3.zero, 0f, Vector3.zero, Vector3.zero), "no camera, nothing hidden");
        }

        [Test]
        public void NormalMatchesAndTheOldBodyKeepTheirRings()
        {
            Assert.IsFalse(UnderRings.Painted(false, ArtMapping.KaijuAdult, true, true), "a normal match");
            Assert.IsFalse(UnderRings.Painted(true, ArtMapping.KaijuAdult, false, true), "the old grown body");
            Assert.IsFalse(UnderRings.Painted(true, ArtMapping.KaijuHatchling, true, false), "the old hatchling");
            Assert.IsTrue(UnderRings.Painted(true, ArtMapping.KaijuAdult, true, false));
            Assert.IsTrue(UnderRings.Painted(true, ArtMapping.KaijuHatchling, false, true));
            Assert.AreEqual(2.0f, UnderRings.CanopyReach);
        }

        /// <summary>The drawn quads, needs the engine: the ring of a normal match always, in a sandbox match only with the player there.</summary>
        [Test]
        public void TheDrawnRingsFollowTheRules([Values(false, true)] bool sandbox)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            if (sandbox) DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Seed = 7, TeamSize = 4, HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = cfg });
            Assert.AreEqual(sandbox, DemoHooks.On(w));
            w.Match.Hatched = true;
            w.Kaiju.State = KaijuState.Azure;
            w.Kaiju.Hp = 100;
            double kx = w.Kaiju.PrevX = w.Kaiju.X, kz = w.Kaiju.PrevZ = w.Kaiju.Z;
            for (int i = 0; i < w.ActorCount; i++) { w.X[i] = w.PrevX[i] = kx + 15; w.Z[i] = w.PrevZ[i] = kz; }
            var go = new GameObject("under rings test");
            try
            {
                var rings = go.AddComponent<UnderRings>();
                rings.Bind(w);
                Vector3 look = CriticalMass.Runtime.Camera.GameplayCamera.Rotation(cfg) * Vector3.forward;
                rings.Sync(1.0, look, null, 1f);
                Assert.AreEqual(sandbox ? 0 : 1, rings.VisibleCount, "nobody near: the footprint of a normal match only");
                w.X[0] = w.PrevX[0] = kx;
                rings.Sync(1.0, look, null, 1f);
                Assert.AreEqual(2, rings.VisibleCount, "the player under him: the footprint and his own ring");
                w.X[0] = w.PrevX[0] = kx + 15;
                rings.Sync(1.0, look, null, 0.1f);
                Assert.AreEqual(1, rings.VisibleCount, "still fading out after 0.1 s");
                rings.Sync(1.0, look, null, 0.11f);
                Assert.AreEqual(sandbox ? 0 : 1, rings.VisibleCount, "gone after 0.2 s");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
