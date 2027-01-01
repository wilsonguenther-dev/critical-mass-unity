using System.Collections.Generic;
using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Runtime.View.Fog;
using CriticalMass.Sim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View
{
    /// <summary>
    /// Draws and sounds the class signs (ClassFunCore): in full for the player, smaller and without words for everybody else. Two
    /// fixed meshes (the ground, the air) and a handful of biomass pieces, all made once; an empty mesh is not drawn. Nobody hidden
    /// by the fog gives himself away here. Reads the World only. A normal match, or one without the switch, never builds it.
    /// </summary>
    [GameOverlay(Order = 65, Scope = OverlayScope.MatchOnly)]
    [DefaultExecutionOrder(57)]
    public sealed class ClassFunView : MonoBehaviour
    {
        const int GroundVerts = 5000, AirVerts = 2500, Pieces = 24, Round = 48;
        const float Flat = 0.05f, EggRing = 1.9f, EggHeight = 1.7f, HandHeight = 1.1f;

        struct Sweep { public float At; public bool Inward, Mine, Hill; public int Actor; public TeamId Team; }
        struct Pop { public float At; public Vector3 C; public bool Mine, Core; }
        struct Pulse { public float At; public int N; public TeamId Team; public bool Mine; }
        struct Stream { public float At; public int Actor, N, Sent; public TeamId Team; public bool Mine; }
        struct Fly { public float At; public Vector3 From; public bool On; }
        struct Beat { public float At, Gain, Rate; public double X, Z; public bool Mine; }

        public readonly ClassFunCore Core = new ClassFunCore();
        readonly List<Sweep> _sweeps = new List<Sweep>(8);
        readonly List<Pop> _pops = new List<Pop>(32);
        readonly List<Pulse> _pulses = new List<Pulse>(8);
        readonly List<Stream> _streams = new List<Stream>(8);
        readonly List<Beat> _beats = new List<Beat>(8);
        readonly List<Vector2> _walls = new List<Vector2>(32);
        readonly List<HomeGround.Strip> _patch = new List<HomeGround.Strip>(256);
        readonly Fly[] _fly = new Fly[Pieces];
        readonly GameObject[] _piece = new GameObject[Pieces];

        SimDriverBehaviour _driver;
        FxMeshBuilder _ground, _air;
        Material _groundMat, _airMat;
        MeshRenderer _groundR, _airR;
        Transform _root;
        float _home, _patchY;
        int _epoch = -1;

        /// <summary>Signs shown since the match began, by kind (captures, tests).</summary>
        public readonly int[] Shown = new int[System.Enum.GetValues(typeof(ClassSign)).Length];
        public int Flying { get; private set; }
        public float PatchShown => _home;

        void Start()
        {
            _driver = GetComponent<SimDriverBehaviour>();
            World w = _driver != null ? _driver.World : null;
            if (!ClassFun.On || w == null || !DemoHooks.On(w)) { enabled = false; return; }
            Shader sh = UnityEngine.Resources.Load<Shader>("CMFxUnlit");
            if (sh == null) { enabled = false; return; }
            _root = new GameObject("Class Fun").transform;
            _root.SetParent(transform, false);
            _ground = new FxMeshBuilder("Class Fun Ground", GroundVerts, GroundVerts * 3) { ViewCulled = false };
            _air = new FxMeshBuilder("Class Fun Air", AirVerts, AirVerts * 3) { ViewCulled = true, NearFade = true };
            _groundMat = Mat(sh, "Class Fun Ground", -1, 2940);   // under the ground signs of danger, the rings and the other effects
            _airMat = Mat(sh, "Class Fun Air", 0, 3097);
            _groundR = Layer(_ground, _groundMat);
            _airR = Layer(_air, _airMat);
            for (int i = 0; i < Pieces; i++)
            {
                _piece[i] = Anim.CargoView.Piece(_root, "Fed Piece " + i, ArtMapping.BiomassS, Palette.Biomass, Vector3.zero);
                _piece[i].SetActive(false);
            }
            _driver.Ticked += OnTicked;
        }

        void OnDestroy()
        {
            if (_driver != null) _driver.Ticked -= OnTicked;
            if (_root != null) Destroy(_root.gameObject);
            if (_groundMat != null) Destroy(_groundMat);
            if (_airMat != null) Destroy(_airMat);
            if (_ground != null) Destroy(_ground.Mesh);
            if (_air != null) Destroy(_air.Mesh);
        }

        static Material Mat(Shader sh, string name, int offset, int queue)
        {
            var m = new Material(sh) { name = name, renderQueue = queue };
            m.SetFloat("_Cull", 0);
            m.SetFloat("_ZWrite", 0);
            m.SetFloat("_OffsetUnits", offset);
            return m;
        }

        MeshRenderer Layer(FxMeshBuilder b, Material m)
        {
            var go = new GameObject(b.Mesh.name);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
            return r;
        }

        void Forget()
        {
            _sweeps.Clear(); _pops.Clear(); _pulses.Clear(); _streams.Clear(); _beats.Clear();
            _home = 0f;
            for (int i = 0; i < Pieces; i++) { _fly[i].On = false; _piece[i].SetActive(false); }
            System.Array.Clear(Shown, 0, Shown.Length);
        }

        // ---- what happened

        void OnTicked(World w)
        {
            if (!DemoHooks.On(w)) return;
            if (w.Epoch != _epoch) { _epoch = w.Epoch; Forget(); }
            Core.OnTick(w);
            if (Core.Now.Count == 0) return;
            int me = LocalSeat.Actor;
            // a blast is one flash, however many it caught
            bool core = false, asked = false;
            foreach (ClassSignal s in Core.Now)
            {
                if (s.Actor != me && FogOfWar.Hides(s.Actor)) continue;
                Shown[(int)s.Sign]++;
                switch (s.Sign)
                {
                    case ClassSign.TwoBodies: TwoBodies(s, me, true); break;
                    case ClassSign.TwoBodiesGone: TwoBodies(s, me, false); break;
                    case ClassSign.BlastBody:
                        if (!asked) { asked = true; core = Moments.FlashSafety.TryShared(Time.unscaledTime); }
                        _pops.Add(new Pop { At = Time.time, C = PxProject.Point(w, s.X, s.Z, 1f), Mine = s.Other == me || s.Actor == me, Core = core });
                        break;
                    case ClassSign.Blast: Blast(w, s, me); break;
                    case ClassSign.Saved: Saved(s, me); break;
                    case ClassSign.Fed: _streams.Add(new Stream { At = Time.time, Actor = s.Actor, N = s.Count, Team = s.Team, Mine = s.Actor == me }); break;
                    case ClassSign.HomeHit:
                        // the same blow with a low body under it: about 3 dB more
                        if (s.Other == me) SoundDirector.PlayCueAt("own_hit_body", s.X, s.Z, true, 0.9f, 0.62f);
                        break;
                }
            }
        }

        void TwoBodies(in ClassSignal s, int me, bool on)
        {
            bool mine = s.Actor == me;
            _sweeps.Add(new Sweep { At = Time.time, Inward = !on, Mine = mine, Hill = mine, Actor = s.Actor, Team = s.Team });
            float gain = mine ? 0.9f : 0.4f;
            _beats.Add(new Beat { At = Time.time, Gain = on ? gain : gain * 0.7f, Rate = on ? 0.62f : 0.5f, X = s.X, Z = s.Z, Mine = mine });
            if (!on) return;
            _beats.Add(new Beat { At = Time.time + ClassFun.SecondBeat, Gain = gain, Rate = 0.72f, X = s.X, Z = s.Z, Mine = mine });
            ClassWords.Current?.Show(ClassFun.Double, 100 + s.Actor, s.Actor, default, ClassWords.Place.Beside, mine ? 46 : 30, CMTokens.Team(s.Team), ClassFun.ChipSeconds);
        }

        void Blast(World w, in ClassSignal s, int me)
        {
            int layer = ClassFun.BlastLayer(s.Count);
            if (layer == 0) return;
            SoundDirector.PlayCueAt("kaiju_melee", s.X, s.Z, s.Actor == me, layer == 2 ? 1f : 0.6f, layer == 2 ? 0.6f : 0.78f);
            if (layer == 1) return;
            SoundDirector.PlayCueAt("debris", s.X, s.Z, s.Actor == me, 1f, 0.8f);
            double dx = w.X[me] - s.X, dz = w.Z[me] - s.Z;
            if (s.Actor == me || dx * dx + dz * dz < 144) SoundDirector.PlayCueAt("sub_big", s.X, s.Z, 1f, 1f);
            // his own always; somebody else's only to a player who is not fighting himself
            if (s.Actor == me || !PxFight.Active) DemoMessages.Say(ClassFun.Blast(s.Count), Urgency.News, ClassFun.BlastWordsSeconds, null, s.Actor == me ? Game.Shout.MyFeat : Game.Shout.TheirFeat);
        }

        void Saved(in ClassSignal s, int me)
        {
            bool mine = s.Other == me, him = s.Actor == me;
            _sweeps.Add(new Sweep { At = Time.time, Inward = true, Mine = false, Actor = s.Actor, Team = s.Team });
            if (!mine && !him) return;
            HealthBars.FlashSaved(s.Actor);
            ClassWords.Current?.Show(ClassFun.Saved, 200 + s.Actor, s.Actor, default, ClassWords.Place.Over, mine ? 40 : 32, DemoHudLook.Heal, ClassFun.SavedSeconds);
            _beats.Add(new Beat { At = Time.time, Gain = mine ? -1f : -0.6f, Rate = 1.26f, X = s.X, Z = s.Z, Mine = true });
            _beats.Add(new Beat { At = Time.time + 0.13f, Gain = mine ? -1f : -0.6f, Rate = 1.68f, X = s.X, Z = s.Z, Mine = true });
        }

        // ---- each frame

        void LateUpdate()
        {
            World w = _driver != null ? _driver.World : null;
            if (w == null || _ground == null) return;
            float now = Time.time;
            Beats(now);
            Feed(w, now);
            _ground.Clear();
            _air.Clear();
            Patch(w);
            Sweeps(w, now);
            Pulses(w, now);
            Pops(now);
            Put(_ground, _groundR);
            Put(_air, _airR);
        }

        static void Put(FxMeshBuilder b, MeshRenderer r)
        {
            bool any = b.IndexCount > 0;
            if (any) b.Upload();
            if (r.enabled != any) r.enabled = any;
        }

        /// <summary>The low thumps (Gain over 0) and the bright notes of a save (under 0), each at its time.</summary>
        void Beats(float now)
        {
            for (int i = _beats.Count - 1; i >= 0; i--)
            {
                Beat b = _beats[i];
                if (now < b.At) continue;
                _beats.RemoveAt(i);
                if (b.Gain < 0f) { SoundDirector.PlayCueAt("mend_note", b.X, b.Z, true, -b.Gain, b.Rate); continue; }
                SoundDirector.PlayCueAt("own_hit_body", b.X, b.Z, b.Mine, b.Gain, b.Rate);
                if (b.Mine) SoundDirector.PlayCueAt("sub_small", b.X, b.Z, 0.8f, 1f);
            }
        }

        static Color32 Fade(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

        void Ring(Vector3 c, float r, float band, Color team, float a)
        {
            if (r <= band || a <= 0f) return;
            _ground.Ring(c, Vector3.right, Vector3.forward, r - band - 0.07f, r + 0.07f, 0f, Mathf.PI * 2f, Round, Fade(DemoHudLook.Ink, a * 0.8f));
            _ground.Ring(c, Vector3.right, Vector3.forward, r - band, r, 0f, Mathf.PI * 2f, Round, Fade(team, a));
        }

        /// <summary>The same ring, but only what lies on the hill: past its rim the ground is lower and the ring would hang in the air.</summary>
        void RingOnHill(World w, Vector3 c, float r, float band, Color team, float a)
        {
            if (r <= band || a <= 0f) return;
            Vector3 hill = SimSpace.ToWorld(w.Map.Hill.X, 0, w.Map.Hill.Z);
            float rim = (float)w.Config.Hill.Radius + 0.1f, step = Mathf.PI * 2f / Round;
            Color32 ink = Fade(DemoHudLook.Ink, a * 0.8f), fill = Fade(team, a);
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < Round; k++)
                {
                    float mid = (k + 0.5f) * step, x = c.x + r * Mathf.Cos(mid) - hill.x, z = c.z + r * Mathf.Sin(mid) - hill.z;
                    if (x * x + z * z > rim * rim) continue;
                    if (pass == 0) _ground.Ring(c, Vector3.right, Vector3.forward, r - band - 0.07f, r + 0.07f, k * step, (k + 1) * step, 1, ink);
                    else _ground.Ring(c, Vector3.right, Vector3.forward, r - band, r, k * step, (k + 1) * step, 1, fill);
                }
        }

        void Sweeps(World w, float now)
        {
            bool calm = GameSettings.ReduceMotion;
            const float after = 0.25f;
            for (int i = _sweeps.Count - 1; i >= 0; i--)
            {
                Sweep s = _sweeps[i];
                float age = now - s.At, t = Mathf.Clamp01(age / ClassFun.SweepSeconds);
                if (age > ClassFun.SweepSeconds + after || s.Actor >= w.ActorCount) { _sweeps.RemoveAt(i); continue; }
                float far = s.Mine ? (float)w.Config.Hill.Radius : 2.2f, near = 0.7f, ease = 1f - (1f - t) * (1f - t);
                float r = calm ? Mathf.Min(far, 2.2f) : s.Inward ? Mathf.Lerp(far, near, ease) : Mathf.Lerp(near, far, ease);
                float a = (s.Mine ? 0.95f : 0.6f) * (1f - Mathf.Clamp01((age - ClassFun.SweepSeconds) / after));
                Vector3 c = PxProject.Actor(w, s.Actor, _driver.Alpha, Flat);
                // he has just stepped off it when the ring runs back: it is drawn at the height of the hill
                if (s.Hill) { c.y = PxProject.Point(w, w.Map.Hill.X, w.Map.Hill.Z, Flat).y; RingOnHill(w, c, r, 0.34f, CMTokens.Team(s.Team), a); }
                else Ring(c, r, 0.16f, CMTokens.Team(s.Team), a);
            }
        }

        void Pops(float now)
        {
            if (_pops.Count == 0) return;
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam == null) return;
            Vector3 right = cam.transform.right, up = cam.transform.up, back = -cam.transform.forward;
            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                Pop p = _pops[i];
                float t = (now - p.At) / ClassFun.PopSeconds;
                if (t >= 1f) { _pops.RemoveAt(i); continue; }
                float grow = 1f - (1f - t) * (1f - t), size = (p.Mine ? 1.15f : 0.8f) * (0.45f + 0.55f * grow), a = 1f - t * t;
                float turn = i * 0.7f;
                _air.Star(p.C + back * 0.60f, right, up, size + 0.09f, 0.52f, 8, turn, Fade(DemoHudLook.Ink, a));
                _air.Star(p.C + back * 0.62f, right, up, size, 0.5f, 8, turn, Fade((Color)FxScene.SparkMid, a));
                if (p.Core) _air.Star(p.C + back * 0.64f, right, up, size * 0.55f * (1f - t), 0.5f, 8, turn, Fade((Color)FxScene.SparkHot, a));
            }
        }

        void Feed(World w, float now)
        {
            Vector3 egg = PxProject.Point(w, w.Map.Shrine.X, w.Map.Shrine.Z, EggHeight);
            for (int i = _streams.Count - 1; i >= 0; i--)
            {
                Stream s = _streams[i];
                int n = Mathf.Min(s.N, ClassFun.FullLoad);
                float gap = ClassFun.PieceGap(n);
                while (s.Sent < n && now >= s.At + s.Sent * gap)
                {
                    Send(w, s, now);
                    if (s.Mine) SoundDirector.PlayCueAt("feed_note", w.Map.Shrine.X, w.Map.Shrine.Z, true, 1f, ClassFun.PieceNote(s.Sent, n));
                    s.Sent++;
                }
                _streams[i] = s;
                if (now < s.At + (n - 1) * gap + ClassFun.FlySeconds) continue;
                _streams.RemoveAt(i);
                _pulses.Add(new Pulse { At = now, N = s.N, Team = s.Team, Mine = s.Mine });
                // the player's own "+N" is the word at the egg that is there already, grown (WorldPops)
                if (!s.Mine) ClassWords.Current?.Show("+" + NumberCache.Int(s.N), 300 + s.Actor, -1, egg, ClassWords.Place.Point, Mathf.RoundToInt(28f * ClassFun.FedSize(s.N)), CMTokens.Team(s.Team), 0.9f);
            }
            Flying = 0;
            for (int i = 0; i < Pieces; i++)
            {
                if (!_fly[i].On) continue;
                float t = (now - _fly[i].At) / ClassFun.FlySeconds;
                if (t >= 1f) { _fly[i].On = false; _piece[i].SetActive(false); continue; }
                Transform p = _piece[i].transform;
                p.position = Vector3.Lerp(_fly[i].From, egg, t * t * (3f - 2f * t)) + Vector3.up * (1.3f * 4f * t * (1f - t));
                p.rotation = Quaternion.Euler(0f, i * 67f + t * 300f, t * 200f);
                p.localScale = Vector3.one * Mathf.Lerp(1.5f, 0.9f, t);
                Flying++;
            }
        }

        void Send(World w, in Stream s, float now)
        {
            if (s.Actor >= w.ActorCount) return;
            for (int i = 0; i < Pieces; i++)
            {
                if (_fly[i].On) continue;
                _fly[i] = new Fly { On = true, At = now, From = PxProject.Actor(w, s.Actor, _driver.Alpha, HandHeight) };
                _piece[i].transform.position = _fly[i].From;
                _piece[i].SetActive(true);
                return;
            }
        }

        void Pulses(World w, float now)
        {
            const float seconds = 0.45f;
            for (int i = _pulses.Count - 1; i >= 0; i--)
            {
                Pulse p = _pulses[i];
                float t = (now - p.At) / seconds;
                if (t >= 1f) { _pulses.RemoveAt(i); continue; }
                float swell = Mathf.Lerp(1f, ClassFun.PulseSize(p.N), Mathf.Sin(t * Mathf.PI * 0.5f)), load = ClassFun.FedSize(p.N);
                Ring(PxProject.Point(w, w.Map.Shrine.X, w.Map.Shrine.Z, Flat), EggRing * swell, (p.Mine ? 0.3f : 0.18f) * load, CMTokens.Team(p.Team), (p.Mine ? 0.95f : 0.65f) * (1f - t * t));
            }
        }

        void Patch(World w)
        {
            int me = LocalSeat.Actor;
            bool home = ClassFun.AtHome(w, me);
            _home = Mathf.Clamp01(_home + (home ? 1f : -1f) * Time.deltaTime / ClassFun.PatchFade);
            if (home)
            {
                float reach = (float)CombatFeel.Cfg(w).BuilderHomeRadius;
                HomeGround.Walls(w, me, reach, _walls);
                HomeGround.Shape(_walls, reach, _patch);
                _patchY = PxProject.Point(w, w.X[me], w.Z[me], 0.03f).y;
            }
            if (_home <= 0f || me < 0 || me >= w.ActorCount) return;
            Color32 c = Fade(CMTokens.Team(w.Actors[me].Team), ClassFun.PatchAlpha * _home);
            foreach (HomeGround.Strip s in _patch)
            {
                if (!_ground.Room(4, 6)) return;
                int a = _ground.V(SimSpace.ToWorld(s.X0, _patchY, s.Z0), c), b = _ground.V(SimSpace.ToWorld(s.X1, _patchY, s.Z0), c);
                int d = _ground.V(SimSpace.ToWorld(s.X3, _patchY, s.Z1), c), e = _ground.V(SimSpace.ToWorld(s.X2, _patchY, s.Z1), c);
                _ground.T(a, b, d);
                _ground.T(a, d, e);
            }
        }
    }
}
