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
    /// a static bool per evaluation. It watches one body: what its bones were before and after each evaluation, whether anything was
    /// written, and how far the clips alone turned them (read before any pose is laid on top).
    /// </summary>
    internal static class PoseDoctor
    {
        internal const string LogTag = "[CM.PoseDoctor]";
        internal static bool On;
        /// <summary>Experiment: a remedy every body gets as it is shown (null = the game as it is).</summary>
        internal static string OnShow;

        internal static readonly string[] BoneNames =
        {
            "upperarm.r", "upperleg.l", "spine",   // the three every line names
            "hips", "chest", "head", "upperarm.l", "lowerarm.l", "lowerarm.r", "hand.r", "lowerleg.l", "upperleg.r", "lowerleg.r", "foot.l", "foot.r",
        };

        static ModelView _watch;
        static string _phase;
        static int _every, _evals, _wrote, _firstFrame;
        static Quaternion[] _first, _before, _after;
        static float _turned;
        static string _turnedBone;

        /// <summary>Watches a body from now on; a line for every `every`th evaluation (0 = none).</summary>
        internal static void Begin(ModelView m, string phase, int every)
        {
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
            if (_first == null) _first = (Quaternion[])_after.Clone();
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                float a = Quaternion.Angle(_first[i], _after[i]);
                if (a > _turned) { _turned = a; _turnedBone = BoneNames[i]; }
            }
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

        /// <summary>What the watched body did since Begin.</summary>
        internal static string Summary()
        {
            string verdict = _evals == 0 ? "NEVER EVALUATED" : _wrote == 0 ? "FROZEN, nothing is written" : _turned < 0.5f ? "FROZEN, one pose is written" : "moves";
            return $"{_phase}: {verdict}; {Time.frameCount - _firstFrame} frames, {_evals} evaluations, {_wrote} changed bones, the clips turned a bone by at most {F(_turned)} deg ({_turnedBone})";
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

        /// <summary>
        /// Asks the graph for two moments of a clip, each time after turning every bone by hand, so three cases tell apart: nothing is
        /// written (the hand-turned bones stay), one fixed pose is written, or the clip plays. The bones are put back afterwards.
        /// </summary>
        internal string DoctorSample(string clip, out bool plays)
        {
            plays = false;
            if (!HasClip(clip)) return "no clip " + clip;
            Transform[] bones = DoctorBones();
            Quaternion[] keep = PoseDoctor.Read(bones, null);
            Quaternion[] a = At(0.0, out int wroteA, out bool ranA), b = At(_length[_index[clip]] * 0.5, out int wroteB, out bool ranB);
            float moved = 0f, fromPrefab = 0f;
            string where = "-";
            Transform prefab = Entry.Model.transform;
            int n = 0;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                n++;
                float d = Quaternion.Angle(a[i], b[i]);
                if (d > moved) { moved = d; where = PoseDoctor.BoneNames[i]; }
                Transform src = prefab.Find(PathOf(Root.transform, bones[i]));
                if (src != null) fromPrefab = Mathf.Max(fromPrefab, Quaternion.Angle(a[i], src.localRotation));
                bones[i].localRotation = keep[i];
            }
            plays = wroteA > 0 && wroteB > 0 && moved > 5f;
            string said = plays ? "PLAYS" : wroteA + wroteB == 0 ? "WRITES NOTHING" : "WRITES ONE POSE";
            return $"{said} ({clip} start to middle turns {PoseDoctor.F(moved)} deg at {where}; bones written {wroteA} and {wroteB} of {n}; Evaluate said {ranA} {ranB}; {PoseDoctor.F(fromPrefab)} deg from the prefab's own pose)";

            Quaternion[] At(double t, out int wrote, out bool ran)
            {
                var hand = new Quaternion[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                    if (bones[i] != null) { bones[i].localRotation = keep[i] * Quaternion.Euler(23f, 31f, 17f); hand[i] = bones[i].localRotation; }
                BeginPose();
                Pose(clip, t, 1f, true);
                ran = Evaluate(true);
                Quaternion[] got = PoseDoctor.Read(bones, null);
                wrote = 0;
                for (int i = 0; i < bones.Length; i++) if (bones[i] != null && Quaternion.Angle(got[i], hand[i]) > 0.5f) wrote++;
                return got;
            }
        }

        internal static readonly string[] DoctorCures = { "nothing", "graph-stop-play", "output-again", "animator-off-on", "body-off-on", "rebind", "child", "graph-rebuilt" };

        /// <summary>One candidate remedy on this body.</summary>
        internal void DoctorCure(string cure)
        {
            if (_animator == null || !_graph.IsValid()) return;
            switch (cure)
            {
                case "graph-stop-play": _graph.Stop(); _graph.Play(); break;
                case "output-again":
                {
                    var o = (AnimationPlayableOutput)_graph.GetOutputByType<AnimationPlayableOutput>(0);
                    Playable src = o.GetSourcePlayable();
                    o.SetTarget(null);
                    o.SetTarget(_animator);
                    o.SetSourcePlayable(src);
                    break;
                }
                case "animator-off-on": _animator.enabled = false; _animator.enabled = true; break;
                case "body-off-on": Root.SetActive(false); Root.SetActive(true); break;
                case "rebind": _animator.Rebind(); break;
                case "child": new GameObject("Doctor Child").transform.SetParent(Root.transform, false); break;
                case "graph-rebuilt": DoctorRebuild(); break;
            }
        }

        /// <summary>The same graph as the constructor's, made again on the same Animator.</summary>
        private void DoctorRebuild()
        {
            _graph.Destroy();
            _graph = PlayableGraph.Create(Root.name + " again");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(_graph, "anim", _animator);
            _mixer = AnimationMixerPlayable.Create(_graph, _clips.Length);
            for (int i = 0; i < _clips.Length; i++) { _clips[i] = Again(Entry.Clips[i]); _graph.Connect(_clips[i], 0, _mixer, i); }
            if (!_hasUpper) output.SetSourcePlayable(_mixer);
            else
            {
                _upper = AnimationMixerPlayable.Create(_graph, _upperClips.Length);
                foreach (KeyValuePair<string, int> kv in _upperIndex)
                    for (int slot = 0; slot < 2; slot++)
                    {
                        int k = kv.Value * 2 + slot;
                        _upperClips[k] = Again(Entry.Clips[_index[kv.Key]]);
                        _graph.Connect(_upperClips[k], 0, _upper, k);
                    }
                _layers = AnimationLayerMixerPlayable.Create(_graph, 2);
                _graph.Connect(_mixer, 0, _layers, 0);
                _graph.Connect(_upper, 0, _layers, 1);
                _layers.SetInputWeight(0, 1f);
                _layers.SetInputWeight(1, 0f);
                _layers.SetLayerMaskFromAvatarMask(1, _mask);
                output.SetSourcePlayable(_layers);
            }
            _graph.Play();

            AnimationClipPlayable Again(AnimationClip c)
            {
                AnimationClipPlayable p = AnimationClipPlayable.Create(_graph, c);
                p.SetApplyFootIK(false);
                p.SetSpeed(0);
                return p;
            }
        }
    }
}
