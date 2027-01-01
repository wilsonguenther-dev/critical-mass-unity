using System;
using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// The switch for the big hatch, sandbox matches only; it waits for the owners' yes. A yes is one line: <see cref="Default"/> = true.
    /// On: in its last half minute the egg stirs, first now and then, then more; it glows in the colour of the side that fed it most, its
    /// cracks grow, stones fall from it and its heart beats; it holds its breath, breaks open, and the young kaiju heaves itself out, looks
    /// about, roars and stumbles off until it is awake. Off: the hatch exactly as it was. View only: nothing in the match moves, and
    /// a blow of his still never comes from where he is not. What happens when is in <see cref="HatchStory"/>.
    /// </summary>
    public static class HatchMoment
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;

        static bool? _on;
        static bool _sandbox = true;

        public static bool On => _on ?? (_on = Default || FilmLooks.Asked(FilmLooks.Hatch)).Value;
        /// <summary>It is on and the match on screen is a sandbox match.</summary>
        public static bool Now => On && _sandbox;
        /// <summary>Tests and pictures.</summary>
        public static void Set(bool on) { _on = on; _sandbox = true; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests() { _on = null; _sandbox = true; }

        /// <summary>The match that is drawn. Every owner of a part of the hatch says so before it asks for a time.</summary>
        public static void See(World w) { if (w != null) _sandbox = DemoHooks.On(w); }

        /// <summary>Seconds of the egg's story that are left: the match clock's, or the presenter's button, which plays the last six seconds in
        /// its own short time. Infinite while nothing is coming, NaN once it has hatched.</summary>
        public static double Left(World w, double alpha)
        {
            if (w == null || w.Match.Hatched) return double.NaN;
            double left = double.PositiveInfinity;
            if (w.Match.Phase == MatchPhase.Playing && !DemoHooks.HoldKaiju(w)) left = Math.Max(0, w.Config.HatchSeconds - w.Match.Time - alpha / w.Config.SimHz);
            double button = HatchShot.SecondsLeft;
            return double.IsNaN(button) ? left : Math.Min(left, HatchStory.Pressed(button));
        }

        /// <summary>Everybody looks at the kaiju now: from the held breath until it has grown up and roared.</summary>
        public static bool OnStage(World w, double alpha) => HatchStory.OnStage(HatchClock.Now(w, alpha), HatchStory.Breath) || GrowingUp.Shining(w, out _, out _, out _);

        /// <summary>The same with the last ten seconds before it: no hint stands on the screen then.</summary>
        public static bool NoHints(World w, double alpha) => HatchStory.OnStage(HatchClock.Now(w, alpha), HatchStory.CountFrom) || GrowingUp.Shining(w, out _, out _, out _);

        /// <summary>The player sees the match from behind his own fighter and the kaiju is near: nothing is written over its face and its crest from the held breath
        /// until its roar is over. He is large in that picture, so his own tag is not needed, and the kaiju's bar comes after the roar.</summary>
        public static bool FaceToFace(World w, double alpha)
        {
            if (!Now || !Camera.GroundView.IsActive || HatchShot.On) return false;
            if (!HatchStory.FaceToFace(HatchClock.Now(w, alpha)) && !GrowingUp.Shining(w, out _, out _, out _)) return false;
            int me = LocalSeat.Actor;
            if (me < 0 || me >= w.ActorCount || !w.Actors[me].Alive) return false;
            double dx = w.X[me] - w.Kaiju.X, dz = w.Z[me] - w.Kaiju.Z;
            return dx * dx + dz * dz < HatchStory.FaceReach * HatchStory.FaceReach;
        }

        /// <summary>Whose the egg would be now: the rules' own answer.</summary>
        public static KaijuState Leans(World w) => w.Match.Hatched ? w.Kaiju.State : Kaiju.ResolveHatch(w.Match);

        /// <summary>The way he looks as he comes out (Unity yaw): at the camera above, as ever; but to a player who sees the match from behind his
        /// own fighter, and stands near enough, he turns his face, not his back.</summary>
        public static float FacesYaw(World w)
        {
            int me = LocalSeat.Actor;
            if (!Now || !Camera.GroundView.IsActive || HatchShot.On || me < 0 || me >= w.ActorCount || !w.Actors[me].Alive) return HatchWalk.FaceYaw;
            double dx = w.X[me] - w.Map.Shrine.X, dz = w.Z[me] - w.Map.Shrine.Z, d = dx * dx + dz * dz;
            return d < 1 || d > 20 * 20 ? HatchWalk.FaceYaw : SimSpace.YawDeg(Math.Atan2(dz, dx));
        }

        /// <summary>The way from this place to the player's own fighter (Unity yaw); false when he is not there to be looked at.</summary>
        public static bool ToPlayer(World w, double x, double z, out double yaw)
        {
            int me = LocalSeat.Actor;
            yaw = 0;
            if (me < 0 || me >= w.ActorCount || !w.Actors[me].Alive) return false;
            double dx = w.X[me] - x, dz = w.Z[me] - z, d = dx * dx + dz * dz;
            if (d < 1 || d > 25 * 25) return false;
            yaw = SimSpace.YawDeg(Math.Atan2(dz, dx));
            return true;
        }

        /// <summary>Where the grown one turns for its roar: to the player when he sees the match from behind his fighter, else to the camera above.</summary>
        public static double RoarYaw(World w, double x, double z) =>
            Camera.GroundView.IsActive && !HatchShot.On && ToPlayer(w, x, z, out double yaw) ? yaw : HatchWalk.FaceYaw;

        /// <summary>Fighter i stops to look: where the egg or the new kaiju is from him (rules' coordinates). brace: he bends his knees.</summary>
        public static bool Calls(World w, int i, double alpha, out double dx, out double dz, out bool brace)
        {
            dx = dz = 0;
            brace = false;
            if (!Now) return false;
            double t = HatchClock.Now(w, alpha);
            if (!HatchStory.Looked(t)) return false;
            double x = w.Map.Shrine.X, z = w.Map.Shrine.Z;
            if (t > 0 && HatchWalk.Shown(w, alpha, out double kx, out double kz)) { x = kx; z = kz; }
            dx = x - w.X[i];
            dz = z - w.Z[i];
            double d = Math.Sqrt(dx * dx + dz * dz);
            brace = t > HatchStory.AirAt(d) && t < 1.1 && d < HatchStory.AirReach;
            return d < HatchStory.LookReach && d > 0.5;
        }

        /// <summary>The push of air gets to fighter i within this tick: how his body tips, degrees a second, away from the egg.</summary>
        public static bool AirHits(World w, int i, out Vector2 tip)
        {
            tip = Vector2.zero;
            if (!Now || Effects.FeelGate.ReduceMotion) return false;
            double t = HatchClock.Now(w, 0);
            if (!(t >= 0) || t > 1) return false;
            double dx = w.X[i] - w.Map.Shrine.X, dz = w.Z[i] - w.Map.Shrine.Z, d = Math.Sqrt(dx * dx + dz * dz), at = HatchStory.AirAt(d);
            if (d >= HatchStory.AirReach || t < at || t - 1.0 / w.Config.SimHz >= at) return false;
            Vector3 way = SimSpace.ToWorld(dx, 0, dz) / (float)Math.Max(0.3, d);
            tip = new Vector2(way.x, way.z) * HatchStory.AirTip(d);
            return true;
        }
    }

    /// <summary>
    /// What happens when, as plain functions. left: seconds to the hatch; since: seconds after it. Nothing here knows the World.
    /// </summary>
    public static class HatchStory
    {
        // ---------------------------------------------------------------- before

        /// <summary>The first stir; the number over the egg; the breath is held, over two parts: in, then out; the shell lifts.</summary>
        public const double StirFrom = 30, CountFrom = 10, Breath = 0.7, Drawn = 0.45, Out_ = 0.3, Opens = 0.2;
        /// <summary>The stirs: each a knock from inside. From ten seconds on they come more than twice as often.</summary>
        static readonly double[] Stirs = { 30, 25.5, 21.5, 17.8, 14.2, 11.2, 9.3, 7.6, 6.1, 4.8, 3.6, 2.5, 1.5 };
        public const int StirCount = 13;
        public const float RockDeg = 8f, HopMetres = 0.07f;
        const double RockEvery = 0.34;

        public static double StirAt(int i) => Stirs[i];
        public static double StirLength(int i) => i < 10 ? 0.85 : 0.75;
        /// <summary>0..1: how hard stir i is.</summary>
        public static float Strength(int i) => 0.3f + 0.7f * i / (StirCount - 1);

        /// <summary>The last stir that has begun, -1 = none.</summary>
        public static int Stir(double left)
        {
            int n = -1;
            for (int i = 0; i < StirCount && left <= Stirs[i]; i++) n = i;
            return n;
        }

        /// <summary>How far through stir i (0..1), 1 = it is over.</summary>
        static double Through(int i, double left) => i < 0 ? 1 : Clamp01((Stirs[i] - left) / StirLength(i));

        /// <summary>The egg on its foot: it tips at once, as if struck from inside, and rocks back to rest. Each time to another side.
        /// The last, hard ones lift it off the stone. Still while it holds its breath.</summary>
        public static void Rock(double left, out float deg, out float sideDeg, out float hop)
        {
            int i = Stir(left);
            double u = Through(i, left);
            deg = sideDeg = hop = 0f;
            if (i < 0 || u >= 1 || left <= Breath) return;
            double t = u * StirLength(i);
            deg = (float)(RockDeg * Strength(i) * Math.Exp(-2.6 * t) * (1 - u) * Math.Sin(2 * Math.PI * t / RockEvery));
            sideDeg = i * 137.5f % 360f;
            if (i >= 7 && t < 0.22) hop = (float)(HopMetres * Strength(i) * 4 * (t / 0.22) * (1 - t / 0.22));
        }

        /// <summary>The time in the three crack clips laid end to end (0..4.5): they open a little with each stir and stay so between them.
        /// With the breath the shell draws in, then out again.</summary>
        public static double Cracks(double left)
        {
            const double all = 4.5;
            if (!(left <= StirFrom)) return 0;
            if (left <= Breath)
            {
                const double held = 2.6;
                if (left >= Drawn) return all + (held - all) * Ease((Breath - left) / (Breath - Drawn));
                if (left >= Out_) return held;
                return held + (all - held) * Clamp01((Out_ - left) / (Out_ - Opens));
            }
            int i = Stir(left);
            double from = Opened(i - 1), to = Opened(i);
            return all * (from + (to - from) * Ease(Through(i, left) / 0.5));
        }

        static double Opened(int i) => i < 0 ? 0 : Math.Pow((i + 1.0) / StirCount, 1.25);

        /// <summary>Heart beats since the first stir (the whole part counts them): slow at first, more than twice as fast at the end.</summary>
        public static double Beats(double left)
        {
            if (!(left < StirFrom)) return 0;
            double t = StirFrom - Math.Max(left, Breath);
            return 0.85 * t + 0.0005 * t * t * t;
        }

        /// <summary>0..1: the light of a heart beat, a strong one and a weaker one after it. None while the breath is held.</summary>
        public static float Pulse(double left)
        {
            if (!(left < StirFrom) || left <= Breath) return 0f;
            double b = Beats(left), f = b - Math.Floor(b);
            // The second, weaker light goes as the heart gets faster: there are never more than three brightenings in a second.
            double t = StirFrom - left, second = 0.55 * Clamp01((1.4 - (0.85 + 0.0015 * t * t)) / 0.3);
            return (float)(Math.Exp(-7 * f) + (f > 0.28 ? second * Math.Exp(-9 * (f - 0.28)) : 0));
        }

        /// <summary>0..1: the light from inside. It grows over the half minute, beats with the heart, flares with a stir, all but goes out with
        /// the breath, and is full when the shell opens.</summary>
        public static float Light(double left)
        {
            if (!(left < StirFrom)) return 0f;
            double rest = 0.1 + 0.35 * Clamp01((StirFrom - Math.Max(left, Breath)) / StirFrom);
            if (left <= Breath)
            {
                if (left >= Drawn) return (float)(rest + (0.05 - rest) * Ease((Breath - left) / (Breath - Drawn)));
                return left >= Out_ ? 0.05f : (float)(0.05 + 0.95 * Ease((Out_ - left) / Out_));
            }
            int i = Stir(left);
            double u = Through(i, left), flare = i < 0 ? 0 : 0.35 * Strength(i) * (1 - u) * (1 - u);
            return (float)Math.Min(1, rest * Ease((StirFrom - left) / 0.5) + 0.22 * Pulse(left) + flare);
        }

        /// <summary>After the hatch the light goes with him, over a second.</summary>
        public static float LightAfter(double since) => since < 0 ? 1f : (float)((1 - Ease(since / 1.1)) * (1 - 0.35 * Clamp01(since / 0.2)));

        /// <summary>The light that is drawn: for who asked for no flashes it only grows, to less than half, and does not beat.</summary>
        public static float Shown(double left, double since, bool flat)
        {
            bool whole = !double.IsNaN(left);
            float light = whole ? Light(left) : LightAfter(since);
            return flat ? Mathf.Min(0.45f, whole ? left < StirFrom ? 0.45f * (float)((StirFrom - left) / StirFrom) : 0f : light) : light;
        }

        /// <summary>The egg's story seconds for a button pressed this long before the hatch: six seconds of stirring in the first part, the
        /// breath at its own pace.</summary>
        public static double Pressed(double real)
        {
            const double lead = HatchShot.LeadSeconds, from = 6;
            if (!(real > 0)) return 0;
            return real <= Breath ? real : Breath + (from - Breath) * Math.Min(1, (real - Breath) / (lead - Breath));
        }

        /// <summary>The number over the egg, 0 = none.</summary>
        public static int Count(double left) => left > 0 && left <= CountFrom ? (int)Math.Ceiling(left) : 0;

        // ---------------------------------------------------------------- the painted egg's clips

        /// <summary>What the painted egg plays. calm: reduced motion, it only cracks.</summary>
        public static Dressing.EggStory.Moment Egg(double left, double sinceFed, bool calm)
        {
            if (left <= Opens) return new Dressing.EggStory.Moment(Dressing.EggStory.Burst, Lifted * Clamp01((Opens - left) / Opens));
            double at = Cracks(left);
            if (at > 0)
            {
                int part = Math.Min(2, (int)(at / Dressing.EggStory.CrackSeconds));
                return new Dressing.EggStory.Moment(part == 0 ? Dressing.EggStory.Crack1 : part == 1 ? Dressing.EggStory.Crack2 : Dressing.EggStory.Crack3, at - part * Dressing.EggStory.CrackSeconds);
            }
            return Dressing.EggStory.Before(double.PositiveInfinity, 0f, sinceFed, calm);
        }

        /// <summary>The first tenth of a second of the burst takes two: the plates lift, light stands between them, then they go.</summary>
        public const double Lifted = 0.1;

        public static Dressing.EggStory.Moment EggAfter(double since) =>
            new Dressing.EggStory.Moment(Dressing.EggStory.Burst, Math.Min(Dressing.EggStory.BurstSeconds, Lifted + ShardPace * Math.Max(0, since)));

        /// <summary>The pieces fly and fall this much faster than the artist's clip, so that they lie on the ground when he moves.</summary>
        public const double ShardPace = 1.6;

        /// <summary>How much further out from the middle a piece is than in the clip while it flies: nothing hangs in front of him. 1 again
        /// when it lands.</summary>
        public static float ShardsOut(double since)
        {
            if (!(since > 0) || since >= 0.8) return 1f;
            return 1f + 0.55f * (float)(Ease(since / 0.14) * (1 - Ease((since - 0.3) / 0.5)));
        }

        // ---------------------------------------------------------------- the young kaiju

        /// <summary>He is out and down on the stone; the roar is heard; he leaves; he is where the rules have him; he is awake (the grown one
        /// takes over then and goes on waking in its own way).</summary>
        public const double Landed = 1.15, Roars = 1.8, Leaves = 3.4, Arrives = 5.2, Awake = 8;
        /// <summary>He has found the player and looks at him, from when to when.</summary>
        public const double FindsYou = 2.5, LeavesYou = 3.3;
        /// <summary>His first sound is small; the roar belongs to the grown one.</summary>
        public const float SmallVoice = 0.7f;
        /// <summary>He lies curled in the light this long before he moves.</summary>
        public const double Curled = 0.15;

        // His feet over the stone: one fist over the rim, he hangs there by his weight, then the push and the drop.
        static readonly double[] HeaveAt = { 0.15, 0.42, 0.62, 0.9, 1.15 };
        static readonly float[] HeaveUp = { 0f, 0.38f, 0.3f, 0.85f, 0f };

        public static float Heave(double since)
        {
            if (!(since > HeaveAt[0]) || since >= Landed) return 0f;
            int k = 0;
            while (since > HeaveAt[k + 1]) k++;
            double u = (since - HeaveAt[k]) / (HeaveAt[k + 1] - HeaveAt[k]);
            u = k == HeaveAt.Length - 2 ? u * u : Ease(u);   // the last part is a fall
            return HeaveUp[k] + (HeaveUp[k + 1] - HeaveUp[k]) * (float)u;
        }

        /// <summary>How far he turns his head (degrees) on his first look round: one side, then the other, then ahead for the roar.</summary>
        public static float Look(double since)
        {
            if (since < 0.95 || since > Roars - 0.1) return 0f;
            return since < 1.3 ? -34f : since < 1.62 ? 34f : 0f;
        }

        /// <summary>The bounds of his way: a heavy drop from the stone, a stumble that hardly leaves the ground, one he catches himself with.</summary>
        public static float Bound(int k) => k <= 0 ? 1.0f : k == 1 ? 0.35f : 0.7f;

        /// <summary>He is not awake yet: how his body sways (degrees to the side and forward) this long after the hatch. moving: 0 stands, 1 walks.
        /// Every other second a foot catches and he pitches forward.</summary>
        public static void Stumble(double since, double moving, out float side, out float ahead)
        {
            side = ahead = 0f;
            if (!(since > Landed) || since >= Awake) return;
            double k = (1 - Ease((since - 4.6) / (Awake + GrowingUp.StopsAt - 4.6)))   // steady when he stops to curl up
                 * Clamp01((since - Landed) / 0.3) * (0.35 + 0.65 * Clamp01(moving));
            double f = (since - Leaves) % 1.55, trip = since > Leaves && f < 0.5 ? Math.Sin(Math.PI * f / 0.5) : 0;
            side = (float)(k * (13 * Math.Sin(2 * Math.PI * since / 1.05) + 5 * Math.Sin(2 * Math.PI * since / 0.67 + 1)));
            ahead = (float)(k * 24 * trip * Clamp01(moving));
        }

        /// <summary>Somebody struck him where the rules have him: once he is out of the shell he goes there, so nobody fights thin air for long.</summary>
        public static bool Struck(double since, double hp, double maxHp) => since >= Landed && hp < maxHp - 1e-9;

        // ---------------------------------------------------------------- the others

        /// <summary>Metres: who is this near looks; who is this near feels the air. Metres a second: how fast it comes.</summary>
        public const double LookReach = 13, AirReach = 9, AirSpeed = 16;

        /// <summary>t: seconds from the break, negative before. From the breath until he has roared.</summary>
        public static bool Looked(double t) => t >= -Breath && t < Roars + 0.7;
        /// <summary>t: seconds from the break; lead: from so long before it. Until the growing up, which says for itself how long it lasts.</summary>
        public static bool OnStage(double t, double lead) => t >= -lead && t < Awake + 1;
        /// <summary>t: seconds from the break. From the breath until the grown one has roared, when nothing holds that up (GrowingUp.Shining says when something does).</summary>
        public static bool FaceToFace(double t) => t >= -Breath && t < Art.ArtMapping.HatchlingSeconds + GrowingUp.Over;
        public const double FaceReach = 18;
        public static double AirAt(double metres) => metres / AirSpeed;
        /// <summary>Degrees a second a body is tipped with.</summary>
        public static float AirTip(double metres) => (float)(130 * (1 - Clamp01(metres / AirReach)));

        static double Clamp01(double v) => v > 0 ? v < 1 ? v : 1 : 0;
        static double Ease(double v) { v = Clamp01(v); return v * v * (3 - 2 * v); }
    }
}
