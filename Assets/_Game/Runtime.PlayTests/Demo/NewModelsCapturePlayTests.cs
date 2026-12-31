using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
    /// Pictures of the new Miner and the young kaiju for a person to look at, 38 degrees down. Two sets: every model side by side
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
            foreach (string key in new[] { ArtMapping.MinerNew, ArtMapping.YoungKaijuHatchling, ArtMapping.YoungKaijuJuvenile })
            {
                if (cat.Find(key) != null) continue;
                string path = ArtMapping.Spec(key).AssetPath;
                var clips = new List<AnimationClip>();
                foreach (Object o in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview__", StringComparison.Ordinal)) clips.Add(c);
                all.Add(new ArtEntry { Key = key, Model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path), Clips = clips.ToArray() });
            }
            cat.Entries = all.ToArray();
#endif
        }

        IEnumerator Sandbox()
        {
            Catalog();
            GroundView.ViewOverride = CameraView.TopDown;
            MatchSetupChoice c = MatchSetupChoice.Default;
            c.Team = TeamId.Azure;
            c.Class = ClassId.Miner;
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

        /// <summary>Looks at a point from the game's side of the map, 38 degrees down, showing `tall` units from top to bottom.</summary>
        void Aim(Vector3 at, float tall)
        {
            float yaw = UnityEngine.Camera.main != null ? UnityEngine.Camera.main.transform.eulerAngles.y : 0f;
            Quaternion q = Quaternion.Euler(Pitch, yaw, 0f);
            float far = tall * 0.5f / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
            _cam.transform.SetPositionAndRotation(at - q * Vector3.forward * far, q);
        }

        Color32[] Shoot(string name)
        {
            _cam.Render();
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

        [UnityTest]
        public IEnumerator EveryModelAtFixedMoments()
        {
            yield return Sandbox();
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
            foreach (YoungKaijuBody b in new[] { YoungKaijuBody.Current, YoungKaijuBody.Hatchling, YoungKaijuBody.Juvenile })
            {
                string key = JuvenileModel.KeyOf(b);
                yield return Sheet("sheet-young-kaiju-" + b.ToString().ToLowerInvariant(), key, TeamId.Azure, JuvenileModel.HeightU / ArtMapping.Spec(key).Height, young, 6f);
            }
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
            _cam.Render();       // thrown away: the first draw with a new base map can come before the map is on the graphics card (all black)
            yield return null;
            Shoot(name);
            foreach (ModelView m in row) m.SetActive(false);
        }

        // -------------------------------------------------------------------------------------------------- in the match

        [UnityTest]
        public IEnumerator TheNewMinerInASandboxMatch()
        {
            yield return Sandbox();
            Assert.AreEqual(ArtMapping.NewMinerInSandbox ? ArtMapping.MinerNew : ArtMapping.Miner, _w.ActorModelKey(0), "the player's model");
            World w = _w.W;
            Actor me = w.Actors[0];
            yield return Shot("match-miner-idle");

            _w.HumanInput.SetMove(0.7, -0.7);
            _w.Tick(_w.Ticks(0.8));
            yield return Shot("match-miner-run");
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
            yield return Shot("match-miner-attack-held");
            Color32[] held = _shot;
            while (w.Tick < hit) _w.Tick(1);
            yield return Shot("match-miner-attack-hit");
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
            yield return Shot("match-miner-attack-after");
            _w.Tick(_w.Ticks(0.8));

            Damage.ApplyDamage(w, 0, 10, -1, w.X[0], w.Z[0]);
            _w.Tick(3);
            yield return Shot("match-miner-hurt");
            _w.Tick(_w.Ticks(1.0));

            me.Carry = CarryKind.Biomass;
            me.CarryAmount = 6;
            _w.Tick(_w.Ticks(0.4));
            yield return Shot("match-miner-carry");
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

        [UnityTest]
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
