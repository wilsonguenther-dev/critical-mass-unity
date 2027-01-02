using System;

namespace CriticalMass.Runtime.Audio.Sound
{
    /// <summary>
    /// Distance maths for the top-down camera (pure; tests). Distances are world units on the ground plane from the
    /// gameplay camera's focus point. Far sounds lose highs (one-pole low-pass on each voice) and big blasts arrive late.
    /// </summary>
    public static class SoundSpace
    {
        public const float OpenCutoff = 22000f, FarCutoff = 1400f;
        /// <summary>Blasts farther than DelayStart arrive (d - DelayStart) / DelaySpeed seconds late, at most MaxDelay.</summary>
        public const float DelayStart = 14f, DelaySpeed = 260f, MaxDelay = 0.22f;
        public const float PanWidth = 0.75f;

        /// <summary>Near and far distances of a range (Ui has no attenuation).</summary>
        public static void Range(SoundRange r, out float near, out float far)
        {
            switch (r)
            {
                case SoundRange.Near: near = 6f; far = 28f; return;
                case SoundRange.Mid: near = 9f; far = 40f; return;
                case SoundRange.Far: near = 14f; far = 70f; return;
                case SoundRange.Huge: near = 22f; far = 140f; return;
                default: near = 1e6f; far = 2e6f; return;
            }
        }

        /// <summary>1 within near, 0 at far, a smooth square falloff between.</summary>
        public static float Gain(float d, float near, float far)
        {
            if (d <= near) return 1f;
            if (d >= far) return 0f;
            float t = (d - near) / (far - near);
            return (1f - t) * (1f - t);
        }

        /// <summary>Stereo pan -1..1 from the ground offset (dx, dz) to the sound and the camera's flattened right vector.</summary>
        public static float Pan(float dx, float dz, float rightX, float rightZ)
        {
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d < 0.5f) return 0f;
            float rl = (float)Math.Sqrt(rightX * rightX + rightZ * rightZ);
            if (rl < 1e-5f) return 0f;
            float p = (dx * rightX + dz * rightZ) / (d * rl);
            // Fade the pan in over the first few units so sounds at the focus stay centred.
            float spread = d < 4f ? d / 4f : 1f;
            return Clamp(p * PanWidth * spread, -1f, 1f);
        }

        /// <summary>Low-pass cutoff (Hz) for a distance: open within near, sliding to FarCutoff at far.</summary>
        public static float LowPass(float d, float near, float far)
        {
            if (d <= near) return OpenCutoff;
            float t = d >= far ? 1f : (d - near) / (far - near);
            return OpenCutoff * (float)Math.Pow(FarCutoff / OpenCutoff, t);
        }

        /// <summary>Arrival delay (s) of a distant blast.</summary>
        public static float Delay(float d) => d <= DelayStart ? 0f : Math.Min(MaxDelay, (d - DelayStart) / DelaySpeed);

        // ---- b15: top-down screen space. The camera looks down at an angle, so "toward the camera" (below the screen
        // centre) is where the view shows least ground and where off-screen threats come from. Sounds are placed by where
        // they are ON SCREEN: pan by screen x, distance by screen distance (scaled to world units at the centre row, so a
        // sound left or right of the focus keeps its old distance), and below the centre a darker, slightly quieter voice.

        /// <summary>At the bottom edge (and past it) a sound's low-pass cutoff is this share of its distance cutoff ...</summary>
        public const float BelowCutoffShare = 0.4f;
        /// <summary>... and its level drops by this many dB (scaled linearly from the centre row).</summary>
        public const float BelowDb = -2f;
        /// <summary>The "behind you" tick plays at most once per this many seconds.</summary>
        public const float BehindTickGap = 1.5f;

        /// <summary>
        /// Placement from viewport coordinates (vx, vy in 0..1, 0.5 = centre; behind the camera pass vy = -1). aspect =
        /// width / height; unitsPerHalfHeight = world units from the centre to the top edge at the centre row's scale.
        /// Out: pan -1..1, distance (world units), below = 0 above the centre row, 1 at the bottom edge, up to 2 past it.
        /// </summary>
        public static void Screen(float vx, float vy, float aspect, float unitsPerHalfHeight, out float pan, out float dist, out float below)
        {
            float ox = (vx - 0.5f) * 2f, oy = (vy - 0.5f) * 2f;
            float sx = ox * aspect, d = (float)Math.Sqrt(sx * sx + oy * oy);
            dist = d * unitsPerHalfHeight;
            // pan by screen x, faded in over the first few units so sounds at the focus stay centred
            float spread = dist < 4f ? dist / 4f : 1f;
            pan = Clamp(ox * PanWidth * spread, -1f, 1f);
            below = Clamp(-oy, 0f, 2f);
        }

        /// <summary>The distance cutoff darkened for a sound below the centre row (open above it).</summary>
        public static float DepthCutoff(float cutoff, float below)
        {
            float b = Clamp(below, 0f, 1f);
            return cutoff * (1f - (1f - BelowCutoffShare) * b);
        }

        /// <summary>The level for a sound below the centre row (1 above it, BelowDb at the bottom edge and past it).</summary>
        public static float DepthGain(float below) => (float)Math.Pow(10.0, BelowDb * Clamp(below, 0f, 1f) / 20.0);

        /// <summary>A threat past the bottom edge (off screen, toward the camera), not the player's own sound, and the last tick
        /// long enough ago.</summary>
        public static bool BehindYou(bool threat, bool own, float below, double now, double lastTick) =>
            threat && !own && below > 1f && now - lastTick >= BehindTickGap;

        /// <summary>
        /// Voice priority: the cue's base, +40 for the player's own actions, +25 for a threat to the player (a wind-up at
        /// them, a blast or mine beside them), +20 x how loud it will be after distance.
        /// </summary>
        public static float Priority(int basePriority, float audibleGain, bool own, bool threat) =>
            basePriority + (own ? 60f : 0f) + (threat ? 30f : 0f) + 20f * Clamp(audibleGain, 0f, 1f);   // integration batch 4: +60 / +30 so a quiet own footstep and a near wind-up both beat a full-volume crowd hit (45 + 20), as SoundCoverageTests asks

        /// <summary>
        /// Crowd gain: with more than CrowdFree other voices playing, everything that is not the player's own sound is
        /// scaled by sqrt(CrowdFree / busy) so 32 fighters add up to a mix, not a wall.
        /// </summary>
        public const int CrowdFree = 8;
        public static float Crowd(int busy, bool own) => own || busy <= CrowdFree ? 1f : (float)Math.Sqrt(CrowdFree / (double)busy);

        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
    }

    /// <summary>Why the planner turned a request down (tests, the budget report).</summary>
    public enum VoiceRefusal : byte { None, Cooldown, CueCap, FrameCap, Outranked, Inaudible, Muted, Reserved }

    /// <summary>
    /// The voice limiter (pure; tests): a fixed number of voices, per-cue voice caps and cooldowns, a cap on new voices
    /// per frame, and priority stealing. The player's own actions skip cooldowns (a 30 ms repeat guard stays) and steal
    /// the oldest voice of their own cue when it is at its cap. Times are wall seconds. No allocation after construction.
    /// </summary>
    public sealed class VoicePlanner
    {
        public const double OwnRepeatGuard = 0.03;
        public const int StartsPerFrame = 8;

        private struct Slot { public int Cue; public float Priority; public double Started, Ends; public bool Own; }

        /// <summary>
        /// px lane F (2026-11-22): voices kept free for the local player's own sounds. The crowd may only take a free voice
        /// while more than this many are free; an own sound always gets one (a free voice, else the weakest crowd voice
        /// whatever its priority, else the oldest own voice). So at 32 fighters MY impact, hurt and confirm are never dropped.
        /// 0 for a bare planner (the old rules); FromTable sets DefaultOwnReserve.
        /// </summary>
        public int OwnReserve { get; set; }
        public const int DefaultOwnReserve = 4;

        private readonly Slot[] _slots;
        private readonly double[] _lastPlay;
        private readonly int[] _maxVoices;
        private readonly float[] _cooldown;
        private int _frame = int.MinValue, _startsThisFrame;

        public int Capacity => _slots.Length;
        public int Started { get; private set; }
        public int Refused { get; private set; }
        public int Stolen { get; private set; }
        public VoiceRefusal LastRefusal { get; private set; }

        public VoicePlanner(int voices, int[] maxVoicesPerCue, float[] cooldownPerCue)
        {
            _slots = new Slot[Math.Max(1, voices)];
            for (int i = 0; i < _slots.Length; i++) { _slots[i].Cue = -1; _slots[i].Ends = double.NegativeInfinity; }
            _maxVoices = maxVoicesPerCue;
            _cooldown = cooldownPerCue;
            _lastPlay = new double[maxVoicesPerCue.Length];
            for (int i = 0; i < _lastPlay.Length; i++) _lastPlay[i] = double.NegativeInfinity;
        }

        /// <summary>Builds a planner from the sound table's caps and cooldowns.</summary>
        public static VoicePlanner FromTable(int voices)
        {
            int n = SoundTable.Cues.Length;
            var max = new int[n];
            var cd = new float[n];
            for (int i = 0; i < n; i++) { max[i] = Math.Max(1, SoundTable.Cues[i].MaxVoices); cd[i] = SoundTable.Cues[i].Cooldown; }
            return new VoicePlanner(voices, max, cd) { OwnReserve = Math.Min(DefaultOwnReserve, Math.Max(0, voices / 4)) };
        }

        public bool Busy(int slot, double now) => slot >= 0 && slot < _slots.Length && _slots[slot].Ends > now;
        public int CueOf(int slot) => slot >= 0 && slot < _slots.Length ? _slots[slot].Cue : -1;
        public float PriorityOf(int slot) => slot >= 0 && slot < _slots.Length ? _slots[slot].Priority : 0f;

        public int BusyCount(double now)
        {
            int n = 0;
            for (int i = 0; i < _slots.Length; i++) if (_slots[i].Ends > now) n++;
            return n;
        }

        public int Playing(int cue, double now)
        {
            int n = 0;
            for (int i = 0; i < _slots.Length; i++) if (_slots[i].Cue == cue && _slots[i].Ends > now) n++;
            return n;
        }

        /// <summary>Marks a frame boundary for the per-frame start cap.</summary>
        public void BeginFrame(int frame)
        {
            if (frame == _frame) return;
            _frame = frame;
            _startsThisFrame = 0;
        }

        /// <summary>
        /// Asks for a voice for cue at priority, lasting length seconds from now. Returns the slot (its previous sound, if
        /// any, is stopped by the caller) or -1 with LastRefusal set.
        /// </summary>
        public int Request(int cue, float priority, double now, double length, bool own)
        {
            LastRefusal = VoiceRefusal.None;
            if (cue < 0 || cue >= _lastPlay.Length) return Refuse(VoiceRefusal.Inaudible);
            double since = now - _lastPlay[cue];
            if (own ? since < OwnRepeatGuard : since < _cooldown[cue]) return Refuse(VoiceRefusal.Cooldown);
            if (!own && _startsThisFrame >= StartsPerFrame) return Refuse(VoiceRefusal.FrameCap);

            int same = 0, oldestSame = -1, free = -1, weakest = -1, freeCount = 0, weakestCrowd = -1, oldestOwn = -1;
            double oldestStart = double.MaxValue, oldestOwnStart = double.MaxValue;
            float weakestP = float.MaxValue, weakestCrowdP = float.MaxValue;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].Ends <= now)
                {
                    if (free < 0) free = i;
                    freeCount++;
                    continue;
                }
                if (_slots[i].Own) { if (_slots[i].Started < oldestOwnStart) { oldestOwnStart = _slots[i].Started; oldestOwn = i; } }
                else if (_slots[i].Priority < weakestCrowdP) { weakestCrowdP = _slots[i].Priority; weakestCrowd = i; }
                if (_slots[i].Cue == cue)
                {
                    same++;
                    if (_slots[i].Started < oldestStart) { oldestStart = _slots[i].Started; oldestSame = i; }
                }
                if (_slots[i].Priority < weakestP) { weakestP = _slots[i].Priority; weakest = i; }
            }

            int slot;
            if (same >= _maxVoices[cue])
            {
                if (!own) return Refuse(VoiceRefusal.CueCap);
                slot = oldestSame; // the player's own sound replaces its oldest copy
                Stolen++;
            }
            else if (free >= 0 && (own || freeCount > OwnReserve)) slot = free;
            else if (weakest >= 0 && weakestP < priority)
            {
                slot = weakest;
                Stolen++;
            }
            else if (own && OwnReserve > 0 && (weakestCrowd >= 0 || oldestOwn >= 0))
            {
                slot = weakestCrowd >= 0 ? weakestCrowd : oldestOwn;   // px lane F: my own sound is never dropped
                Stolen++;
            }
            else return Refuse(free >= 0 ? VoiceRefusal.Reserved : VoiceRefusal.Outranked);

            _slots[slot].Cue = cue;
            _slots[slot].Own = own;
            _slots[slot].Priority = priority;
            _slots[slot].Started = now;
            _slots[slot].Ends = now + Math.Max(0.01, length);
            _lastPlay[cue] = now;
            _startsThisFrame++;
            Started++;
            return slot;
        }

        /// <summary>The voice stopped early (pause flush, mute, a loop ended).</summary>
        public void Release(int slot)
        {
            if (slot < 0 || slot >= _slots.Length) return;
            _slots[slot].Ends = double.NegativeInfinity;
            _slots[slot].Cue = -1;
            _slots[slot].Own = false;
        }

        public void ReleaseAll()
        {
            for (int i = 0; i < _slots.Length; i++) Release(i);
        }

        private int Refuse(VoiceRefusal why)
        {
            LastRefusal = why;
            Refused++;
            return -1;
        }
    }

    /// <summary>
    /// Ducking targets (pure; tests): effects dip under announcer lines and harder under a big-moment takeover; ambience
    /// dips more; the player's own sounds and stingers dip least. Smoothed by the director.
    /// </summary>
    public static class DuckMix
    {
        public const float AnnouncerSfx = 0.72f, AnnouncerAmbience = 0.6f, MomentSfx = 0.5f, MomentAmbience = 0.35f, OwnFloor = 0.82f;
        /// <summary>Gain moves toward its target at this rate (per second, exponential).</summary>
        public const float Speed = 10f;

        public static float Target(SoundBus bus, bool own, bool announcer, bool moment)
        {
            if (bus == SoundBus.Stinger || bus == SoundBus.Ui) return 1f;
            float g = 1f;
            if (bus == SoundBus.Ambience)
            {
                if (announcer) g = Math.Min(g, AnnouncerAmbience);
                if (moment) g = Math.Min(g, MomentAmbience);
                return g;
            }
            if (announcer) g = Math.Min(g, AnnouncerSfx);
            if (moment) g = Math.Min(g, MomentSfx);
            if (own) g = Math.Max(g, OwnFloor);
            return g;
        }

        public static float Step(float current, float target, float dt)
        {
            float k = 1f - (float)Math.Exp(-Speed * Math.Max(0f, dt));
            return current + (target - current) * k;
        }
    }

    /// <summary>
    /// a1-sounds: the switches of the sound pass. The first group mends plain faults (a wrong or missing sound) and is on;
    /// the last is a new sound character and stays off until someone has listened to it in Unity. View only.
    /// </summary>
    public static class SoundLab
    {
        /// <summary>Steps follow what the ground LOOKS like (paved path = stone, bare earth = dirt, a built bridge = wood),
        /// not only the rules' cell. Off = the cell only.</summary>
        public static bool PaintedSteps = true;
        /// <summary>The crowd's steps share a small budget (StepGround.CrowdAllows), so 32 fighters never fill the voices.</summary>
        public static bool CrowdStepBudget = true;
        /// <summary>The water bed also plays beside open water (the shore), not only beside waterfalls.</summary>
        public static bool ShoreWater = true;
        /// <summary>A blow on the Kaiju sounds like a blow: rock under the weapon, and my own weapon impact when it is mine.</summary>
        public static bool KaijuHitFeedback = true;
        /// <summary>NEW CHARACTER, OFF: far from the camera the Kaiju's steps and yawn swap to soft, low distant twins that
        /// carry across the whole island (cues marked Lab in the table).</summary>
        public static bool KaijuFar = false;
    }

    /// <summary>a1-sounds (pure; tests): which step sound a foot makes, and how many crowd steps may sound at once.</summary>
    public static class StepGround
    {
        /// <summary>Indices into SoundTable.StepCues.</summary>
        public const int Grass = 0, Wood = 1, Stone = 2, Dirt = 3, Water = 4;
        /// <summary>Crowd steps playing at once: this many for a foot within CrowdNearDistance of the camera's focus, fewer farther out.</summary>
        public const int CrowdNear = 4, CrowdFar = 2;
        public const float CrowdNearDistance = 10f;

        /// <summary>The step under a foot. cell: the rules' surface; painted: what the ground shows there; onBuiltBridge: a
        /// Builder's bridge under the foot; onPad: the team's stone pad.</summary>
        public static int Index(CriticalMass.Runtime.View.Effects.Surface cell, CriticalMass.Runtime.View.GroundStuff painted, bool onBuiltBridge, bool onPad)
        {
            switch (cell)
            {
                case CriticalMass.Runtime.View.Effects.Surface.Wood: return Wood;
                case CriticalMass.Runtime.View.Effects.Surface.Stone: return Stone;
                case CriticalMass.Runtime.View.Effects.Surface.Dirt: return Dirt;
                case CriticalMass.Runtime.View.Effects.Surface.Water: return Water;
            }
            if (onBuiltBridge) return Wood;
            if (onPad) return Stone;
            switch (painted)
            {
                case CriticalMass.Runtime.View.GroundStuff.Stone: return Stone;
                case CriticalMass.Runtime.View.GroundStuff.Wood: return Wood;
                case CriticalMass.Runtime.View.GroundStuff.Earth:
                case CriticalMass.Runtime.View.GroundStuff.Spoilt: return Dirt;
            }
            return Grass;
        }

        /// <summary>May one more crowd step start, with this many steps playing and the foot this far from the focus?</summary>
        public static bool CrowdAllows(int stepsPlaying, float distance) => stepsPlaying < (distance <= CrowdNearDistance ? CrowdNear : CrowdFar);
    }
}
