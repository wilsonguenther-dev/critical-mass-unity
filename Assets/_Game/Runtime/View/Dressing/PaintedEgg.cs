using System;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// What the painted egg does and when (pure). It rests, shivers when it is fed, shakes and cracks before the hatch and bursts with it.
    /// The three crack clips are one story of 4.5 seconds; HATCH NOW plays all of it in its own 1.3. The burst starts a fifth of a
    /// second before the hatch: the shell opens and the heart flares, and the baby climbs out of the light, not through whole plates.
    /// </summary>
    public static class EggStory
    {
        public const string Crack1 = "Crack1", Crack2 = "Crack2", Crack3 = "Crack3", Burst = "Burst";
        /// <summary>One crack clip, all three, the burst until its last piece lies still, and how long before the hatch the burst begins.</summary>
        public const double CrackSeconds = 1.5, CracksSeconds = 3 * CrackSeconds, BurstSeconds = 80 / 30.0, BurstEarly = 0.2;
        /// <summary>Before the cracks it only shakes; that starts when the old egg's shaking did.</summary>
        public const double ShakeFrom = ShrineEgg.ShakeSeconds, FedSeconds = 0.8, EaseSeconds = 0.2;
        /// <summary>The pieces that fell off the pedestal lie this long, then shrink away: fighters walk there.</summary>
        public const double PiecesLie = 2.0, PiecesGo = 1.0;
        /// <summary>The clock can run past the hatch for a moment before the hatch is seen. After more than this nothing is coming (the sandbox can hold the hatch).</summary>
        public const double LateSeconds = 0.25;

        /// <summary>Its foot over the place of the old egg (the top of the pedestal), and the turn that shows its face to the match camera.</summary>
        public const float Lift = 0.09f, YawDeg = 45f;
        /// <summary>Under this height below its foot a piece has fallen off the pedestal.</summary>
        public const float OffPedestal = -0.4f;

        /// <summary>One clip over the resting one.</summary>
        public readonly struct Moment
        {
            public readonly string Clip;
            public readonly double Seconds;
            /// <summary>0..1; the resting clip takes the rest.</summary>
            public readonly float Share;

            public Moment(string clip, double seconds, double share = 1)
            {
                Clip = clip;
                Seconds = seconds;
                Share = (float)Math.Max(0, Math.Min(1, share));
            }
        }

        /// <summary>Before the hatch. left: seconds to it by the match clock; stir: ShrineEgg.Stir, 0 or 0.35..1 while HATCH NOW runs up;
        /// sinceFed: seconds since the last meal; still: no shaking (reduced motion).</summary>
        public static Moment Before(double left, float stir, double sinceFed, bool still)
        {
            double burst = double.NegativeInfinity, crack = double.NegativeInfinity;
            if (left > -LateSeconds)
            {
                burst = BurstEarly - Math.Max(0, left);
                crack = burst + CracksSeconds;
            }
            if (stir > 0f)
            {
                double gone = Math.Max(0, Math.Min(1, (stir - 0.35) / 0.65)) * HatchShot.LeadSeconds, run = HatchShot.LeadSeconds - BurstEarly;
                burst = Math.Max(burst, gone - run);
                crack = Math.Max(crack, gone / run * CracksSeconds);
            }
            if (burst >= 0) return new Moment(Burst, burst);
            if (crack >= 0)
            {
                int part = Math.Min(2, (int)(crack / CrackSeconds));
                return new Moment(part == 0 ? Crack1 : part == 1 ? Crack2 : Crack3, crack - part * CrackSeconds, crack / EaseSeconds);
            }
            double shake = left > -LateSeconds ? ShakeFrom - left : -1;
            if (!still && shake >= 0) return new Moment(ArtMapping.Shake, shake, Math.Min(shake, -crack) / EaseSeconds);
            if (!still && sinceFed >= 0 && sinceFed < FedSeconds) return new Moment(ArtMapping.Shake, sinceFed, Math.Min(sinceFed, FedSeconds - sinceFed) / EaseSeconds);
            return new Moment(ArtMapping.Idle, 0, 0);
        }

        /// <summary>After the hatch.</summary>
        public static Moment After(double sinceHatch) => new Moment(Burst, Math.Min(BurstSeconds, BurstEarly + Math.Max(0, sinceHatch)));

        // The artist's own numbers, a frame each: the file cannot carry a bone that changes size.
        static readonly float[] Heart = { 1f, 1.11f, 1.22f, 1.168f, 1.046f, 0.9f, 0.683f, 0.389f, 0.131f, 0.02f };

        /// <summary>The size of the glowing heart: it swells, then the light is gone with the baby.</summary>
        public static float HeartSize(in Moment m)
        {
            if (m.Clip != Burst) return 1f;
            double f = Math.Max(0, m.Seconds * 30);
            int i = (int)Math.Min(f, Heart.Length - 1), j = Math.Min(i + 1, Heart.Length - 1);
            return Heart[i] + (Heart[j] - Heart[i]) * (float)Math.Min(1, f - i);
        }

        /// <summary>The size of a piece that fell off the pedestal, 1 until it goes.</summary>
        public static float FallenSize(double sinceHatch)
        {
            double u = Math.Max(0, Math.Min(1, (sinceHatch + BurstEarly - BurstSeconds - PiecesLie) / PiecesGo));
            return (float)(1 - u * u * (3 - 2 * u));
        }

        /// <summary>1 on the pedestal, 0 before it reaches the paving: the size of a piece that falls while the egg is whole, by its height over
        /// the pedestal's top (pure).</summary>
        public static float CrumblesAt(float y) => Mathf.Clamp01((y - OffPedestal + 0.35f) / 0.35f);

        /// <summary>Nothing moves any more.</summary>
        public static bool Over(double sinceHatch) => sinceHatch + BurstEarly >= BurstSeconds + PiecesLie + PiecesGo;

        /// <summary>The seconds left, smooth between two ticks: the match clock moves a tick at a time, and it can be held.</summary>
        public static double Smooth(double last, double clock, double dt, double tick) =>
            double.IsNaN(last) ? clock : Math.Max(clock - tick, Math.Min(clock, last - dt));
    }

    /// <summary>
    /// The painted egg as it is drawn: one body of 49 loose pieces, made with the scenery while the match loads and never again. ShrineEgg
    /// owns it. The corruption is the one number of the grown kaiju's material: purple climbs from the puddle to the tip.
    /// </summary>
    public sealed class PaintedEgg
    {
        const string HeartBone = "Core";
        const float Reach = 5f;   // the furthest piece lands 4.2 m out

        readonly ModelView _model;
        readonly Transform _heart;
        readonly Transform[] _pieces;
        readonly Vector3[] _size;
        readonly bool[] _fell, _gone;   // off the pedestal after the burst; crumbled before it
        readonly Vector3 _heartSize;
        readonly MaterialPropertyBlock _paint = new MaterialPropertyBlock();
        double _purple = double.NaN, _lastSim = double.NaN, _left = double.NaN, _fedAt = double.NegativeInfinity;
        int _shown = -1, _meals = int.MaxValue;
        bool _still, _posed;

        public ModelView Model => _model;
        public int Pieces => _pieces.Length;
        /// <summary>What it played last, and the corruption it wears (0..1).</summary>
        public EggStory.Moment Now { get; private set; }
        public float Purple => _shown / 200f;

        /// <summary>null without the model.</summary>
        public static PaintedEgg Build(Transform parent, ArtEntry entry) => entry != null && entry.Model != null ? new PaintedEgg(parent, entry) : null;

        PaintedEgg(Transform parent, ArtEntry entry)
        {
            _model = new ModelView(entry, parent, "Painted Egg");
            _model.Transform.localPosition = new Vector3(0f, EggStory.Lift, 0f);
            _model.SetFacing(Quaternion.Euler(0f, EggStory.YawDeg, 0f));
            _model.SetMaterial(ArtMaterials.ForGlow(_model.Spec, ArtMapping.GlowNeutral));
            _paint.SetVector(KaijuTypeLook.ToneProperty, Vector4.one);
            KaijuLook.Painted.Apply(_paint, 0f);
            _heart = _model.Bone(HeartBone);
            _heartSize = _heart != null ? _heart.localScale : Vector3.one;
            var pieces = new System.Collections.Generic.List<Transform>();
            foreach (Renderer r in _model.Renderers)
            {
                if (!(r is SkinnedMeshRenderer s)) continue;
                // The pieces fly further than the egg is wide; without this they vanish when the pedestal leaves the picture.
                Transform root = s.rootBone != null ? s.rootBone : s.transform;
                s.localBounds = new Bounds(Vector3.zero, Vector3.one * (2f * Reach / Mathf.Max(1e-4f, Mathf.Abs(root.lossyScale.x))));
                foreach (Transform b in s.bones)
                    if (b != null && IsPiece(b.name) && !pieces.Contains(b)) pieces.Add(b);
            }
            _pieces = pieces.ToArray();
            _size = new Vector3[_pieces.Length];
            _fell = new bool[_pieces.Length];
            _gone = new bool[_pieces.Length];
            for (int i = 0; i < _pieces.Length; i++) _size[i] = _pieces[i].localScale;
        }

        /// <summary>P00 to P38 and Q00 to Q22 are the pieces of the shell; Root, Shell and Core stay.</summary>
        public static bool IsPiece(string bone) => bone.Length == 3 && (bone[0] == 'P' || bone[0] == 'Q') && char.IsDigit(bone[1]) && char.IsDigit(bone[2]);

        /// <summary>One frame. sinceHatch: NaN before the hatch, infinite for who joined later; meals: how much it has eaten in all; corruption 0..1.</summary>
        public void Show(double sinceHatch, double sim, double secondsLeft, double tick, float stir, int meals, double corruption)
        {
            double dt = double.IsNaN(_lastSim) || sim < _lastSim ? 0 : sim - _lastSim;
            bool jumped = double.IsNaN(_lastSim) || sim < _lastSim;
            _lastSim = sim;
            double ease = dt / KaijuAnimator.PurpleSeconds;
            _purple = jumped || double.IsNaN(_purple) ? corruption : _purple + Math.Max(-ease, Math.Min(ease, corruption - _purple));
            int purple = (int)Math.Round(_purple * 200);
            if (purple != _shown)
            {
                _shown = purple;
                KaijuLook.SetCorruption(_paint, purple / 200f);
                foreach (Renderer r in _model.Renderers) if (r != null) r.SetPropertyBlock(_paint);
            }

            bool hatched = !double.IsNaN(sinceHatch);
            if (hatched && _still) return;
            if (!hatched)
            {
                if (meals > _meals) _fedAt = sim;
                _meals = meals;
                _left = EggStory.Smooth(jumped ? double.NaN : _left, secondsLeft, dt, tick);
                if (_still) { _still = false; for (int i = 0; i < _pieces.Length; i++) { _fell[i] = _gone[i] = false; _pieces[i].localScale = _size[i]; } }
                Now = HatchMoment.Now ? HatchStory.Egg(_left, sim - _fedAt, FeelGate.ReduceMotion) : EggStory.Before(_left, stir, sim - _fedAt, FeelGate.ReduceMotion);
            }
            else
            {
                if (FeelGate.ReduceMotion) sinceHatch = double.PositiveInfinity;
                Now = HatchMoment.Now ? HatchStory.EggAfter(sinceHatch) : EggStory.After(sinceHatch);
            }

            _model.BeginPose();
            _model.Pose(Now.Clip, Now.Seconds, Now.Share, Now.Clip == ArtMapping.Shake);
            _model.Pose(ArtMapping.Idle, sim, 1f - Now.Share, true);
            bool resting = Now.Share <= 0f && _posed && Application.isPlaying && !_model.AnyVisible;
            if (!_model.Evaluate(!resting)) return;
            _posed = true;
            if (_heart != null) _heart.localScale = _heartSize * EggStory.HeartSize(Now);
            if (!hatched) { Crumble(); return; }
            for (int i = 0; i < _pieces.Length; i++) if (_gone[i]) _pieces[i].localScale = Vector3.zero;
            float wide = HatchMoment.Now ? HatchStory.ShardsOut(sinceHatch) : 1f;
            if (wide > 1f)
                for (int i = 0; i < _pieces.Length; i++)
                {
                    Vector3 p = _model.Transform.InverseTransformPoint(_pieces[i].position);
                    if (p.x * p.x + p.z * p.z < 0.04f) continue;
                    _pieces[i].position = _model.Transform.TransformPoint(new Vector3(p.x * wide, p.y, p.z * wide));
                }
            if (Now.Seconds < EggStory.BurstSeconds) return;
            float left = EggStory.FallenSize(sinceHatch);
            for (int i = 0; i < _pieces.Length; i++)
            {
                if (!_fell[i]) _fell[i] = _model.Transform.InverseTransformPoint(_pieces[i].position).y < EggStory.OffPedestal;
                if (_fell[i] && !_gone[i]) _pieces[i].localScale = _size[i] * left;
            }
            _still = EggStory.Over(sinceHatch);
        }

        /// <summary>A piece that comes off before the hatch crumbles as it falls: it lay on the paving for four seconds, black on light stone,
        /// and looked like a hole in it.</summary>
        void Crumble()
        {
            for (int i = 0; i < _pieces.Length; i++)
            {
                float k = EggStory.CrumblesAt(_model.Transform.InverseTransformPoint(_pieces[i].position).y);
                _gone[i] = k <= 0f;
                _pieces[i].localScale = _gone[i] ? Vector3.zero : _size[i] * k;
            }
        }

        /// <summary>The egg is painted lime and its picture has no mask: above 1.5 the shader (CMToonKaijuLook) colours its lime seams too.</summary>
        public const float SeamsToo = 2f;
        Vector4 _glow, _light, _glowSet;
        bool _tinted;
        float _pale;

        /// <summary>HatchMoment: its crystals, seams and heart in the colours of whom it leans to, as bright as the light inside. The change from
        /// one side to the other takes about half a second.</summary>
        public void Tint(KaijuState leans, float light, float dt)
        {
            // Purple climbs over it by itself (the corruption); what it leaves free shines pale in one that will be wild.
            KaijuLook look = leans == KaijuState.Azure ? KaijuLook.Azures : leans == KaijuState.Crimson ? KaijuLook.Crimson : leans == KaijuState.Berserk ? KaijuLook.Wilds : KaijuLook.Nobodys;
            float k = _tinted ? 1f - Mathf.Exp(-6f * Mathf.Max(0f, dt)) : 1f;
            _glow = Vector4.Lerp(_glow, look.Glow, k);
            _light = Vector4.Lerp(_light, look.Light, k);
            _pale = Mathf.Lerp(_pale, leans == KaijuState.Berserk ? 1f : 0f, k);
            float purple = Mathf.Min(_shown / 200f, 1f - 0.24f * _pale);   // its tip and top seams stay light: purple on purple ground could not be seen
            Vector4 set = _glow * (0.75f + 0.85f * light);
            set.w = SeamsToo;
            if (_tinted && (set - _glowSet).sqrMagnitude < 1e-5f) return;
            _tinted = true;
            _glowSet = set;
            KaijuLook.SetCrystals(_paint, set, _light);
            KaijuLook.SetCorruption(_paint, purple);
            foreach (Renderer r in _model.Renderers) if (r != null) r.SetPropertyBlock(_paint);
        }

        public void Dispose() => _model.Dispose();
    }
}
