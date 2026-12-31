using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace CriticalMass.Runtime.View.Art
{
    /// <summary>
    /// Facts about posed bodies, for the automated -demoTour and -poseDoctor runs only (DemoTour turns On). Off, it costs one test of
    /// a static bool per evaluation. It watches one body: whether each evaluation wrote its bones, how far the clips alone turned them
    /// (read before any pose is laid on top) and how far the clip's own time ran. The last two count the drawn frames only (a frame's
    /// last evaluation): a swing is measured with dozens of evaluations nobody sees, and those once passed a frozen swing as moving.
    /// </summary>
    public static class PoseDoctor
    {
        internal const string LogTag = "[CM.PoseDoctor]";
        internal static bool On;

        internal static readonly string[] BoneNames =
        {
            "upperarm.r", "upperleg.l", "spine",   // the three every line names
            "hips", "chest", "head", "upperarm.l", "lowerarm.l", "lowerarm.r", "hand.r", "lowerleg.l", "upperleg.r", "lowerleg.r", "foot.l", "foot.r",
        };

        static ModelView _watch;
        static string _phase;
        static int _every, _evals, _wrote, _firstFrame;
        static Quaternion[] _first, _before, _after, _now;
        static float _turned;
        static string _turnedBone;
        /// <summary>A clip that runs less than this (clip seconds) over a phase, or up to a swing's hit, stands still.</summary>
        const double LeastRun = 0.05;
        static bool _swing, _hit;
        static int _drawnFrame;
        static string _nowClip, _lastClip;
        static double _nowTime, _lastTime, _ran, _ranToHit;

        /// <summary>Watches a body from now on; a line for every `every`th evaluation (0 = none). swing = the clip that must run is the
        /// action on the upper body, and it must run before the hit (Hit), not only after it.</summary>
        internal static void Begin(ModelView m, string phase, int every, bool swing = false)
        {
            _swing = swing;
            _hit = false;
            _drawnFrame = -1;
            _nowClip = _lastClip = null;
            _ran = _ranToHit = 0;
            _watch = m;
            _phase = phase;
            _every = every;
            _evals = _wrote = 0;
            _turned = 0f;
            _turnedBone = "-";
            _first = null;
            _firstFrame = Time.frameCount;
        }

        internal static ModelView Watched => _watch;

        internal static void Evaluate(ModelView m, PlayableGraph graph)
        {
            m.DoctorFrame = Time.frameCount;
            if (!ReferenceEquals(m, _watch)) { graph.Evaluate(0f); return; }
            Transform[] bones = m.DoctorBones();
            _before = Read(bones, _before);
            graph.Evaluate(0f);
            _after = Read(bones, _after);
            _evals++;
            bool wrote = false;
            for (int i = 0; i < bones.Length; i++) wrote |= bones[i] != null && Quaternion.Angle(_before[i], _after[i]) > 0.02f;
            if (wrote) _wrote++;
            if (_drawnFrame != Time.frameCount) Drawn();
            _drawnFrame = Time.frameCount;
            _nowClip = m.DoctorClip(_swing, out _nowTime);
            _now = Read(bones, _now);
            if (_every > 0 && (_evals - 1) % _every == 0)
            {
                var sb = new StringBuilder();
                sb.Append(LogTag).Append(' ').Append(_phase).Append(" frame ").Append(Time.frameCount).Append(" evaluation ").Append(_evals).Append(wrote ? " changed bones:" : " CHANGED NOTHING:");
                for (int i = 0; i < 3; i++)
                    if (bones[i] != null) sb.Append(' ').Append(BoneNames[i]).Append(' ').Append(E(_before[i])).Append(" -> ").Append(E(_after[i]));
                sb.Append(" | ").Append(m.DoctorWeights());
                Debug.Log(sb.ToString());
            }
        }

        /// <summary>Counts the frame that was drawn last: its bones, and how far its clip ran since the drawn frame before it.</summary>
        static void Drawn()
        {
            if (_drawnFrame < 0) return;
            _drawnFrame = -1;
            if (_first == null) _first = (Quaternion[])_now.Clone();
            for (int i = 0; i < _now.Length; i++)
            {
                float a = Quaternion.Angle(_first[i], _now[i]);
                if (a > _turned) { _turned = a; _turnedBone = BoneNames[i]; }
            }
            if (_nowClip != null && _nowClip == _lastClip && _nowTime > _lastTime) _ran += _nowTime - _lastTime;
            _lastClip = _nowClip;
            _lastTime = _nowTime;
        }

        /// <summary>The watched swing lands on this frame.</summary>
        internal static void Hit()
        {
            Drawn();
            _hit = true;
            _ranToHit = _ran;
        }

        /// <summary>What the watched body did since Begin.</summary>
        internal static string Summary()
        {
            Drawn();
            string verdict = Judge(_evals, _wrote, _turned, _swing, _hit, _ran, _ranToHit);
            string clip = _swing ? $"the swing's clip ran {F(_ranToHit)} s up to the hit and {F(_ran)} s in all" : $"the clip ran {F(_ran)} s";
            return $"{_phase}: {verdict}; {Time.frameCount - _firstFrame} frames, {_evals} evaluations, {_wrote} changed bones, {clip}, the clips turned a bone by at most {F(_turned)} deg ({_turnedBone})";
        }

        /// <summary>Pure (tests).</summary>
        public static string Judge(int evals, int wrote, float turned, bool swing, bool hit, double ran, double ranToHit)
        {
            if (evals == 0) return "NEVER EVALUATED";
            if (wrote == 0) return "FROZEN, nothing is written";
            if (swing && !hit) return "NO HIT SEEN";
            if (swing && ranToHit < LeastRun) return "FROZEN, the swing's clip stands still up to the hit";
            if (ran < LeastRun) return "FROZEN, the clip's time stands still";
            return turned < 0.5f ? "FROZEN, one pose is written" : "moves";
        }

        internal static Quaternion[] Read(Transform[] bones, Quaternion[] into)
        {
            if (into == null || into.Length != bones.Length) into = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) into[i] = bones[i] != null ? bones[i].localRotation : Quaternion.identity;
            return into;
        }

        internal static string E(Quaternion q)
        {
            Vector3 e = q.eulerAngles;
            return "(" + F(e.x) + "," + F(e.y) + "," + F(e.z) + ")";
        }

        internal static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public sealed partial class ModelView
    {
        /// <summary>PoseDoctor: the last frame this body's graph was evaluated on (-1 before the first, or when the doctor is off).</summary>
        internal int DoctorFrame = -1;
        private Transform[] _doctorBones;

        internal Transform[] DoctorBones()
        {
            if (_doctorBones != null) return _doctorBones;
            _doctorBones = new Transform[PoseDoctor.BoneNames.Length];
            for (int i = 0; i < _doctorBones.Length; i++) _doctorBones[i] = Bone(PoseDoctor.BoneNames[i]);
            return _doctorBones;
        }

        /// <summary>The heaviest clip on the playables and its time: the upper body's action (null when none is on), else the whole body's.</summary>
        internal string DoctorClip(bool action, out double time)
        {
            string clip = null;
            float most = 0f;
            time = 0;
            if (!_graph.IsValid()) return null;
            if (action)
            {
                if (!_hasUpper || _layers.GetInputWeight(1) <= 0f) return null;
                foreach (KeyValuePair<string, int> kv in _upperIndex)
                    for (int slot = 0; slot < 2; slot++)
                    {
                        int k = kv.Value * 2 + slot;
                        float w = _upper.GetInputWeight(k);
                        if (w > most) { most = w; clip = kv.Key; time = _upperClips[k].GetTime(); }
                    }
                return clip;
            }
            foreach (KeyValuePair<string, int> kv in _index)
            {
                float w = _mixer.GetInputWeight(kv.Value);
                if (w > most) { most = w; clip = kv.Key; time = _clips[kv.Value].GetTime(); }
            }
            return clip;
        }

        /// <summary>The weights and times really on the playables, not the ones asked for.</summary>
        internal string DoctorWeights()
        {
            if (!_graph.IsValid()) return "graph invalid";
            var sb = new StringBuilder();
            foreach (KeyValuePair<string, int> kv in _index)
            {
                float w = _mixer.GetInputWeight(kv.Value);
                if (w != 0f) sb.Append(kv.Key).Append(' ').Append(PoseDoctor.F(w)).Append('@').Append(_clips[kv.Value].GetTime().ToString("0.000", CultureInfo.InvariantCulture)).Append(' ');
            }
            if (_hasUpper)
            {
                sb.Append("| upper ").Append(PoseDoctor.F(_layers.GetInputWeight(1))).Append(": ");
                foreach (KeyValuePair<string, int> kv in _upperIndex)
                    for (int slot = 0; slot < 2; slot++)
                    {
                        int k = kv.Value * 2 + slot;
                        float w = _upper.GetInputWeight(k);
                        if (w != 0f) sb.Append(kv.Key).Append(' ').Append(PoseDoctor.F(w)).Append('@').Append(_upperClips[k].GetTime().ToString("0.000", CultureInfo.InvariantCulture)).Append(' ');
                    }
            }
            return sb.ToString();
        }

        /// <summary>The Animator, the graph and its output.</summary>
        internal string DoctorState()
        {
            if (_animator == null) return "no Animator";
            var sb = new StringBuilder();
            sb.Append("body ").Append(Root.GetInstanceID()).Append(" \"").Append(Root.name).Append("\" active ").Append(Root.activeInHierarchy);
            sb.Append(" | animator ").Append(_animator.GetInstanceID()).Append(" initialized ").Append(_animator.isInitialized).Append(" enabled ").Append(_animator.isActiveAndEnabled)
              .Append(" boundPlayables ").Append(_animator.hasBoundPlayables).Append(" transformHierarchy ").Append(_animator.hasTransformHierarchy).Append(" culling ").Append(_animator.cullingMode)
              .Append(" keepState ").Append(_animator.keepAnimatorStateOnDisable).Append(" animators ").Append(Root.GetComponentsInChildren<Animator>(true).Length);
            Avatar av = _animator.avatar;
            sb.Append(" avatar ").Append(av == null ? "none" : av.name + (av.isValid ? " valid" : " INVALID") + (av.isHuman ? " human" : " generic"));
            if (!_graph.IsValid()) return sb.Append(" | graph INVALID").ToString();
            sb.Append(" | graph playing ").Append(_graph.IsPlaying()).Append(" done ").Append(_graph.IsDone()).Append(" mode ").Append(_graph.GetTimeUpdateMode())
              .Append(" playables ").Append(_graph.GetPlayableCount()).Append(" outputs ").Append(_graph.GetOutputCount());
            if (_graph.GetOutputCountByType<AnimationPlayableOutput>() > 0)
            {
                var o = (AnimationPlayableOutput)_graph.GetOutputByType<AnimationPlayableOutput>(0);
                Playable src = o.GetSourcePlayable();
                sb.Append(" output valid ").Append(o.IsOutputValid()).Append(" weight ").Append(PoseDoctor.F(o.GetWeight())).Append(" target ")
                  .Append(o.GetTarget() == _animator ? "this animator" : o.GetTarget() == null ? "NONE" : "ANOTHER ANIMATOR").Append(" source ").Append(src.IsValid() ? src.GetPlayableType().Name + " " + src.GetPlayState() : "INVALID");
            }
            int transforms = Root.GetComponentsInChildren<Transform>(true).Length, own = Entry.Model.GetComponentsInChildren<Transform>(true).Length;
            sb.Append(" | transforms ").Append(transforms).Append(" (prefab ").Append(own).Append(") anyVisible ").Append(AnyVisible)
              .Append(" evaluated ").Append(Evaluations).Append(" skipped ").Append(SkippedEvaluations);
            return sb.ToString();
        }

        /// <summary>Do the drawn meshes hang on the bones being posed?</summary>
        internal string DoctorSkin()
        {
            var sb = new StringBuilder("skin:");
            foreach (Renderer r in Renderers)
            {
                if (r == null || !r.enabled) continue;
                sb.Append(' ').Append(r.name).Append(" visible ").Append(r.isVisible);
                if (!(r is SkinnedMeshRenderer s)) { sb.Append(" (not skinned)"); continue; }
                int gone = 0, foreign = 0, other = 0;
                Transform[] bones = s.bones;
                foreach (Transform b in bones)
                {
                    if (b == null) gone++;
                    else if (!b.IsChildOf(Transform)) foreign++;
                    else if (Bone(b.name) != b) other++;
                }
                sb.Append(" bones ").Append(bones.Length).Append(" missing ").Append(gone).Append(" of another body ").Append(foreign).Append(" with a double name ").Append(other)
                  .Append(" rootBone ").Append(s.rootBone == null ? "none" : s.rootBone.name + (s.rootBone.IsChildOf(Transform) ? "" : " OF ANOTHER BODY")).Append(';');
            }
            return sb.ToString();
        }

        /// <summary>What the clips themselves are (one line per model).</summary>
        internal string DoctorClips()
        {
            var sb = new StringBuilder();
            sb.Append(Entry.Clips.Length).Append(" clips;");
            foreach (AnimationClip c in Entry.Clips)
                if (c.name == ArtMapping.Idle || c.name == ArtMapping.Run)
                    sb.Append(' ').Append(c.name).Append(" length ").Append(PoseDoctor.F(c.length)).Append(" empty ").Append(c.empty).Append(" legacy ").Append(c.legacy).Append(" human ").Append(c.isHumanMotion)
                      .Append(" rootTransform ").Append(c.hasGenericRootTransform).Append(" motionCurves ").Append(c.hasMotionCurves).Append(" rootCurves ").Append(c.hasRootCurves).Append(';');
            return sb.ToString();
        }
    }
}
