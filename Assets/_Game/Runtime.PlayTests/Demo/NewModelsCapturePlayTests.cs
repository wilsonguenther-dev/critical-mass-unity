using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using CameraView = CriticalMass.Runtime.Camera.CameraView;
using GroundView = CriticalMass.Runtime.Camera.GroundView;
using Object = UnityEngine.Object;

namespace CriticalMass.Runtime.PlayTests.Demo
{
    /// <summary>
    /// Pictures of the five new fighters and the young kaiju for a person to look at, 38 degrees down. Two sets: every model side by side
    /// at fixed moments (sheet-*.png), and the real sandbox match (match-*.png). Needs a graphics device, so it runs in the
    /// graphics leg on GitHub, and the files come back in that leg's results under new-models/. On a Mac:
    ///   Unity -batchmode -projectPath . -runTests -testPlatform PlayMode -testFilter NewModelsCapturePlayTests
    /// with CM_CAPTURE_DIR set to a folder. The checks here are small on purpose: something was drawn, and it is the model asked for.
    /// </summary>
    [Category("RequiresGpu")]
    public sealed class NewModelsCapturePlayTests
    {
        const float Pitch = 38f, Fov = 35f;
        const int W = 1920, H = 1080;
        static readonly Vector3 Stage = new Vector3(4000f, 0f, 4000f);
        static readonly Color Back = new Color(0.36f, 0.42f, 0.34f, 1f);

        static string Dir
        {
            get
            {
                string d = Environment.GetEnvironmentVariable("CM_CAPTURE_DIR");
                if (!string.IsNullOrEmpty(d)) return d;
                return Application.platform == RuntimePlatform.LinuxEditor
                    ? Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "PlayMode", "new-models")
                    : Path.Combine(Application.temporaryCachePath, "new-models");
            }
        }

        SanityWorld _w;
        UnityEngine.Camera _cam;
        RenderTexture _rt;
        readonly List<Object> _made = new List<Object>();
        readonly List<ModelView> _models = new List<ModelView>();

        [TearDown]
        public void TearDown()
        {
            foreach (ModelView m in _models) m.Dispose();
            _models.Clear();
            foreach (Object o in _made) if (o != null) Object.Destroy(o);
            _made.Clear();
            if (_rt != null) { _rt.Release(); Object.Destroy(_rt); _rt = null; }
            _cam = null;
            JuvenileModel.SetForTests(null);
            ArtMapping.SetNewMinerForTests(null);
            ArtMapping.SetNewWarriorForTests(null);
            ArtMapping.SetNewFarmerForTests(null);
            ArtMapping.SetNewDemolitionsForTests(null);
            ArtMapping.SetNewBuilderForTests(null);
            ArtMapping.SetNewHealerForTests(null);
            GroundView.ViewOverride = null;
            SanityWorld.Reset();
            _w = null;
        }

        /// <summary>The committed catalog is rebuilt when the Editor opens; if this run got here first, add the models in memory.</summary>
        static void Catalog()
        {
#if UNITY_EDITOR
            ArtCatalog cat = ArtCatalog.Load();
            Assert.IsNotNull(cat, "no art catalog");
            var all = new List<ArtEntry>(cat.Entries);
            foreach (string key in new[] { ArtMapping.MinerNew, ArtMapping.WarriorNew, ArtMapping.FarmerNew, ArtMapping.DemolitionsNew, ArtMapping.BuilderNew, ArtMapping.HealerNew, ArtMapping.YoungKaijuHatchling, ArtMapping.YoungKaijuJuvenile })
            {
                if (cat.Find(key) != null) continue;
                string path = ArtMapping.Spec(key).AssetPath;
                var clips = new List<AnimationClip>();
                foreach (Object o in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview__", StringComparison.Ordinal)) clips.Add(c);
                all.Add(new ArtEntry { Key = key, Model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path), Clips = clips.ToArray() });
            }
            // The grown kaiju keeps its key when its body is changed, so the committed catalog may still hold the other one.
            string grown = ArtMapping.Spec(ArtMapping.KaijuAdult).AssetPath;
            ArtEntry was = cat.Find(ArtMapping.KaijuAdult);
            if (was == null || UnityEditor.AssetDatabase.GetAssetPath(was.Model) != grown)
            {
                all.Remove(was);
                AnimationClip[] moves = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(grown).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
                all.Add(new ArtEntry { Key = ArtMapping.KaijuAdult, Model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(grown), Clips = moves });
            }
            cat.Entries = all.ToArray();
#endif
        }

        IEnumerator Sandbox(ClassId cls = ClassId.Miner)
        {
            SanityWorld.Trace = true;   // two runs stopped for good between the load and the first picture, without a line
            Catalog();
            GroundView.ViewOverride = CameraView.TopDown;
            MatchSetupChoice c = MatchSetupChoice.Default;
            c.Team = TeamId.Azure;
            c.Class = cls;
            GameFlow.QueueMatch(PlayModes.ToChoice(MatchMode.Sandbox, c, 5), SanityWorld.SanitySeed);
            _w = new SanityWorld();
            yield return _w.Load();
            Assert.IsTrue(DemoHooks.On(_w.W), "a sandbox match");
            var go = new GameObject("New Models Camera");
            _made.Add(go);
            _cam = go.AddComponent<UnityEngine.Camera>();
            UnityEngine.Camera main = UnityEngine.Camera.main;
            Assert.IsNotNull(main, "no game camera");
            _cam.CopyFrom(main);
            _cam.orthographic = false;
            _cam.fieldOfView = Fov;
            _cam.enabled = false;
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            _cam.targetTexture = _rt;
            _cam.aspect = W / (float)H;
        }

        /// <summary>Looks at a point from the game's side of the map, 38 degrees down unless told otherwise, showing `tall` units from top to bottom.</summary>
        void Aim(Vector3 at, float tall, float pitch = Pitch)
        {
            float yaw = UnityEngine.Camera.main != null ? UnityEngine.Camera.main.transform.eulerAngles.y : 0f;
            Quaternion q = Quaternion.Euler(pitch, yaw, 0f);
            float far = tall * 0.5f / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
            _cam.transform.SetPositionAndRotation(at - q * Vector3.forward * far, q);
        }

        /// <summary>One picture may take this long. A picture on GitHub's processor takes a second or two.</summary>
        const double SlowSeconds = 20;

        /// <summary>
        /// The first picture of a set, small, one part at a time: a part that takes for ever is the last line in the log, and one that
        /// is far too slow fails here, before the full size. (A frame cannot be stopped from inside, so the parts are named first.)
        /// </summary>
        void SmallFirst(string name, List<ModelView> row)
        {
            var parts = new List<Renderer>();
            var lined = new List<Material>();
            if (row != null)
                foreach (ModelView m in row)
                    foreach (Renderer r in m.Renderers)
                    {
                        if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r.forceRenderingOff) continue;
                        parts.Add(r);
                        foreach (Material mat in r.sharedMaterials)
                            if (mat != null && mat.GetShaderPassEnabled(FighterLod.OutlinePass) && !lined.Contains(mat)) lined.Add(mat);
                    }
            void Lines(bool on) { foreach (Material m in lined) m.SetShaderPassEnabled(FighterLod.OutlinePass, on); }
            void Only(Func<Renderer, bool> which) { foreach (Renderer r in parts) r.forceRenderingOff = !which(r); }
            bool Face(Renderer r) => FighterLod.RoleOf(r.name) == FighterLod.Role.Face;
            var small = new RenderTexture(W / 6, H / 6, 24, RenderTextureFormat.ARGB32);
            _cam.targetTexture = small;
            try
            {
                if (parts.Count > 0)
                {
                    Lines(false);
                    Only(r => false); Timed(name + ", small: floor and world");
                    Only(r => !Face(r)); Timed(name + ", small: and the bodies, no lines");
                    Only(Face); Timed(name + ", small: and the faces, no lines");
                    Lines(true);
                    Only(r => !Face(r)); Timed(name + ", small: and the bodies with lines");
                    Only(r => true);
                }
                Timed(name + ", small: everything");
            }
            finally
            {
                Lines(true);
                Only(r => true);
                _cam.targetTexture = _rt;
                _cam.aspect = W / (float)H;
                small.Release();
                Object.Destroy(small);
            }
        }

        /// <summary>Draws, waits until it is really drawn (reading a pixel back does that), logs the time; far too slow fails.</summary>
        void Timed(string what)
        {
            SanityWorld.Say("draw: " + what);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            _cam.Render();
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = _cam.targetTexture;
            var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
            one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            RenderTexture.active = old;
            Object.Destroy(one);
            double s = clock.Elapsed.TotalSeconds;
            Debug.Log("[NewModels] " + s.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + " s: " + what);
            Assert.Less(s, SlowSeconds, what + " takes far too long to draw");
        }

        Color32[] Shoot(string name)
        {
            Timed(name + ", the picture");
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = _rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = old;
            Directory.CreateDirectory(Dir);
            string path = Path.Combine(Dir, name + ".png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            var seen = new HashSet<int>();
            Color32[] px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i += 101) seen.Add((px[i].r >> 4) << 8 | (px[i].g >> 4) << 4 | px[i].b >> 4);
            Object.Destroy(tex);
            Debug.Log("[NewModels] " + path + ", " + seen.Count + " colours");
            Assert.Greater(seen.Count, name.StartsWith("sheet-") ? 60 : 12, name + " is an empty picture, or its models are black");
            return px;
        }

        // ------------------------------------------------------------------------------------------------ side by side

        void Floor()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            _made.Add(floor);
            floor.transform.position = Stage;
            floor.transform.localScale = new Vector3(12f, 1f, 12f);
            foreach (Renderer r in floor.GetComponents<Renderer>())
            {
                r.material.color = Back;
                if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", Back);
            }
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Back;
            Aim(Stage, 10f);
            Timed("the floor alone");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator EveryModelAtFixedMoments()
        {
            yield return Sandbox();
            Floor();
            FeelClip hit = FeelLook.ClipOf(ArtMapping.Spec(ArtMapping.MinerNew).ClipSource, ArtMapping.Attack2HChop);
            // idle, run, attack held, attack at the hit, hurt, carry; the old Miner's own chop hits at its shared moment
            var fighter = new (string, float)[] { (ArtMapping.Idle, 0.3f), (ArtMapping.Run, 0.12f), (ArtMapping.Attack2HChop, (float)hit.HoldAt),
                (ArtMapping.Attack2HChop, (float)hit.HitAt), (ArtMapping.Hit, 0.12f), (ArtMapping.Carry, 0.2f) };
            var old = new (string, float)[] { (ArtMapping.Idle, 0.3f), (ArtMapping.Run, 0.2f), (ArtMapping.Attack2HChop, 0.4f),
                (ArtMapping.Attack2HChop, ClipFacts.Contact(ArtMapping.Attack2HChop, 0.7f)), (ArtMapping.Hit, 0.2f), (ArtMapping.Carry, 0.2f) };
            // idle, two moments of the walk, a turn, looking about, the roar
            var young = new (string, float)[] { (JuvenileModel.Idle, 0.5f), (JuvenileModel.Walk, 0.1f), (JuvenileModel.Walk, 0.6f), (JuvenileModel.TurnLeft, 0.4f),
                (JuvenileModel.LookAround, 1.5f), (JuvenileModel.Roar, 0.87f) };
            yield return Sheet("sheet-miner-new-blue", ArtMapping.MinerNew, TeamId.Azure, 1f, fighter, 2.6f);
            yield return Sheet("sheet-miner-new-red", ArtMapping.MinerNew, TeamId.Crimson, 1f, fighter, 2.6f);
            yield return Sheet("sheet-miner-old-blue", ArtMapping.Miner, TeamId.Azure, 1f, old, 2.6f);
            // the same moments for the Warrior, then his shield up; his cleaver sticks out a long way, so they stand further apart
            FeelClip sweep = FeelLook.ClipOf(ArtMapping.Spec(ArtMapping.WarriorNew).ClipSource, ArtMapping.AttackSlice);
            var warrior = new (string, float)[] { (ArtMapping.Idle, 0.3f), (ArtMapping.Run, 0.12f), (ArtMapping.AttackSlice, (float)sweep.HoldAt),
                (ArtMapping.AttackSlice, (float)sweep.HitAt), (ArtMapping.Hit, 0.12f), (ArtMapping.Blocking, 0.2f) };
            var oldWarrior = new (string, float)[] { (ArtMapping.Idle, 0.3f), (ArtMapping.Run, 0.2f), (ArtMapping.AttackSlice, 0.3f),
                (ArtMapping.AttackSlice, ClipFacts.Contact(ArtMapping.AttackSlice, 0.5f)), (ArtMapping.Hit, 0.2f), (ArtMapping.Blocking, 0.2f) };
            yield return Sheet("sheet-warrior-new-blue", ArtMapping.WarriorNew, TeamId.Azure, 1f, warrior, 3.2f);
            yield return Sheet("sheet-warrior-new-red", ArtMapping.WarriorNew, TeamId.Crimson, 1f, warrior, 3.2f);
            yield return Sheet("sheet-warrior-old-blue", ArtMapping.Warrior, TeamId.Azure, 1f, oldWarrior, 3.2f);
            foreach (YoungKaijuBody b in new[] { YoungKaijuBody.Current, YoungKaijuBody.Hatchling, YoungKaijuBody.Juvenile })
            {
                string key = JuvenileModel.KeyOf(b);
                yield return Sheet("sheet-young-kaiju-" + b.ToString().ToLowerInvariant(), key, TeamId.Azure, JuvenileModel.HeightU / ArtMapping.Spec(key).Height, young, 6f);
            }
        }

        /// <summary>The new Farmer, Demolitions Expert, Builder and Healer: idle, run, attack held, attack at the hit, their own job (root seeds, throw, build, heal), carry; blue, red, and the old one.
        /// A test of its own, so each stays well inside its time.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TheLaterFightersAtFixedMoments([Values(ClassId.Farmer, ClassId.Demolitions, ClassId.Builder, ClassId.Healer)] ClassId cls)
        {
            yield return Sandbox();
            Floor();
            string was = null, now = null, other = null, name = cls.ToString().ToLowerInvariant();
            switch (cls)
            {
                case ClassId.Farmer: (was, now, other) = (ArtMapping.Farmer, ArtMapping.FarmerNew, ArtMapping.Cast); break;
                case ClassId.Demolitions: (was, now, other) = (ArtMapping.Demolitions, ArtMapping.DemolitionsNew, ArtMapping.Throw); break;
                case ClassId.Builder: (was, now, other) = (ArtMapping.Builder, ArtMapping.BuilderNew, ArtMapping.UseItem); break;
                case ClassId.Healer: (was, now, other) = (ArtMapping.Healer, ArtMapping.HealerNew, ArtMapping.Mend); break;
            }
            string swing = cls == ClassId.Healer ? ArtMapping.Attack : ArtMapping.ClassClips(cls).Attack, before = cls == ClassId.Healer ? ArtMapping.Cast : other;   // the old Healer mends with her cast
            FeelClip hit = FeelLook.ClipOf(ArtMapping.Spec(now).ClipSource, swing);
            var fresh = new (string, float)[] { (ArtMapping.Idle, 0.3f), (ArtMapping.Run, 0.12f), (swing, (float)hit.HoldAt), (swing, (float)hit.HitAt), (other, 0.4f), (ArtMapping.Carry, 0.2f) };
            var old = new (string, float)[] { (ArtMapping.Idle, 0.3f), (ArtMapping.Run, 0.2f), (swing, 0.3f), (swing, ClipFacts.Contact(swing, 0.5f)), (before, 0.4f), (ArtMapping.Carry, 0.2f) };
            yield return Sheet("sheet-" + name + "-new-blue", now, TeamId.Azure, 1f, fresh, 3.2f);
            yield return Sheet("sheet-" + name + "-new-red", now, TeamId.Crimson, 1f, fresh, 3.2f);
            yield return Sheet("sheet-" + name + "-old-blue", was, TeamId.Azure, 1f, old, 3.2f);
        }

        /// <summary>The new grown kaiju: every side; then its moves (standing, walking, claw, slam, roar); waking up; half and
        /// fully corrupted. For a person to look at: the crystals of each side, the purple, a head that hangs, nothing torn.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TheGrownKaiju()
        {
            if (!ArtMapping.NewKaijuAdult) Assert.Ignore("the old body is switched on");
            yield return Sandbox();
            Floor();
            const string Idle = ArtMapping.Idle, Walk = ArtMapping.Walk;
            var sides = new[] { KaijuState.Azure, KaijuState.Crimson, KaijuState.Neutral, KaijuState.Berserk };
            yield return Kaiju("sheet-grown-kaiju-sides", 4, i => (Idle, 0.5f, sides[i], sides[i] == KaijuState.Berserk ? 1f : 0f));
            var moves = new (string, float)[] { (Walk, 0.3f), (Walk, 1.0f), (ArtMapping.Swipe, 0.467f), (ArtMapping.Slam, 0.2f), (ArtMapping.Roar, 1.6f), (ArtMapping.KO, 1.9f) };
            yield return Kaiju("sheet-grown-kaiju-azure", 6, i => (moves[i].Item1, moves[i].Item2, KaijuState.Azure, 0f));
            yield return Kaiju("sheet-grown-kaiju-crimson", 6, i => (moves[i].Item1, moves[i].Item2, KaijuState.Crimson, 0f));
            var waking = new (string, float)[] { (KaijuGait.WakeIdle, 1f), (KaijuGait.WakeIdle, 3.9f), (KaijuGait.WakeWalk, 0.9f), (KaijuGait.WakeWalk, 2.6f), (KaijuGait.WakeWalkHalf, 1.2f), (Walk, 0.5f) };
            yield return Kaiju("sheet-grown-kaiju-waking", 6, i => (waking[i].Item1, waking[i].Item2, KaijuState.Neutral, 0f));
            var half = new (string, float)[] { (KaijuGait.CorruptIdleHalf, 1f), (KaijuGait.CorruptIdleHalf, 4f), (KaijuGait.CorruptWalkHalf, 0.8f), (KaijuGait.CorruptWalkHalf, 3f) };
            yield return Kaiju("sheet-grown-kaiju-corruption-50", 4, i => (half[i].Item1, half[i].Item2, i < 2 ? KaijuState.Azure : KaijuState.Crimson, 0.5f));
            var full = new (string, float)[] { (KaijuGait.CorruptIdle, 1f), (KaijuGait.CorruptIdle, 4f), (KaijuGait.CorruptWalk, 0.8f), (KaijuGait.CorruptWalk, 3f) };
            yield return Kaiju("sheet-grown-kaiju-corruption-100", 4, i => (full[i].Item1, full[i].Item2, KaijuState.Berserk, 1f));
        }

        IEnumerator Kaiju(string name, int count, Func<int, (string Clip, float At, KaijuState State, float Corruption)> of)
        {
            const float Gap = 6.4f;
            float yaw = UnityEngine.Camera.main.transform.eulerAngles.y;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            var row = new List<ModelView>();
            for (int i = 0; i < count; i++)
            {
                (string clip, float at, KaijuState state, float corruption) = of(i);
                var m = new ModelView(ArtCatalog.Load().Find(ArtMapping.KaijuAdult), null, name + " " + i);
                _models.Add(m);
                row.Add(m);
                m.SetMaterial(ArtMaterials.ForGlow(m.Spec, ArtMapping.KaijuGlow(state)));
                var paint = new MaterialPropertyBlock();
                paint.SetVector(KaijuTypeLook.ToneProperty, Vector4.one);
                KaijuLook.Of(state).Apply(paint, corruption);
                foreach (Renderer r in m.Renderers)
                {
                    r.SetPropertyBlock(paint);
                    int worried = r is SkinnedMeshRenderer s ? s.sharedMesh.GetBlendShapeIndex(m.Spec.WorriedShape) : -1;
                    if (worried >= 0) ((SkinnedMeshRenderer)r).SetBlendShapeWeight(worried, WorriedFace.Worry(corruption) * 100f);
                }
                m.SetActive(true);
                m.Transform.position = Stage + right * ((i - (count - 1) * 0.5f) * Gap);
                m.SetFacing(Quaternion.Euler(0f, yaw + 180f - 30f, 0f));
                Assert.IsTrue(m.HasClip(clip), clip);
                m.BeginPose();
                m.Pose(clip, at, 1f, false);
                m.Evaluate(true);
            }
            yield return null;
            Aim(Stage + Vector3.up * 2.4f, Mathf.Max(9f, count * Gap * H / W * 1.04f));
            SmallFirst(name, row);
            _cam.Render();
            yield return null;
            Shoot(name);
            foreach (ModelView m in row) m.SetActive(false);
        }

        IEnumerator Sheet(string name, string key, TeamId team, float scale, (string Clip, float At)[] moments, float gap)
        {
            ArtEntry e = ArtCatalog.Load().Find(key);
            Assert.IsNotNull(e, key + " is not in the art catalog");
            float yaw = UnityEngine.Camera.main.transform.eulerAngles.y;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            var row = new List<ModelView>();
            for (int i = 0; i < moments.Length; i++)
            {
                var m = new ModelView(e, null, name + " " + i);
                _models.Add(m);
                row.Add(m);
                m.SetMaterial(m.Spec.Kind == ArtKind.Kaiju ? ArtMaterials.ForGlow(m.Spec, JuvenileModel.Glow) : ArtMaterials.ForTeam(m.Spec, team));
                m.SetActive(true);
                m.Transform.position = Stage + right * ((i - (moments.Length - 1) * 0.5f) * gap);
                m.Transform.localScale = m.BaseScale * scale;
                m.SetFacing(Quaternion.Euler(0f, yaw + 180f - 30f, 0f));   // toward the camera, a little to one side
                Animator a = m.Root.GetComponent<Animator>();
                if (a != null) a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            yield return null;
            for (int i = 0; i < row.Count; i++)
            {
                if (!row[i].HasClip(moments[i].Clip)) { Debug.Log("[NewModels] " + key + " has no " + moments[i].Clip + ": drawn idle"); moments[i].Clip = ArtMapping.Idle; }
                row[i].BeginPose();
                row[i].Pose(moments[i].Clip, moments[i].At, 1f, false);
                row[i].Evaluate(true);
            }
            yield return null;
            Aim(Stage + Vector3.up * (0.9f * scale), moments.Length * gap * H / W * 1.04f);
            foreach (ModelView m in row) InFrame(m, name);
            SmallFirst(name, row);
            _cam.Render();       // thrown away: the first draw with a new base map can come before the map is on the graphics card (all black)
            yield return null;
            Shoot(name);
            foreach (ModelView m in row) m.SetActive(false);
        }

        /// <summary>The whole fighter and both ends of what he holds are inside the picture.</summary>
        void InFrame(ModelView m, string name)
        {
            var points = new List<Vector3>();
            foreach (string b in new[] { "head", "hand.l", "hand.r", "handslot.l", "handslot.r", "toes.l", "toes.r" }) if (m.Bone(b) != null) points.Add(m.Bone(b).position);
            if (m.Bone("head") != null) points.Add(m.Bone("head").position + Vector3.up * 0.6f);
            WeaponTip tip = m.Root.GetComponent<WeaponTip>();
            if (tip != null && tip.Distance > 0f && m.Bone(tip.Bone) != null)
            {
                points.Add(m.Bone(tip.Bone).TransformPoint(tip.Local));
                points.Add(m.Bone(tip.Bone).TransformPoint(tip.OtherEnd));
            }
            foreach (Vector3 p in points)
            {
                Vector3 v = _cam.WorldToViewportPoint(p);
                Assert.IsTrue(v.z > 0f && v.x > 0.005f && v.x < 0.995f && v.y > 0.005f && v.y < 0.995f, name + ": part of " + m.Root.name + " is outside the picture, at " + v);
            }
        }

        /// <summary>The moving faces from close by: still, blink, a look aside; then the swing, the wince and the cheer.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator EveryFaceUpClose([Values(ArtMapping.MinerNew, ArtMapping.WarriorNew, ArtMapping.FarmerNew, ArtMapping.DemolitionsNew, ArtMapping.BuilderNew, ArtMapping.HealerNew)] string key)
        {
            yield return Sandbox();
            Floor();
            float yaw = UnityEngine.Camera.main.transform.eulerAngles.y;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            var row = new List<ModelView>();
            for (int i = 0; i < 3; i++)
            {
                var m = new ModelView(ArtCatalog.Load().Find(key), null, "face " + key + " " + i);
                _models.Add(m);
                row.Add(m);
                m.SetMaterial(ArtMaterials.ForTeam(m.Spec, TeamId.Azure));
                m.SetActive(true);
                m.Transform.position = Stage + right * ((i - 1) * 1.7f);
                m.SetFacing(Quaternion.Euler(0f, yaw + 180f, 0f));
                m.SetLiveFace(true);
                Assert.IsTrue(m.LiveFaceDrawn, key + " has a moving face");
            }
            LiveFaceSpec f = row[0].Spec.LiveFace;
            FacePose Mood(LiveFaces.Mood d) => new FacePose { Effort = d.Effort, Hurt = d.Hurt, Cheer = d.Cheer,
                Upper = Vector3.Max(f.Effort * d.Effort, Vector3.Max(f.Hurt * d.Hurt, f.Cheer * d.Cheer)).x,
                Lower = Vector3.Max(f.Effort * d.Effort, Vector3.Max(f.Hurt * d.Hurt, f.Cheer * d.Cheer)).y, Tilt = f.Effort.z * d.Effort };
            var sets = new[]
            {
                ("still", new[] { default(FacePose), new FacePose { Upper = 1f, Lower = 1f }, new FacePose { LookRight = 16f } }),
                ("moods", new[] { Mood(new LiveFaces.Mood { Effort = 1f }), Mood(new LiveFaces.Mood { Hurt = 1f }), Mood(new LiveFaces.Mood { Cheer = 1f }) }),
            };
            foreach ((string what, FacePose[] poses) in sets)
            {
                for (int i = 0; i < 3; i++)
                {
                    row[i].BeginPose();
                    row[i].Pose(ArtMapping.Idle, 0.3f, 1f, false);
                    row[i].Evaluate(true);
                    row[i].PoseFace(in poses[i]);
                }
                yield return null;
                Aim(Stage + Vector3.up * 1.55f, 2.9f, 8f);
                string name = "sheet-face-" + key.ToLowerInvariant() + "-" + what;
                SmallFirst(name, row);
                yield return null;
                Shoot(name);
            }
        }

        // -------------------------------------------------------------------------------------------------- in the match

        [UnityTest, Timeout(300000)]
        public IEnumerator TheNewMinerInASandboxMatch() => InTheMatch(ClassId.Miner, "match-miner", ArtMapping.NewMinerInSandbox ? ArtMapping.MinerNew : ArtMapping.Miner);

        [UnityTest, Timeout(300000)]
        public IEnumerator TheNewWarriorInASandboxMatch() => InTheMatch(ClassId.Warrior, "match-warrior", ArtMapping.NewWarriorInSandbox ? ArtMapping.WarriorNew : ArtMapping.Warrior);

        [UnityTest, Timeout(300000)]
        public IEnumerator TheNewFarmerInASandboxMatch() => InTheMatch(ClassId.Farmer, "match-farmer", ArtMapping.FarmerModel(ArtMapping.NewFarmerInSandbox, true));

        [UnityTest, Timeout(300000)]
        public IEnumerator TheNewDemolitionsExpertInASandboxMatch() => InTheMatch(ClassId.Demolitions, "match-demolitions", ArtMapping.DemolitionsModel(ArtMapping.NewDemolitionsInSandbox, true));

        [UnityTest, Timeout(300000)]
        public IEnumerator TheNewBuilderInASandboxMatch() => InTheMatch(ClassId.Builder, "match-builder", ArtMapping.BuilderModel(ArtMapping.NewBuilderInSandbox, true));

        [UnityTest, Timeout(300000)]
        public IEnumerator TheNewHealerInASandboxMatch() => InTheMatch(ClassId.Healer, "match-healer", ArtMapping.HealerModel(ArtMapping.NewHealerInSandbox, true));

        /// <summary>A hurt teammate beside her: the press hugs the lantern, and it is up when the teammate is healed.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TheNewHealerMendsATeammate()
        {
            yield return Sandbox(ClassId.Healer);
            World w = _w.W;
            Assert.AreEqual(ArtMapping.HealerModel(ArtMapping.NewHealerInSandbox, true), _w.ActorModelKey(0), "the player's model");
            int friend = -1;
            for (int i = 1; i < w.ActorCount && friend < 0; i++) if (w.Actors[i].Alive && w.Actors[i].Team == w.Actors[0].Team && !DemoHooks.Benched(w, i)) friend = i;
            Assert.GreaterOrEqual(friend, 0);
            w.X[friend] = w.PrevX[friend] = w.X[0] + 1.4;
            w.Z[friend] = w.PrevZ[friend] = w.Z[0];
            w.Actors[friend].Hp = 20;
            SmallFirst("match-healer-mend", null);
            _w.HumanInput.ButtonDown(HumanInputState.HumanButton.Attack);
            _w.Tick(2);
            _w.HumanInput.ButtonUp(HumanInputState.HumanButton.Attack);
            Assert.AreEqual(FeelCast.Mend, w.Demo.Feel.LastCast[0], "a mend is being wound up");
            int heal = w.Demo.Feel.CastAt[0];
            while (w.Tick < heal - 3) _w.Tick(1);
            Assert.AreEqual(ArtMapping.Mend, _w.Views.AnimatorOf(0).ActionClipNow, "her own healing move");
            yield return Shot("match-healer-mend-hugged");
            while (w.Tick <= heal) _w.Tick(1);
            Assert.Greater(w.Actors[friend].Hp, 20);
            yield return Shot("match-healer-mend-lifted");
            _w.Tick(_w.Ticks(0.25));
            yield return Shot("match-healer-mend-after");
        }

        /// <summary>A wall, then two blocks on it: each time he plays his build action, and the wall and the tower stand in the picture.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TheNewBuilderPutsUpAWallAndATower()
        {
            yield return Sandbox(ClassId.Builder);
            World w = _w.W;
            Assert.AreEqual(ArtMapping.BuilderModel(ArtMapping.NewBuilderInSandbox, true), _w.ActorModelKey(0), "the player's model");
            w.X[0] = w.PrevX[0] = 13.2;   // open ground south of the base, as in BuilderStackTests
            w.Z[0] = w.PrevZ[0] = 42.5;
            _w.Tick(_w.Ticks(0.5));
            SmallFirst("match-builder-wall", null);
            const double wx = 15.5, wz = 42.5;
            foreach (string what in new[] { "wall", "tower", "tower-higher" })
            {
                for (int t = 0; t < _w.Ticks(3) && BuilderWalls.Refusal(w, 0, wx, wz) != 0; t++) _w.Tick(1);
                Assert.AreEqual(BuilderWalls.Built, BuilderWalls.Build(w, 0, wx, wz), what + ": " + BuilderWalls.Word(BuilderWalls.Refusal(w, 0, wx, wz)));
                _w.Tick(_w.Ticks(0.4));
                Assert.AreEqual(ArtMapping.UseItem, _w.Views.AnimatorOf(0).PlaceClip, what + ": he plays his build action");
                yield return Shot("match-builder-" + what);
                _w.Tick(_w.Ticks(1.0));
            }
            Assert.AreEqual(3, w.Map.Lift[42 * w.Map.Width + 15], "three high");
        }

        IEnumerator InTheMatch(ClassId cls, string pictures, string model)
        {
            yield return Sandbox(cls);
            Assert.AreEqual(model, _w.ActorModelKey(0), "the player's model");
            World w = _w.W;
            Actor me = w.Actors[0];
            Aim(_w.WorldPos(0) + Vector3.up * 0.9f, 8f);
            SmallFirst(pictures, null);
            yield return Shot(pictures + "-idle");

            _w.HumanInput.SetMove(0.7, -0.7);
            _w.Tick(_w.Ticks(0.8));
            yield return Shot(pictures + "-run");
            _w.HumanInput.SetMove(0, 0);
            _w.Tick(_w.Ticks(0.5));

            int before = me.SwingTick;
            _w.HumanInput.ButtonDown(HumanInputState.HumanButton.Attack);
            _w.Tick(1);
            _w.HumanInput.ButtonUp(HumanInputState.HumanButton.Attack);
            for (int t = 0; t < 4 && me.SwingTick == before; t++) _w.Tick(1);
            Assert.AreNotEqual(before, me.SwingTick, "the press started a swing");
            int hit = me.SwingTick + me.SwingWindup;
            while (w.Tick < hit - Math.Max(1, me.SwingWindup / 4)) _w.Tick(1);
            yield return Shot(pictures + "-attack-held");
            Color32[] held = _shot;
            while (w.Tick < hit) _w.Tick(1);
            yield return Shot(pictures + "-attack-hit");
            Color32[] struck = _shot;
            int moved = 0;
            for (int y = H / 4; y < H * 3 / 4; y++)
                for (int x = W / 3; x < W * 2 / 3; x++)
                {
                    Color32 a = held[y * W + x], b = struck[y * W + x];
                    if (Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b) > 60) moved++;
                }
            Debug.Log("[NewModels] held to hit: " + moved + " pixels changed");
            Assert.Greater(moved, 5000, "the two pictures show two poses");
            _w.Tick(_w.Ticks(0.2));
            yield return Shot(pictures + "-attack-after");
            _w.Tick(_w.Ticks(0.8));

            Damage.ApplyDamage(w, 0, 10, -1, w.X[0], w.Z[0]);
            _w.Tick(3);
            yield return Shot(pictures + "-hurt");
            _w.Tick(_w.Ticks(1.0));

            me.Carry = CarryKind.Biomass;
            me.CarryAmount = 6;
            _w.Tick(_w.Ticks(0.4));
            yield return Shot(pictures + "-carry");
            yield return null;
        }

        Color32[] _shot;   // the last picture Shot took

        /// <summary>Unity bends a skinned body to its bones once per frame. The sim clock is stopped here, so without a new frame
        /// every picture showed the pose of the first one, however far the match had moved on.</summary>
        IEnumerator Shot(string name)
        {
            yield return null;
            Aim(_w.WorldPos(0) + Vector3.up * 0.9f, 8f);
            _shot = Shoot(name);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheYoungKaijuInASandboxMatch([Values(YoungKaijuBody.Current, YoungKaijuBody.Hatchling, YoungKaijuBody.Juvenile)] YoungKaijuBody body)
        {
            JuvenileModel.SetForTests(body);
            yield return Sandbox();
            JuvenileDemoState s = DemoHooks.YoungKaiju(_w.W);
            Assert.IsNotNull(s, "there is a young kaiju");
            string name = "match-young-kaiju-" + body.ToString().ToLowerInvariant();
            bool walked = false, stood = false;
            for (int t = 0; t < _w.Ticks(60) && !(walked && stood); t++)
            {
                _w.Tick(1);
                bool go = s.Speed > 0.5 && s.ModeTicks > 20, rest = s.Speed < 0.05 && s.ModeTicks > 20;
                if (!(go && !walked) && !(rest && !stood)) { if (t % 4 == 0) yield return null; continue; }
                for (int f = 0; f < 3; f++) yield return null;   // its own Update draws it
                Aim(SimSpace.ToWorld(s.X, _w.Ground(s.X, s.Z), s.Z) + Vector3.up * 1.6f, 12f);
                Shoot(name + (go ? "-walk" : "-stand"));
                if (go) walked = true; else stood = true;
            }
            Assert.IsTrue(walked && stood, "it walked and stood within a minute");
        }
    }
}
