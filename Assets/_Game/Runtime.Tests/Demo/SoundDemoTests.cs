using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Audio;
using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Moments;
using CriticalMass.Runtime.View.Reactions;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>
    /// The sandbox's sound, measured without a speaker: the big sounds keep a body a laptop can play, nothing clips, six swings
    /// are six sounds loudest on the hit, amounts can be heard, the corruption ladder climbs, and a hatch gets the room to itself.
    /// </summary>
    public sealed class SoundDemoTests
    {
        const int Rate = SoundSynth.SampleRate;

        sealed class Rec : ISoundSink
        {
            public readonly List<SoundRequest> Plays = new List<SoundRequest>();
            public void Play(in SoundRequest r) => Plays.Add(r);
            public void Fuse(int slot, double x, double z, int endTick, int cue) { }
            public void Berserk(bool on, int cue) { }
            public List<SoundRequest> Of(string id) => Plays.FindAll(p => p.Cue == SoundTable.IndexOf(id));
        }

        static World Sandbox()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Seed = 5, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = cfg });
        }

        static (SoundFeed, Rec) Feed(World w)
        {
            var feed = new SoundFeed(World.ActorCapacity(w.Config));
            var rec = new Rec();
            feed.OnTick(w, rec);
            rec.Plays.Clear();
            return (feed, rec);
        }

        static void Step(World w, SoundFeed f, Rec r, int ticks = 1)
        {
            for (int i = 0; i < ticks; i++)
            {
                w.Tick++;
                f.OnTick(w, r);
            }
        }

        static float[] Render(string id, int variant = 0) => SoundSynth.Render(SynthRecipes.Find(id), variant);

        /// <summary>The share of a clip's energy above hz: two one-pole high-passes in a row, generous to neither side.</summary>
        static double Above(float[] d, double hz)
        {
            double a = Math.Exp(-2 * Math.PI * hz / Rate), x1 = 0, y1 = 0, z1 = 0, all = 0, high = 0;
            foreach (float s in d)
            {
                double y = a * (y1 + s - x1), z = a * (z1 + y - y1);
                x1 = s;
                y1 = y;
                z1 = z;
                all += (double)s * s;
                high += z * z;
            }
            return high / all;
        }

        static double Loudness(float[] d, double from, double to)
        {
            int a = Math.Max(0, (int)(from * Rate)), b = Math.Min(d.Length, (int)(to * Rate));
            double sum = 0;
            for (int i = a; i < b; i++) sum += (double)d[i] * d[i];
            return Math.Sqrt(sum / Math.Max(1, b - a));
        }

        [TestCase("kaiju_roar")]
        [TestCase("kaiju_roar_wild")]
        [TestCase("kaiju_hatch")]
        [TestCase("kaiju_growl")]
        [TestCase("kaiju_slam")]
        [TestCase("kaiju_slam_tele")]
        [TestCase("kaiju_step")]
        [TestCase("berserk_loop")]
        [TestCase("px_thud")]
        [TestCase("young_roar")]
        [TestCase("young_grumble")]
        [TestCase("young_hit")]
        [TestCase("bio_land")]
        [TestCase("sw_builder")]
        [TestCase("stone_turn")]
        [TestCase("baby_roar")]
        [TestCase("kaiju_wake")]
        [TestCase("kaiju_groggy")]
        [TestCase("kaiju_mutter")]
        [TestCase("kaiju_murmur")]
        [TestCase("kaiju_whisper")]
        [TestCase("baby_shake")]
        [TestCase("pillar_rock")]
        [TestCase("ht_warrior")]
        [TestCase("ht_builder")]
        [TestCase("stone_set")]
        [TestCase("stone_crack")]
        [TestCase("stone_fall")]
        [TestCase("mend_note")]
        public void TheBigSoundsKeepABodyASmallSpeakerCanPlay(string id)
        {
            float[] d = Render(id);
            Assert.Greater(Above(d, 200), 0.2, id + ": it was under 0.05 when a laptop lost it");
            foreach (float s in d) Assert.LessOrEqual(Math.Abs(s), SoundSynth.PeakTarget + 1e-4f, id + " never clips");
        }

        [Test]
        public void TheRoarIsAtFullLevelInAnInstant()
        {
            foreach (string id in new[] { "kaiju_roar", "kaiju_roar_wild" })
            {
                float[] d = Render(id);
                Assert.Greater(Loudness(d, 0.04, 0.08), 0.5 * Loudness(d, 0.1, 0.5), id + " is up after 40 ms");
            }
        }

        [Test]
        public void SixSwingsAreSixSoundsAndTheHitIsLouderThanTheWindUp()
        {
            int[] cues = SoundTable.SimCues(SimEventType.AttackStart, out _);
            Assert.AreEqual(12, cues.Length, "six for a match, six wind-ups for the sandbox");
            var seen = new HashSet<string>();
            foreach (ClassId c in ClassIds.All)
            {
                CueDef strike = SoundTable.Cue(SoundTable.IndexOf(HitFeelDemo.StrikeCue(c))), wind = SoundTable.Cue(cues[6 + (int)c]);
                StringAssert.EndsWith(c.ToString().ToLowerInvariant(), strike.Id);
                StringAssert.EndsWith(c.ToString().ToLowerInvariant(), wind.Id);
                Assert.IsTrue(seen.Add(strike.Synth[0]) && seen.Add(wind.Synth[0]), c + " has sounds of its own");
                float[] hit = Render(strike.Synth[0]), up = Render(wind.Synth[0]);
                double best = 0, at = 0;
                for (double t = 0; t < 0.3; t += 0.005)
                {
                    double l = Loudness(hit, t, t + 0.02);
                    if (l > best) { best = l; at = t; }
                }
                Assert.That(at, Is.InRange(0.05, 0.1), c + ": the strike starts 70 ms early and peaks on the hit");
                double loudUp = 0;
                for (double t = 0; t < 0.45; t += 0.01) loudUp = Math.Max(loudUp, Loudness(up, t, t + 0.02));
                Assert.Greater(best * strike.Gain, 1.4 * loudUp * wind.Gain, c + ": the hit is the loud part");
            }
        }

        /// <summary>How much of the wild roar's energy lies above the roar he has when he is himself: a scream would be high.</summary>
        [Test]
        public void TheCorruptedRoarIsHisOwnVoiceAndNoScream()
        {
            Assert.Less(Above(Render("kaiju_roar_wild"), 2000), 0.25, "two voices and a whisper, no shriek");
            foreach (SynthLayer l in SynthRecipes.Find("kaiju_roar_wild").Layers)
                if (l.Wave != Wave.Noise) Assert.Less(Math.Max(l.F0, l.F1), 200f, "neither voice goes above his own");
        }

        [Test]
        public void ABiggerKaijuStepsLouderAndLower()
        {
            for (float s = 0.3f; s < 0.99f; s += 0.1f)
            {
                Assert.Less(RockWeight.Gain(s), RockWeight.Gain(s + 0.1f));
                Assert.Greater(RockWeight.Rate(s), RockWeight.Rate(s + 0.1f));
            }
            Assert.AreEqual(1f, RockWeight.Gain(1f), 1e-5f);
            Assert.AreEqual(1f, RockWeight.Rate(1f), 1e-5f);
        }

        [Test]
        public void HeTalksHisAge()
        {
            Assert.AreEqual("baby_roar", KaijuVoice.RoarOf(true, false));
            Assert.AreEqual("kaiju_roar", KaijuVoice.RoarOf(false, false));
            Assert.AreEqual("kaiju_roar_wild", KaijuVoice.RoarOf(true, true));
            var v = new KaijuVoice();
            var said = new List<string>();
            void Run(double from, double to, bool baby, double awake, double doubt, bool busy)
            {
                said.Clear();
                for (double t = from; t < to; t += 1 / 60.0)
                {
                    string s = v.Step(t, baby, t, awake, doubt, busy);
                    if (s != null) said.Add(s);
                }
            }
            Run(0, 8, true, 1, 0, false);
            CollectionAssert.AreEqual(new[] { "baby_peep", "baby_peep", "baby_peep", "baby_peep" }, said);
            Run(8, 16, false, 0.4, 0, false);
            Assert.AreEqual("kaiju_wake", said[0], "one yawn first");
            Assert.AreEqual(2, said.FindAll(x => x == "kaiju_groggy").Count, "then he mumbles");
            Assert.AreEqual(3, said.Count);
            Run(16, 60, false, 1, 0, false);
            Assert.That(said.Count, Is.InRange(3, 6));
            Assert.IsTrue(said.TrueForAll(x => x == "kaiju_mutter"));
            Run(60, 100, false, 1, 0.8, false);
            Assert.That(said.Count, Is.InRange(4, 8));
            Assert.IsTrue(said.TrueForAll(x => x == "kaiju_murmur"), "corrupted he whispers");
            Run(100, 130, false, 1, 0.8, true);
            Assert.AreEqual(0, said.Count, "never over his own big sounds");
        }

        [Test]
        public void StonesGrindWhenHeTurnsAndNotWhenHeStands()
        {
            var g = new TurnGrind();
            int Turn(double degreesASecond, out float loudest)
            {
                int n = 0;
                loudest = 0;
                for (int i = 0; i < 120; i++) if (g.Step(degreesASecond / 60, 1 / 60.0, out float gain)) { n++; loudest = Math.Max(loudest, gain); }
                return n;
            }
            Assert.AreEqual(0, Turn(4, out _), "a sway is no turn");
            Assert.That(Turn(60, out float slow), Is.InRange(2, 5));
            Assert.That(Turn(200, out float fast), Is.InRange(3, 5), "at most one each 0.4 s");
            Assert.Greater(fast, slow);
        }

        [Test]
        public void SixHitsAreSixMaterialsMineAndTheirs()
        {
            World w = Sandbox();
            (SoundFeed feed, Rec rec) = Feed(w);
            int me = LocalSeat.Actor, foe = -1, other = -1;
            for (int i = 0; i < w.ActorCount; i++)
                if (w.Actors[i].Team != w.Actors[me].Team) { if (foe < 0) foe = i; else if (other < 0) other = i; }
            var seen = new HashSet<string>();
            foreach (ClassId c in ClassIds.All)
            {
                string id = c.ToString().ToLowerInvariant();
                w.Actors[me].Cls = w.Actors[other].Cls = c;
                rec.Plays.Clear();
                World.PushEvent(w, SimEventType.Hit, foe, me, w.X[foe], w.Z[foe], 20, null, DamageCause.Melee);
                Step(w, feed, rec);
                Assert.AreEqual(1, rec.Of("own_hit_" + id).Count, id);
                Assert.IsTrue(rec.Of("own_hit_" + id)[0].Own);
                Assert.IsTrue(seen.Add(SoundTable.Cue(rec.Of("own_hit_" + id)[0].Cue).Synth[0]), id + " has a hit of its own");
                rec.Plays.Clear();
                World.PushEvent(w, SimEventType.Hit, me, other, w.X[me], w.Z[me], 20, null, DamageCause.Melee);
                Step(w, feed, rec);
                Assert.AreEqual(1, rec.Of("hit_by_" + id).Count, id + " on me");
                Assert.AreEqual(0, rec.Of("own_hit_" + id).Count);
            }
        }

        [Test]
        public void OnlyTheHealedOneHearsTheMend()
        {
            World w = Sandbox();
            (SoundFeed feed, Rec rec) = Feed(w);
            int me = LocalSeat.Actor;
            World.PushEvent(w, SimEventType.HealLanded, me, 1, w.X[me], w.Z[me], 30);
            Step(w, feed, rec);
            Assert.AreEqual(1, rec.Of("mend_note").Count);
            Assert.AreEqual(0, rec.Of("heal_landed").Count);
            rec.Plays.Clear();
            World.PushEvent(w, SimEventType.HealLanded, 1, me, w.X[1], w.Z[1], 30);
            Step(w, feed, rec);
            Assert.AreEqual(0, rec.Of("mend_note").Count, "the healer hears the heal, not the note");
            Assert.AreEqual(1, rec.Of("heal_landed").Count);
        }

        [Test]
        public void AWallGoesUpAndComesDownAsStone()
        {
            World w = Sandbox();
            (SoundFeed feed, Rec rec) = Feed(w);
            World.PushEvent(w, SimEventType.WallBuilt, 1, 0, 5, 5, 1);
            World.PushEvent(w, SimEventType.WallBroken, 1, 0, 5, 5, 1);
            Step(w, feed, rec);
            Assert.AreEqual(1, rec.Of("stone_set").Count);
            Assert.AreEqual(1, rec.Of("stone_fall").Count);
            Assert.AreEqual(0, rec.Of("sb_wall_break").Count);
            for (int s = 1; s < 3; s++) Assert.Greater(SandboxSounds.CrackRate(s), SandboxSounds.CrackRate(s + 1), "the worse it is, the lower");
        }

        [Test]
        public void EveryBoundOfTheBabyComesDownOnce()
        {
            double never = double.PositiveInfinity;
            int last = 0, heard = 0;
            for (double t = 0; t < 4; t += 1 / 60.0)
            {
                int n = HatchWalk.Landings(t, never);
                Assert.GreaterOrEqual(n, last);
                if (n > last) { heard++; Assert.Less(HatchWalk.Lift(t, never), 0.35f, "he is at the ground at " + t); }
                last = n;
            }
            Assert.AreEqual(HatchWalk.Bounds, heard);
            // Hurried in his second bound: one leap, one landing.
            heard = 0;
            last = 0;
            for (double t = 0; t < 4; t += 1 / 60.0) { int n = HatchWalk.Landings(t, 1.9); if (n > last) heard++; last = n; }
            Assert.AreEqual(2, heard);
        }

        [Test]
        public void APillarRocksAtEveryHit()
        {
            World w = Sandbox();
            (SoundFeed feed, Rec rec) = Feed(w);
            World.PushEvent(w, SimEventType.ToppleHit, 1, 0, 5, 5, 1);
            Step(w, feed, rec);
            Assert.AreEqual(1, rec.Of("pillar_hit").Count);
            Assert.AreEqual("pillar_rock", SoundTable.Cue(SoundTable.IndexOf("pillar_hit")).Layer);
        }

        [Test]
        public void OnePlaceIsHeardAtATime()
        {
            var b = new NearBeds();
            var g = new[] { 0f, 0.1f, 0f };
            for (int i = 0; i < 60; i++) b.Step(g, 1 / 60f);
            Assert.AreEqual(NearBeds.Hill, b.Now);
            Assert.AreEqual(1f, b.Level, 1e-4f);
            g[NearBeds.Leaves] = 0.11f;
            b.Step(g, 1 / 60f);
            Assert.AreEqual(NearBeds.Hill, b.Now, "a little stronger is not enough");
            Assert.AreEqual(1f, b.Level, 1e-4f);
            g[NearBeds.Water] = 0.3f;
            float last = 0.1f;
            for (int i = 0; i < 120; i++)
            {
                float now = b.Step(g, 1 / 60f);
                Assert.Less(Math.Abs(now - last), 0.02f, "no click");
                last = now;
            }
            Assert.AreEqual(NearBeds.Water, b.Now);
            Assert.AreEqual(0.3f, last, 1e-3f);
            Assert.AreEqual(1f, NearBeds.RimWind(0), 1e-5f);
            Assert.Greater(NearBeds.RimWind(1), 1.5f);
        }

        /// <summary>The sounds made at load on every core are the ones made one after the other.</summary>
        [Test]
        public void EverySoundIsKnownBeforeTheMatch()
        {
            var ids = new HashSet<string>();
            foreach ((string id, int n) in SoundDirector.EverySound())
            {
                Assert.IsTrue(ids.Add(id), id + " once");
                Assert.Greater(n, 0);
            }
            foreach (CueDef c in SoundTable.Cues)
                foreach (string s in c.Synth) Assert.IsTrue(ids.Contains(s), c.Id + " needs " + s);
        }

        [Test]
        public void OnlyTheVeryFirstRunStartsQuiet()
        {
            Assert.IsTrue(CriticalMass.Runtime.Menu.GameSettings.StartsQuiet(0, false));
            Assert.IsFalse(CriticalMass.Runtime.Menu.GameSettings.StartsQuiet(0, true), "a chosen volume stays");
            Assert.IsFalse(CriticalMass.Runtime.Menu.GameSettings.StartsQuiet(3, false), "it has played before");
        }

        [Test]
        public void TheSandboxPressPlaysTheWindUpOfItsClass()
        {
            World w = Sandbox();
            (SoundFeed feed, Rec rec) = Feed(w);
            int me = LocalSeat.Actor;
            World.PushEvent(w, SimEventType.AttackStart, me, -1, w.X[me], w.Z[me], 0);
            Step(w, feed, rec);
            Assert.AreEqual(1, rec.Of("wind_" + w.Actors[me].Cls.ToString().ToLowerInvariant()).Count);
            Assert.AreEqual(0, rec.Of("swing_warrior").Count);
        }

        [Test]
        public void FeedingSoundsLikeHowMuch()
        {
            World w = Sandbox();
            (SoundFeed feed, Rec rec) = Feed(w);
            int[] units = { 1, 2, 4, 5, 9, 10, 24, 25, 195 }, notes = { 1, 2, 2, 3, 3, 4, 4, 5, 5 };
            for (int i = 0; i < units.Length; i++)
            {
                rec.Plays.Clear();
                World.PushEvent(w, SimEventType.DeliverBiomass, LocalSeat.Actor, -1, 0, 0, units[i]);
                Step(w, feed, rec);
                Assert.AreEqual(1, rec.Of("feed_" + notes[i]).Count, units[i] + " units");
            }
            for (int n = 1; n <= 5; n++)
            {
                SynthRecipe r = SynthRecipes.Find("feed_" + n);
                Assert.AreEqual(n * 2, r.Layers.Length);
                for (int i = 2; i < r.Layers.Length; i += 2)
                {
                    Assert.Greater(r.Layers[i].F0, r.Layers[i - 2].F0, "each note is higher");
                    Assert.AreEqual(0.07f, r.Layers[i].Start - r.Layers[i - 2].Start, 1e-4f, "70 ms apart");
                }
            }
        }

        static void Corrupt(World w, double number) => w.Match.Instability = SimResources.BerserkLine(w) * number / DemoHooks.CorruptionMax;

        [Test]
        public void TheCorruptionLadderClimbsAStepAtATimeAndComesDownAgain()
        {
            World w = Sandbox();
            Corrupt(w, 0);
            (SoundFeed feed, Rec rec) = Feed(w);
            float last = 0f, sour = -1f;
            for (int n = 10; n <= 100; n += 10)
            {
                rec.Plays.Clear();
                Corrupt(w, n);
                Step(w, feed, rec, 10);
                List<SoundRequest> up = rec.Of("corrupt_rung"), clash = rec.Of("corrupt_clash");
                Assert.AreEqual(1, up.Count, "one note at " + n);
                Assert.Greater(up[0].Rate, last, "higher at " + n);
                last = up[0].Rate;
                float s = clash.Count > 0 ? clash[0].Gain : 0f;
                Assert.GreaterOrEqual(s, sour, "and never less sour");
                sour = s;
            }
            Assert.Greater(sour, 0.9f);
            rec.Plays.Clear();
            Corrupt(w, 98);   // two points under the last step
            Step(w, feed, rec, 10);
            Assert.AreEqual(0, rec.Plays.Count, "a number resting on a step does not chatter");
            Corrupt(w, 89);
            Step(w, feed, rec, 10);
            Assert.AreEqual(1, rec.Of("corrupt_fall").Count);
            Assert.AreEqual(0, rec.Of("corrupt_rung").Count);
        }

        [Test]
        public void ABigJumpIsAShortRunNeverFasterThanFiveASecond()
        {
            World w = Sandbox();
            Corrupt(w, 0);
            (SoundFeed feed, Rec rec) = Feed(w);
            Corrupt(w, 95);
            Step(w, feed, rec, 90);
            List<SoundRequest> run = rec.Of("corrupt_rung");
            Assert.AreEqual(SandboxSounds.CatchUp, run.Count);
            for (int i = 1; i < run.Count; i++) Assert.GreaterOrEqual((run[i].Tick - run[i - 1].Tick) / w.Config.SimHz, 0.2 - 1e-9);
        }

        static void Pile(World w, int k, int units, int flight, int owner)
        {
            BiomassDemoState s = w.Demo.Biomass;
            s.PileUnits[k] = units;
            s.PileFromX[k] = s.PileFromZ[k] = 1;
            s.PileX[k] = s.PileZ[k] = 5;
            s.PileThrownTick[k] = w.Tick + 1;
            s.PileLandTick[k] = w.Tick + 1 + flight;
            s.PileOwner[k] = owner;
        }

        [Test]
        public void AHeavyHeapThrowsLowAndLoudLandsOnItsTickAndIsFelt()
        {
            World w = Sandbox();
            (SoundFeed feed, Rec rec) = Feed(w);
            Pile(w, 0, 1, 12, LocalSeat.Actor);
            Step(w, feed, rec);
            SoundRequest light = rec.Of("bio_throw")[0];
            Assert.IsTrue(light.Own);
            Assert.AreEqual(1.0, light.X, 1e-9, "from the hands");
            Step(w, feed, rec, 11);
            Assert.AreEqual(0, rec.Of("bio_land").Count, "still in the air");
            Step(w, feed, rec);
            Assert.AreEqual(1, rec.Of("bio_land").Count, "on the tick it lands");
            Assert.AreEqual(0f, rec.Of("bio_land")[0].RumbleMs);
            Step(w, feed, rec, 30);
            Assert.AreEqual(1, rec.Of("bio_land").Count, "once");

            rec.Plays.Clear();
            Pile(w, 1, 195, 12, 3);
            Step(w, feed, rec);
            SoundRequest heavy = rec.Of("bio_throw")[0];
            Assert.IsFalse(heavy.Own, "somebody else's throw is theirs");
            Assert.Greater(heavy.Gain, light.Gain);
            Assert.Less(heavy.Rate, light.Rate);
            Step(w, feed, rec, 12);
            Assert.That(rec.Of("bio_land")[0].RumbleMs, Is.InRange(60f, 140f));

            rec.Plays.Clear();
            Pile(w, 2, 20, 12, LocalSeat.Actor);
            Step(w, feed, rec, 6);
            w.Demo.Biomass.PileUnits[2] = 0;
            Step(w, feed, rec, 20);
            Assert.AreEqual(0, rec.Of("bio_land").Count, "caught in the air: nothing lands");
        }

        [Test]
        public void AHeavierLoadIsHeardInTheFeet()
        {
            Assert.AreEqual(0f, SandboxSounds.StepWeight(0));
            for (int n = 3; n < 200; n++) Assert.LessOrEqual(SandboxSounds.StepWeight(n), SandboxSounds.StepWeight(n + 1));
            Assert.AreEqual(0f, SandboxSounds.RumbleMs(49));
            Assert.AreEqual(60f, SandboxSounds.RumbleMs(50), 1e-3f);
            Assert.AreEqual(140f, SandboxSounds.RumbleMs(500), 1e-3f);
        }

        [Test]
        public void HittingTheYoungKaijuIsAThudAndMissingItIsAMiss()
        {
            World w = Sandbox();
            JuvenileDemoState y = DemoHooks.YoungKaiju(w);
            Assert.IsNotNull(y);
            (SoundFeed feed, Rec rec) = Feed(w);
            int me = LocalSeat.Actor;
            w.X[me] = y.X - 1.5;
            w.Z[me] = y.Z;
            w.Actors[me].SwingFacing = 0;
            World.PushEvent(w, SimEventType.AttackContact, me, -1, w.X[me], w.Z[me], 0);
            Step(w, feed, rec);
            Assert.AreEqual(1, rec.Of("young_hit").Count);
            Assert.AreEqual(0, rec.Of("whiff_swish").Count);
            Assert.AreEqual((int)FeedbackChannel.ImpactSound + 1, rec.Of("young_hit")[0].Feedback);

            rec.Plays.Clear();
            w.Actors[me].SwingFacing = Math.PI;
            World.PushEvent(w, SimEventType.AttackContact, me, -1, w.X[me], w.Z[me], 0);
            Step(w, feed, rec);
            Assert.AreEqual(0, rec.Of("young_hit").Count, "facing away");
            Assert.AreEqual(1, rec.Of("whiff_swish").Count);
        }

        [Test]
        public void EverythingMakesRoomForTheHatch()
        {
            Assert.AreEqual(1f, HatchMix.World(double.NaN, false), "no hatch: nothing changes");
            Assert.AreEqual(1f, HatchMix.Music(double.NaN));
            Assert.AreEqual(1f, HatchMix.Voice(double.NaN));
            Assert.IsFalse(HatchMix.VoiceWaits(double.NaN));
            Assert.AreEqual(1f, HatchMix.World(-2, false));
            Assert.AreEqual(0.35f, HatchMix.World(-0.3, false), 0.01f, "the crowd is down before the break");
            Assert.AreEqual(0.4f, HatchMix.Music(-0.3), 0.01f, "and the score");
            Assert.Less(HatchMix.World(-0.05, false), 0.1f, "one held breath");
            Assert.AreEqual(0.35f, HatchMix.World(1, false), 1e-4f);
            Assert.AreEqual(1f, HatchMix.World(3.3, false));
            Assert.AreEqual(0f, HatchMix.World(0.5, true), "berserk: the world drops out under the roar");
            Assert.AreEqual(0f, HatchMix.Loop(0.5), "and its loop waits");
            Assert.AreEqual(1f, HatchMix.Loop(double.NaN));
            for (double t = -6; t < 4; t += 0.01) Assert.GreaterOrEqual(HatchMix.Own(t, true), HatchMix.World(t, true), "my own sounds sink less");
            Assert.AreEqual(0.9f, HatchMix.KnockGap(6), 1e-4f);
            Assert.AreEqual(0.12f, HatchMix.KnockGap(0), 1e-4f);
        }

        [Test]
        public void TheAnnouncerWaitsForTheRoarAndStillSaysItsLine()
        {
            for (double t = -2.4; t < 1.8; t += 0.1) Assert.IsTrue(HatchMix.VoiceWaits(t), "no line starts at " + t);
            Assert.IsFalse(HatchMix.VoiceWaits(1.8));
            Assert.AreEqual(0f, HatchMix.Voice(HatchMix.Breath), 1e-4f, "a line already running is gone by the held breath");
            // The way the announcer uses it: a line spoken just before, the hatch line queued at the break.
            var q = new AnnouncerQueue();
            q.MarkStarted(AnnouncerLines.For(AnnouncerTrigger.HillTaken), 97);
            q.Enqueue(AnnouncerTrigger.BerserkHatch, 100);
            double said = double.NaN;
            for (double now = 100; now < 110 && double.IsNaN(said); now += 0.05)
            {
                double t = now - 100;
                if (HatchMix.VoiceWaits(t) || !q.CooledDown(now)) q.Hold(now);
                else if (q.TryNext(now, out AnnouncerLine line))
                {
                    Assert.AreEqual(AnnouncerTrigger.BerserkHatch, line.Trigger);
                    said = t;
                }
            }
            Assert.That(said, Is.InRange(HatchMix.VoiceAt, HatchMix.VoiceKeep));
        }

        [Test]
        public void TheHatchClockCountsDownOverAndOnlyOnce()
        {
            World w = Sandbox();
            var clock = new HatchClock();
            Assert.IsTrue(double.IsNaN(clock.Read(w, 0, double.NaN)), "a held egg is not about to hatch");
            Assert.AreEqual(-1.3, clock.Read(w, 0, 1.3), 1e-9, "the button's own countdown");
            w.Match.Hatched = true;
            w.Kaiju.State = KaijuState.Berserk;
            w.Tick++;
            Assert.AreEqual(0, clock.Read(w, 0, double.NaN), 1e-9);
            Assert.IsTrue(clock.Berserk);
            w.Tick += 30;
            Assert.AreEqual(30 / w.Config.SimHz, clock.Read(w, 0, double.NaN), 1e-9);
            w.Tick += 900;
            Assert.IsTrue(double.IsNaN(clock.Read(w, 0, double.NaN)));
            Assert.IsTrue(double.IsNaN(new HatchClock().Read(w, 0, double.NaN)), "a match joined after the hatch has no hatch");
        }

        [Test]
        public void AHatchGetsNoChirpAndTheKaijusMomentsGetTheKaijusSting()
        {
            Assert.IsNull(SoundDirector.StingerCue(MomentId.Hatch, double.NaN));
            Assert.IsNull(SoundDirector.StingerCue(MomentId.TwoDown, 0.5), "nothing chirps over the roar");
            Assert.AreEqual("sting_kaiju", SoundDirector.StingerCue(MomentId.Berserk, double.NaN));
            Assert.AreEqual("sting_small", SoundDirector.StingerCue(MomentId.TwoDown, double.NaN));
        }

        [Test]
        public void TheStrongestRumbleWins()
        {
            Assert.IsFalse(CameraResponse.RumbleWins(1f, 0.3f), "a step never cuts a slam short");
            Assert.IsTrue(CameraResponse.RumbleWins(0.3f, 1f));
        }

        [Test]
        public void TheSandboxSoundsAllocateNothing()
        {
            World w = Sandbox();
            var s = new SandboxSounds();
            var sink = new Quiet();
            Corrupt(w, 0);
            for (int i = 0; i < 60; i++) { w.Tick++; Corrupt(w, i); s.OnTick(w, sink); }   // warm: tables made once
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 300; i++)
            {
                w.Tick++;
                if (i % 40 == 0) Pile(w, 0, 10 + i, 12, 1);
                Corrupt(w, i % 100);
                s.OnTick(w, sink);
            }
            long made = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0L, made);
        }

        sealed class Quiet : ISoundSink
        {
            public void Play(in SoundRequest r) { }
            public void Fuse(int slot, double x, double z, int endTick, int cue) { }
            public void Berserk(bool on, int cue) { }
        }

        /// <summary>Many ticks in one frame ask the audio engine once for each voice: the newest sound of a voice is the one that starts.</summary>
        [Test]
        public void AVoiceStartsOnlyTheNewestSoundOfTheFrame()
        {
            var list = new StartList(3);
            for (int tick = 0; tick < 40; tick++) list.Set(1, new SoundStart { Pitch = tick });
            list.Set(2, new SoundStart { Pitch = 7 });
            Assert.AreEqual(2, list.Waiting);
            Assert.IsFalse(list.Take(0, out _));
            Assert.IsTrue(list.Take(1, out SoundStart s));
            Assert.AreEqual(39f, s.Pitch);
            Assert.IsFalse(list.Take(1, out _), "once");
            list.Clear();
            Assert.AreEqual(0, list.Waiting);
            Assert.IsFalse(list.Take(2, out _), "a stopped sound never starts");
        }

        // ---- the egg's sounds: no match yet, a fault, and the order of the great moment

        const System.Reflection.BindingFlags Inside = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

        /// <summary>A director without an engine: no voices, no clips; what is not set here is null or zero.</summary>
        static SoundDirector BareDirector(params (string field, object value)[] set)
        {
            var d = (SoundDirector)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(SoundDirector));
            foreach ((string field, object value) in set) typeof(SoundDirector).GetField(field, Inside).SetValue(d, value);
            return d;
        }

        static void Call(SoundDirector d, string method, World w)
        {
            try { typeof(SoundDirector).GetMethod(method, Inside).Invoke(d, new object[] { w }); }
            catch (System.Reflection.TargetInvocationException e) { throw e.InnerException; }
        }

        /// <summary>The director is awake before the first match is built: those frames have no world.</summary>
        [TestCase(true)] [TestCase(false)]
        public void BeforeTheFirstMatchThereIsNoEggAndNoFault(bool big)
        {
            try
            {
                HatchMoment.Set(big);
                SoundDirector d = BareDirector(("_eggStir", 7), ("_eggBeat", 20));
                Assert.DoesNotThrow(() => Call(d, "UpdateHatch", null));
                Assert.AreEqual(-1, typeof(SoundDirector).GetField("_eggStir", Inside).GetValue(d), "the last egg's stirs are forgotten");
                Assert.AreEqual(0, typeof(SoundDirector).GetField("_eggBeat", Inside).GetValue(d));
            }
            finally { HatchMoment.ResetForTests(); }
        }

        /// <summary>A fault in the egg's sounds is not hidden, and the tick's own sounds are still asked for.</summary>
        [Test]
        public void AFaultInTheEggsSoundsNeverCostsTheTickItsSounds()
        {
            try
            {
                HatchMoment.Set(true);
                World w = Sandbox();
                var feed = new SoundFeed(World.ActorCapacity(w.Config));
                feed.OnTick(w, new Rec());
                SoundDirector d = BareDirector(("_feed", feed), ("_berserkCue", -1), ("_fuseSlot", new[] { -1, -1, -1, -1 }));
                w.Map.Shrine = null;
                w.Tick++;
                w.Kaiju.State = KaijuState.Berserk;
                Assert.Throws<NullReferenceException>(() => Call(d, "OnTicked", w), "it is not swallowed");
                Assert.AreEqual(SoundTable.EdgeCue(SoundEdge.BerserkLoop), typeof(SoundDirector).GetField("_berserkCue", Inside).GetValue(d), "the feed still had its tick");
            }
            finally { HatchMoment.ResetForTests(); }
        }

        /// <summary>A real hatch, tick by tick: one crack, at the break; then the feet and the roar, each once, in the order of its picture.</summary>
        [TestCase(false)] [TestCase(true)]
        public void TheCrackTheLandingAndTheRoarComeOnceEachAndInOrder(bool big)
        {
            try
            {
                HatchMoment.Set(big);
                World w = Sandbox();
                (SoundFeed feed, Rec rec) = Feed(w);
                var clock = new HatchClock();
                var order = new List<string>();
                double was = double.NaN;
                clock.Read(w, 0, double.NaN);   // it has seen the egg
                DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.HatchNow));
                for (int i = 0; i < 6 * (int)w.Config.SimHz; i++)
                {
                    SimStep.Step(w);
                    double t = clock.Read(w, 0, double.NaN);
                    rec.Plays.Clear();
                    feed.OnTick(w, rec);
                    foreach (SoundRequest r in rec.Of("kaiju_hatch")) { order.Add("crack"); Assert.AreEqual(0, t, 1e-9, "on the break itself"); }
                    if (t >= HatchMix.Land && was < HatchMix.Land) order.Add("feet");
                    if (t >= HatchMix.Roar && was < HatchMix.Roar) order.Add("roar");
                    was = t;
                }
                CollectionAssert.AreEqual(big ? new[] { "crack", "feet", "roar" } : new[] { "crack", "roar", "feet" }, order);
            }
            finally { HatchMoment.ResetForTests(); }
        }

        /// <summary>What runs inside a tick only writes down what starts; the audio engine is asked once a frame, in FlushStarts.</summary>
        [Test]
        public void NoTickTouchesTheAudioEngine()
        {
            string src = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath, "_Game", "Runtime", "Audio", "Sound", "SoundDirector.cs"));
            foreach (string head in new[] { "private void OnTicked(World w)", "public void Play(in SoundRequest r)", "public void Fuse(int slot", "public void Berserk(bool on",
                "private void PlayBehindTick(", "private bool PlayCue(int cue", "private bool PlaySub(int cue", "void UpdateHatch(World w)" })
            {
                int from = src.IndexOf(head, StringComparison.Ordinal);
                Assert.Greater(from, 0, head);
                string body = src.Substring(from, src.IndexOf("\n        }", from, StringComparison.Ordinal) - from);
                foreach (string call in new[] { ".Play()", ".PlayDelayed(", ".Stop()", ".clip =", "SoundSynth.Clip(" })
                    Assert.IsFalse(body.Contains(call), head + " calls " + call);
            }
        }
    }
}
