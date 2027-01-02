using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Codex;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Progression;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Runtime.View.Moments;
using CriticalMass.Runtime.View.Reactions;
using CriticalMass.Sim.Config;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Audio.Sound
{
    /// <summary>
    /// Every game sound outside music, announcer and menu clicks: the one player for SoundTable. Self-installed on the
    /// persistent "CM Audio" object (AudioHost) after the first scene loads, the way the pause menu installs itself, so
    /// GameBootstrap is never edited.
    /// <list type="bullet">
    /// <item>Event driven: SoundFeed decodes each sim tick's event ring (SimDriverBehaviour.Ticked); footsteps come from the
    /// animation pass's Footfalls sink; Kaiju steps, launched bodies and the low-frequency layer from the world-force bus
    /// (WorldForceBus.Active); stingers from big moments (BigMomentsAudio.Sink); pings and the map through UiSound.Play(string);
    /// relics and rewards from their events. Nothing polls the sim for changes.</item>
    /// <item>A pool of 28 one-shot voices (each on its own child with a low-pass filter), 4 fuse loops, wind, water and berserk
    /// loops and 2 sub voices, all made at load. VoicePlanner caps voices per cue, applies cooldowns, caps new voices per
    /// frame and steals by priority (the player's own actions and nearby threats win).</item>
    /// <item>A tick never touches the audio engine: it writes down what starts (StartList), and LateUpdate starts it once a frame.</item>
    /// <item>Distance attenuation, stereo pan, low-pass and blast delay from the gameplay camera's ground focus (SoundSpace).</item>
    /// <item>Ducking under announcer lines and big-moment takeovers (DuckMix); crowd gain when many voices play.</item>
    /// <item>Low-frequency layer for big impacts: full when camera shake is off (it replaces the shake), softer with shake on.</item>
    /// <item>Captions for important non-speech cues while the Access tab's SUBTITLES line is on.</item>
    /// <item>Silent while muted (master or effects volume at zero); one-shots stop and loops pause with the pause menu.</item>
    /// </list>
    /// Missing recorded sounds are synthesised at load (SoundSynth) so every cue is audible. View only; never writes the sim.
    /// <para>Public API: <see cref="PlayNamed"/>, <see cref="PlayCueAt"/>, <see cref="Instance"/>, <see cref="CaptionShown"/>.</para>
    /// </summary>
    [DefaultExecutionOrder(90)]
    public sealed class SoundDirector : MonoBehaviour, ISoundSink, IFootfallSink, IWorldForceListener, IBigMomentsAudio
    {
        public const int Voices = 28, FuseVoices = 4, SubVoices = 2;
        public const string ClipFolder = "CMSfx";
        /// <summary>b15: the Skybreak effects (original, tools/audio/skybreak/build_game_score.py), file names sb_*.</summary>
        public const string ScoreSfxFolder = "CMSfxScore";
        /// <summary>World sounds behind the title screen (the attract match) play at this gain.</summary>
        public const float TitleGain = 0.5f;
        /// <summary>Story film: while the intro plays, the backdrop match's world sounds and wind sit under the film at this
        /// gain (1 = untouched). Set by StoryIntro; view only.</summary>
        public static float FilmWorldGain = 1f;
        /// <summary>The sub layer's gain while camera shake is on (it adds to the shake instead of replacing it).</summary>
        public const float SubWithShake = 0.55f;

        public static SoundDirector Instance { get; private set; }
        /// <summary>Raised with the caption text when an important non-speech cue is captioned.</summary>
        public static event Action<string> CaptionShown;

        private AudioClip[][] _clips;
        private int[] _cursor;
        private AudioSource[] _src;
        private AudioLowPassFilter[] _lpf;
        private float[] _base;
        private bool[] _own, _hero;
        private SoundBus[] _busOf;
        private VoicePlanner _plan;

        private AudioSource _wind, _water, _berserk;
        private AudioLowPassFilter _berserkLpf;
        private readonly AudioSource[] _fuse = new AudioSource[FuseVoices];
        private readonly AudioLowPassFilter[] _fuseLpf = new AudioLowPassFilter[FuseVoices];
        private readonly int[] _fuseSlot = new int[FuseVoices], _fuseEnd = new int[FuseVoices], _fuseCue = new int[FuseVoices];
        private readonly double[] _fuseX = new double[FuseVoices], _fuseZ = new double[FuseVoices];
        private int _berserkCue = -1;
        private readonly AudioSource[] _sub = new AudioSource[SubVoices];
        private readonly double[] _subEnds = new double[SubVoices];
        private double[] _subLast;
        private readonly StartList _starts = new StartList(Voices), _subStarts = new StartList(SubVoices);
        private readonly bool[] _fuseChanged = new bool[FuseVoices];

        private SimDriverBehaviour _driver, _subscribedDriver;
        private HumanInputSource _input;
        private WorldForceBus _forceBus;
        private readonly SoundFeed _feed = new SoundFeed(256);
        private int _lookupFrames;
        private bool _paused, _muted, _title;
        private float _lx, _lz, _rx = 1f, _rz;
        private float _duckSfx = 1f, _duckAmb = 1f, _duckOwn = 1f;
        private double _momentUntil, _levelUpAt = double.MaxValue;
        private uint _serial;

        // Near places: what falls, grows and hangs, found once a scene; the nearest of each, looked up a few times a second.
        private const int MaxFalls = 64, MaxTrees = 512, MaxBridges = 256;
        private readonly float[] _fallX = new float[MaxFalls], _fallZ = new float[MaxFalls];
        private readonly float[] _treeX = new float[MaxTrees], _treeZ = new float[MaxTrees], _bridgeX = new float[MaxBridges], _bridgeZ = new float[MaxBridges];
        private int _fallCount, _treeCount, _bridgeCount, _fallTries;
        private int _nearFall = -1, _nearTree = -1, _nearBridge = -1;
        // a1-sounds: where open water meets land (NearBeds.ShorePoints), found with the falls; the nearest one feeds the water bed.
        private const int MaxShore = 160;
        private readonly float[] _shoreX = new float[MaxShore], _shoreZ = new float[MaxShore];
        private int _shoreCount, _nearShore = -1;
        private bool _fallsFound;
        private double _nextBird, _nextCreak;
        private readonly NearBeds _beds = new NearBeds();
        private readonly float[] _bedGain = new float[NearBeds.Count];
        private readonly int[] _bedCue = { -2, -2, -2 };
        private int _creakCue = -2;

        private SoundCaptions _captions;
        /// <summary>Takes the caption off the screen and drops the waiting one; the sounds play on (the results page opened).</summary>
        public static void ClearCaptions() { if (Instance != null && Instance._captions != null) Instance._captions.Clear(); }

        /// <summary>Starts, refusals and clips loaded since start (tests, budget report).</summary>
        public int Played { get; private set; }
        public int Refused { get; private set; }
        public int ClipsLoaded { get; private set; }
        public SoundFeed Feed => _feed;
        public VoicePlanner Planner => _plan;
        public bool Muted => _muted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Instance != null) return;
            GameObject host = AudioHost.Root;
            if (host == null)
            {
                host = new GameObject("CM Sound");
                DontDestroyOnLoad(host);
            }
            if (host.GetComponent<SoundDirector>() == null) host.AddComponent<SoundDirector>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            // px lane F round 4: the pass 4 capture threw ~735,000 NullReferenceExceptions at "_plan.BusyCount" (one a frame):
            // _plan is only null when Awake stopped before it (the first exception scrolled out of the 2000-line console).
            // The build is now InitCore (caught, logged once) and LateUpdate retries it every 2 s and skips the frame quietly.
            for (int i = 0; i < FuseVoices; i++) _fuseSlot[i] = -1;
            InitCore();
            ReadMute();
            GameSettings.Changed += ReadMute;
            SceneManager.sceneLoaded += OnSceneLoaded;
            RelicField.PickedUp += OnRelic;
            MatchRewardTracker.RewardsReady += OnRewards;
            SystemEvents.AudioDeviceChanged += OnDeviceChanged;
            Footfalls.Register(this);
            BigMomentsAudio.Sink = this;
        }

        bool _initWarned;
        double _initRetryAt;

        /// <summary>True when the voices, clips and planner exist (LateUpdate runs only then).</summary>
        public bool Ready => _plan != null && _src != null && _clips != null && _subLast != null && _captions != null;

        /// <summary>Builds what is missing of clips, voices, planner and captions; never throws (logs once).</summary>
        private bool InitCore()
        {
            try
            {
                if (_clips == null) LoadClips();
                if (_src == null || Array.IndexOf(_src, null) >= 0) BuildVoices();
                if (_plan == null) _plan = VoicePlanner.FromTable(Voices);
                if (_subLast == null)
                {
                    var sub = new double[SoundTable.Cues.Length];
                    for (int i = 0; i < sub.Length; i++) sub[i] = double.NegativeInfinity;
                    _subLast = sub;
                }
                if (_captions == null) _captions = new SoundCaptions(transform);
            }
            catch (Exception e)
            {
                if (!_initWarned) { _initWarned = true; Debug.LogWarning("[CM.Audio] sound director not ready (" + e.GetType().Name + ": " + e.Message + "); retrying every 2 s"); }
            }
            return Ready;
        }

        /// <summary>Tests: hold the init retry (edit mode builds nothing).</summary>
        public void HoldInitForTests() => _initRetryAt = double.MaxValue;

        /// <summary>LateUpdate's guard (tests call it): false = not built yet, the frame is skipped without a throw.</summary>
        public bool UpdateGuard()
        {
            if (Ready) return true;
            double now = Time.unscaledTimeAsDouble;
            if (now < _initRetryAt) return false;
            _initRetryAt = now + 2.0;
            return InitCore();
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            GameSettings.Changed -= ReadMute;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            RelicField.PickedUp -= OnRelic;
            MatchRewardTracker.RewardsReady -= OnRewards;
            SystemEvents.AudioDeviceChanged -= OnDeviceChanged;
            Footfalls.Unregister(this);
            if (ReferenceEquals(BigMomentsAudio.Sink, this)) BigMomentsAudio.Sink = new AudioBridge();
            if (_subscribedDriver != null) _subscribedDriver.Ticked -= OnTicked;
            if (_forceBus != null) _forceBus.Unsubscribe(this);
        }

        // ------------------------------------------------------------------ load

        private void LoadClips()
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            int made = 0;
            var byName = new Dictionary<string, AudioClip>();
            foreach (AudioClip c in Resources.LoadAll<AudioClip>(ClipFolder)) byName[c.name] = c;
            foreach (AudioClip c in Resources.LoadAll<AudioClip>(ScoreSfxFolder)) byName[c.name] = c;
            SoundSynth.MakeAll(EverySound());
            int n = SoundTable.Cues.Length;
            _clips = new AudioClip[n][];
            _cursor = new int[n];
            var list = new List<AudioClip>(8);
            for (int i = 0; i < n; i++)
            {
                CueDef c = SoundTable.Cues[i];
                list.Clear();
                foreach (string f in c.Files)
                    if (byName.TryGetValue(f, out AudioClip clip)) list.Add(clip);
                foreach (string s in c.Synth)
                {
                    SynthRecipe r = SynthRecipes.Find(s);
                    if (r == null) continue;
                    int variants = Variants(c, r);
                    for (int v = 0; v < variants; v++)
                    {
                        AudioClip clip = SoundSynth.Clip(s, v);
                        if (clip != null) { list.Add(clip); made++; }
                    }
                }
                _clips[i] = list.ToArray();
                ClipsLoaded += _clips[i].Length;
            }
            Debug.Log($"[CM.Audio] {ClipsLoaded} sounds ready before the first picture, {made} of them made here, in {Ms(t0, System.Diagnostics.Stopwatch.GetTimestamp()):0} ms; none is made later");
        }

        static int Variants(CueDef c, SynthRecipe r) => c.Variants > 0 ? c.Variants : r.Loop ? 1 : r.Length >= 1f ? 2 : 3;

        /// <summary>Every recipe the table uses and how many versions of it, each once.</summary>
        public static List<(string Id, int Variants)> EverySound()
        {
            var most = new Dictionary<string, int>();
            foreach (CueDef c in SoundTable.Cues)
                foreach (string s in c.Synth)
                {
                    SynthRecipe r = SynthRecipes.Find(s);
                    if (r == null) continue;
                    int v = Variants(c, r);
                    if (!most.TryGetValue(s, out int had) || v > had) most[s] = v;
                }
            var all = new List<(string, int)>(most.Count);
            foreach (KeyValuePair<string, int> kv in most) all.Add((kv.Key, kv.Value));
            return all;
        }

        private void BuildVoices()
        {
            AudioMixerGroupRef();
            _src = new AudioSource[Voices];
            _lpf = new AudioLowPassFilter[Voices];
            _base = new float[Voices];
            _own = new bool[Voices];
            _hero = new bool[Voices];
            _busOf = new SoundBus[Voices];
            for (int i = 0; i < Voices; i++) _src[i] = Source("Voice " + i, false, out _lpf[i]);
            for (int i = 0; i < FuseVoices; i++) _fuse[i] = Source("Fuse " + i, true, out _fuseLpf[i]);
            _wind = Source("Wind", true, out _);
            _water = Source("Water", true, out _);
            // b12-jz: the ambience beds follow the MUSIC slider and its mute (there is no separate ambience slider).
            UnityEngine.Audio.AudioMixerGroup bed = GameSettings.MusicGroup;
            if (bed != null) { _wind.outputAudioMixerGroup = bed; _water.outputAudioMixerGroup = bed; }
            _berserk = Source("Berserk", true, out _berserkLpf);
            for (int i = 0; i < SubVoices; i++) _sub[i] = Source("Sub " + i, false, out _);
        }

        private UnityEngine.Audio.AudioMixerGroup _group;

        private void AudioMixerGroupRef() => _group = GameSettings.EffectsGroup;

        private AudioSource Source(string name, bool loop, out AudioLowPassFilter lpf)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;   // falloff, pan and filtering come from the top-down camera here, not the 3D listener
            s.dopplerLevel = 0f;
            s.priority = 64;
            s.outputAudioMixerGroup = _group;
            lpf = go.AddComponent<AudioLowPassFilter>();
            lpf.cutoffFrequency = SoundSpace.OpenCutoff;
            return s;
        }

        // ------------------------------------------------------------------ hooks

        private void OnSceneLoaded(Scene s, LoadSceneMode mode)
        {
            _driver = null;
            _input = null;
            _lookupFrames = 0;
            _fallsFound = false;
            _fallTries = 0;
            _fallCount = _treeCount = _bridgeCount = 0;
            _shoreCount = 0;
            _nearShore = -1;
            _nearFall = _nearTree = _nearBridge = -1;
            _beds.Reset();
            StopAll(true);
            _feed.Reset();
        }

        private void OnDeviceChanged()
        {
            // The device reset stopped every source; loops restart from LateUpdate.
            StopAll(false);
        }

        private void ReadMute()
        {
            bool m = GameSettings.MasterVolume <= 0.001f || GameSettings.EffectsVolume <= 0.001f;
            if (m && !_muted) StopAll(false);
            _muted = m;
            if (m) MusicDirector.LowHealthDuck = 1f;
        }

        private void OnRelic(int index) => PlayUiCue(SoundTable.EdgeCue(SoundEdge.RelicPickup), 1f);

        private void OnRewards(MatchRewards r)
        {
            if (r == null) return;
            if (r.Coins > 0) PlayUiCue(SoundTable.EdgeCue(SoundEdge.Coins), 1f);
            if (r.LevelsGained > 0) _levelUpAt = Time.unscaledTimeAsDouble + 0.7;
        }

        /// <summary>Plays the cue a hook name maps to (UiSound.Play(string), CombatAudio.PlayUi); false when the name has no cue.</summary>
        public static bool PlayNamed(string name)
        {
            int cue = SoundTable.NamedCue(name);
            if (cue < 0 || Instance == null) return false;
            Instance.PlayUiCue(cue, 1f);
            return true;
        }

        /// <summary>Plays a cue by id at a sim position (other systems, captures). False when refused or unknown.</summary>
        public static bool PlayCueAt(string id, double simX, double simZ, bool own = false)
        {
            int cue = SoundTable.IndexOf(id);
            return cue >= 0 && Instance != null && Instance.PlayCue(cue, simX, simZ, own, false, 1f, 1f, 0);
        }

        /// <summary>fix/kaiju-alive-1: a cue at a sim position with a gain and pitch scale (the hatchling's higher, quieter
        /// roar, the berserk's lower one). Same distance rules as every world cue. False when refused or unknown.</summary>
        public static bool PlayCueAt(string id, double simX, double simZ, float gain, float pitch)
        {
            int cue = SoundTable.IndexOf(id);
            return cue >= 0 && Instance != null && Instance.PlayCue(cue, simX, simZ, false, false, gain, pitch, 0);
        }

        /// <summary>The same for a cue that may be the player's own.</summary>
        public static bool PlayCueAt(string id, double simX, double simZ, bool own, float gain, float pitch)
        {
            int cue = SoundTable.IndexOf(id);
            return cue >= 0 && Instance != null && Instance.PlayCue(cue, simX, simZ, own, false, gain, pitch, 0);
        }

        // ---- big moments (IBigMomentsAudio)
        public void OnTakeover(MomentId id, float seconds, bool playerOwned)
        {
            MusicDirector.Duck(seconds);
            _momentUntil = Math.Max(_momentUntil, Time.unscaledTimeAsDouble + seconds);
            PlayUiCue(SoundTable.MomentCue(id), 1f);
        }

        /// <summary>A small message's sound. The hatch has its own (the crack, the roar and the score's sting) and nothing else chirps
        /// over it; the Kaiju's other moments get the Kaiju's sting.</summary>
        public void OnStinger(MomentId id)
        {
            string cue = StingerCue(id, _hatchT);
            if (cue != null) PlayUiCue(SoundTable.IndexOf(cue), 1f);
        }

        public static string StingerCue(MomentId id, double hatchT)
        {
            if (id == MomentId.Hatch || hatchT >= HatchMix.Dip && hatchT < HatchMix.Back) return null;
            return id == MomentId.Berserk || id == MomentId.AllegianceTurns || id == MomentId.Quake || id == MomentId.KaijuDown ? "sting_kaiju" : "sting_small";
        }

        // ---- footsteps (IFootfallSink)
        public void OnFootfall(in Footfall f)
        {
            if (f.Kind != FootfallKind.Step || _muted || _paused) return;
            World w = _driver != null ? _driver.World : null;
            if (w == null || f.Actor < 0 || f.Actor >= w.ActorCount) return;
            SimSpace.ToSim(f.Position, out double x, out double z);
            bool own = f.Actor == LocalSeat.Actor;
            int[] steps = SoundTable.StepCues;
            if (!own)
            {
                float dx = (float)x - _lx, dz = (float)z - _lz;
                if (dx * dx + dz * dz > 28f * 28f) return; // beyond the Near range: skip the surface lookup
                // a1-sounds: the crowd's steps share a small budget, fewer the farther out (never the player's own).
                if (SoundLab.CrowdStepBudget && !StepGround.CrowdAllows(StepsPlaying(steps), Mathf.Sqrt(dx * dx + dz * dz))) { Refused++; return; }
            }
            int cue = steps[StepIndex(w, f.Actor, x, z)];
            if (OnLadder(w, x, z))
            {
                // b15: a rung, not the ground
                if (_climbCue == -2) _climbCue = SoundTable.IndexOf("sb_climb_step");
                if (_climbCue >= 0) { PlayCue(_climbCue, x, z, own, false, 1f, 1f, w.Tick); return; }
            }
            if (cue < 0) return;
            ClassId cls = w.Actors[f.Actor].Cls;
            bool heavy = cls == ClassId.Warrior || cls == ClassId.Miner;
            bool light = cls == ClassId.Healer || cls == ClassId.Builder;
            PlayCue(cue, x, z, own, false, light ? 0.85f : 1f, heavy ? 0.9f : light ? 1.08f : 1f, w.Tick);
            // The load you carry is heard in your feet: a deeper, louder thump under the step, the heavier the lower.
            int load = DemoHooks.On(w) ? DemoHooks.CarryLoad(w, f.Actor) : 0;
            float weight = Mathf.Max(heavy ? 0.5f : 0f, SandboxSounds.StepWeight(load));
            if (weight > 0f && steps.Length > 5) PlayCue(steps[5], x, z, own, false, weight, 1f - 0.3f * SandboxSounds.Heft(load + 1), w.Tick);
        }

        /// <summary>a1-sounds: step voices playing now (the surface cues, not the weight layer). No allocation.</summary>
        private int StepsPlaying(int[] steps)
        {
            if (_plan == null) return 0;
            double now = Time.unscaledTimeAsDouble;
            int n = 0, last = Mathf.Min(steps.Length, 5);
            for (int i = 0; i < last; i++) if (steps[i] >= 0) n += _plan.Playing(steps[i], now);
            return n;
        }

        /// <summary>b15 (pure; tests): (x, z) is on a standing ladder (within its half length along it, 0.6 across).</summary>
        public static bool OnLadder(World w, double x, double z) => OnPiece(w, x, z, BuiltPieces.Ladder, 0.6);

        /// <summary>a1-sounds (pure; tests): (x, z) is on a laid Builder bridge (within its half length, 0.8 across).</summary>
        public static bool OnBuiltBridge(World w, double x, double z) => OnPiece(w, x, z, BuiltPieces.Bridge, 0.8);

        private static bool OnPiece(World w, double x, double z, int kind, double across)
        {
            BuiltPiece[] ps = w != null && w.Builder != null ? w.Builder.Pieces : null;
            if (ps == null) return false;
            for (int i = 0; i < ps.Length; i++)
            {
                BuiltPiece p = ps[i];
                if (p == null || !p.Active || p.Carried || p.Kind != kind) continue;
                double ax = p.Dx, az = p.Dz, al = Math.Sqrt(ax * ax + az * az);
                if (al < 1e-6) continue;
                ax /= al; az /= al;
                double ox = x - p.X, oz = z - p.Z;
                double along = ox * ax + oz * az, side = -ox * az + oz * ax;
                if (Math.Abs(along) <= p.HalfLen + 0.25 && Math.Abs(side) <= across) return true;
            }
            return false;
        }

        /// <summary>Index into SoundTable.StepCues: grass, wood, stone, dirt, water (team pads are stone).</summary>
        public static int StepIndex(World w, int actor, double x, double z)
        {
            MapDef map = w.Map;
            if (map == null || map.Cells == null) return 0;
            int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z);
            if (cx < 0 || cz < 0 || cx >= map.Width || cz >= map.Height) return 0;
            Surface cell = WorldForceBus.SurfaceOf(map.Cells[cz * map.Width + cx]);
            if (cell == Surface.Wood || cell == Surface.Stone || cell == Surface.Dirt || cell == Surface.Water)
                return StepGround.Index(cell, View.GroundStuff.Grass, false, false);
            bool onPad = false;
            if (map.Pads != null && actor >= 0 && actor < w.ActorCount)
            {
                int t = (int)w.Actors[actor].Team;
                if (t >= 0 && t < map.Pads.Length && map.Pads[t] != null)
                {
                    PadDef pad = map.Pads[t];
                    double dx = x - pad.X, dz = z - pad.Z;
                    onPad = dx * dx + dz * dz < (pad.R + 2) * (pad.R + 2);
                }
            }
            // a1-sounds: what the ground shows (paved path, bare earth, corruption) and a laid bridge, behind SoundLab.PaintedSteps.
            bool lab = SoundLab.PaintedSteps;
            View.GroundStuff painted = lab ? View.GroundKinds.At(map, x, z) : View.GroundStuff.Grass;
            return StepGround.Index(cell, painted, lab && OnBuiltBridge(w, x, z), onPad);
        }

        /// <summary>A small Kaiju's step is quieter and higher than a grown one's; every other force plays as it is.</summary>
        static float StepGain(in WorldForce f, out float rate)
        {
            float size = f.Source == ForceSource.KaijuStep ? Mathf.Clamp(f.Strength / Footfalls.KaijuStepStrength, 0.3f, 1f) : 1f;
            rate = RockWeight.Rate(size);
            return RockWeight.Gain(size);
        }

        // ---- world forces (IWorldForceListener)
        public void OnForce(ref WorldForce f)
        {
            if (_muted || _paused) return;
            World w = _driver != null ? _driver.World : null;
            if (w == null || CriticalMass.Runtime.Flow.GameFlow.SaysNothing(_driver.Request)) return;
            int cue = SoundTable.ForceCue(f.Source, out Pick pick);
            if (cue >= 0)
            {
                bool corpse = f.Actor >= 0 && f.Actor < w.ActorCount && !w.Actors[f.Actor].Alive;
                if (pick != Pick.CorpseOnly || corpse) PlayCue(cue, f.X, f.Z, f.Actor == LocalSeat.Actor, false, StepGain(in f, out float rate), rate, f.Tick);
            }
            int sub = SoundTable.ForceSub(f.Source);
            if (sub < 0 || w.ActorCount == 0) return;
            float felt = CameraResponse.Felt(in f, w.X[LocalSeat.Actor], w.Z[LocalSeat.Actor]);
            bool shakeOff = FeelGate.ShakeScale <= 0f;
            if (felt >= (shakeOff ? CameraResponse.BassThreshold : CameraResponse.BassThreshold * 1.6f)) PlaySub(sub, felt, shakeOff);
        }

        // ---- the sim feed (ISoundSink)
        public void Play(in SoundRequest r)
        {
            CueDef c = SoundTable.Cue(r.Cue);
            if (c == null) return;
            if (!PlayCue(r.Cue, r.X, r.Z, r.Own, r.Threat, r.Gain, r.Rate, r.Tick)) return;
            // px lane F: the cue really started: write it to the player-feedback ledger (value = its mixer gain).
            if (r.Feedback > 0 && _lastSlot >= 0)
                CriticalMass.Runtime.Game.PlayerFeedback.Report((CriticalMass.Runtime.Game.FeedbackChannel)(r.Feedback - 1), r.FeedbackActor, _lastGain, _src[_lastSlot], r.Reason);
            if (r.RumbleMs > 0f && Near(r.X, r.Z, RumbleNear)) CameraResponse.Pulse(0.7f, 0.35f, r.RumbleMs);
            if (c.Layer != null) PlayCue(SoundTable.IndexOf(c.Layer), r.X, r.Z, r.Own, r.Threat, r.Gain * c.LayerGain, r.Rate, r.Tick);
        }

        public void Fuse(int slot, double x, double z, int endTick, int cue)
        {
            if (_muted || cue < 0 || !Ready || _clips[cue].Length == 0) return;
            int k = -1, oldest = 0;
            for (int i = 0; i < FuseVoices; i++)
            {
                if (_fuseSlot[i] == slot) { k = i; break; }
                if (k < 0 && _fuseSlot[i] < 0) k = i;
                if (_fuseEnd[i] < _fuseEnd[oldest]) oldest = i;
            }
            if (k < 0) k = oldest;
            _fuseSlot[k] = slot;
            _fuseEnd[k] = endTick;
            _fuseCue[k] = cue;
            _fuseX[k] = x;
            _fuseZ[k] = z;
            _fuseChanged[k] = true;
            CueDef c = SoundTable.Cue(cue);
            float g = Audible(c, x, z, false, out float pan, out _);
            if (c.Caption != null && g >= 0.25f && !_title) Caption(cue, pan);
        }

        public void Berserk(bool on, int cue)
        {
            _berserkCue = on ? cue : -1;   // UpdateLoops starts and stops it
        }

        const float RumbleNear = 14f;
        bool Near(double x, double z, float within) => ((float)x - _lx) * ((float)x - _lx) + ((float)z - _lz) * ((float)z - _lz) <= within * within;

        // ---- the hatch (HatchMix): the egg's own sounds, and the room everything else makes for them
        static readonly string[] HeroCues = { "kaiju_hatch", "kaiju_roar", "kaiju_roar_wild", "hatch_land", "egg_knock", KaijuVoice.BabyRoar };
        static readonly float[] HeroLevels = { HatchMix.ShellLevel, HatchMix.RoarLevel, HatchMix.RoarLevel, HatchMix.LandLevel, 1f, HatchMix.RoarLevel };
        readonly int[] _heroCue = new int[6];
        bool _heroKnown;
        double _hatchT = double.NaN, _hatchWas = double.NaN, _nextKnock = double.NegativeInfinity;
        float _rawSfx = 1f, _rawAmb = 1f, _rawOwn = 1f;

        /// <summary>One of the hatch's own sounds while the hatch is on: never ducked, never far away, never late. Its level, or 0 for any other.</summary>
        float Hero(int cue)
        {
            if (!HatchMix.Active(_hatchT)) return 0f;
            if (!_heroKnown)
            {
                _heroKnown = true;
                for (int i = 0; i < HeroCues.Length; i++) _heroCue[i] = SoundTable.IndexOf(HeroCues[i]);
            }
            for (int i = 0; i < _heroCue.Length; i++) if (_heroCue[i] == cue) return HeroLevels[i];
            return 0f;
        }

        int _eggStir = -1, _eggBeat;

        /// <summary>HatchMoment: a knock with every stir of the egg and its low heart, both louder and quicker to the end. Needs a world.</summary>
        void EggSounds(World w)
        {
            double left = HatchMoment.Left(w, _driver != null ? _driver.Alpha : 0.0);
            int stir = HatchStory.Stir(left), beat = (int)HatchStory.Beats(left);
            bool knocks = stir > _eggStir, beats = beat > _eggBeat;
            _eggStir = stir;
            _eggBeat = beat;
            if (_paused || _muted || _title) return;
            double ex = w.Map.Shrine.X, ez = w.Map.Shrine.Z;
            if (knocks) PlayCue(_heroCue[4] = SoundTable.IndexOf("egg_knock"), ex, ez, false, false, 0.45f + 0.55f * HatchStory.Strength(stir), 0.85f + 0.2f * HatchStory.Strength(stir), w.Tick);
            if (beats) PlayCue(SoundTable.IndexOf("egg_heart"), ex, ez, false, false, 0.5f + 0.5f * (float)((HatchStory.StirFrom - left) / HatchStory.StirFrom), 0.62f, w.Tick);
        }

        void UpdateHatch(World w)
        {
            _hatchT = HatchClock.Now(w, _driver != null ? _driver.Alpha : 0.0);
            double t = _hatchT, was = _hatchWas;
            _hatchWas = t;
            if (w == null)
            {
                // No match is built yet (the first frames of the game, or of a scene): no egg, so nothing of the last one may live on.
                _eggStir = -1;
                _eggBeat = 0;
                _nextKnock = double.NegativeInfinity;
                return;
            }
            bool big = HatchMoment.Now;
            if (big) EggSounds(w);
            if (!HatchMix.Active(t)) { _nextKnock = double.NegativeInfinity; return; }
            if (_paused || _muted || _title) return;
            double ex = w.Map.Shrine.X, ez = w.Map.Shrine.Z;
            if (big && t < 0) return;   // EggSounds knocks with the stirs that are seen
            if (t < HatchMix.Breath)
            {
                if (t < _nextKnock) return;
                _nextKnock = t + HatchMix.KnockGap(-t);
                float near = 1f - Mathf.Clamp01((float)(-t / HatchMix.Knocks));
                PlayCue(_heroCue[4] = SoundTable.IndexOf("egg_knock"), ex, ez, false, false, 0.55f + 0.45f * near, 0.95f + 0.2f * near, w.Tick);
                return;
            }
            _nextKnock = double.NegativeInfinity;
            if (t >= 0 && !(was >= 0)) CameraResponse.Pulse(0.8f, 0.6f, 180f);
            // In the sandbox it lands on the pedestal here (HatchWalk); a full match's hatchling stays where it broke out.
            if (DemoHooks.On(w) && t >= HatchMix.Land && was < HatchMix.Land)
            {
                PlayCue(SoundTable.IndexOf("hatch_land"), ex, ez, false, false, 1f, 1f, w.Tick);
                CameraResponse.Pulse(1f, 0.4f, 140f);
            }
        }

        private void OnTicked(World w)
        {
            // "Hill lost" and "Hut levelled up" stood on the menu: they were the match behind it. Its events are never read at all.
            if (CriticalMass.Runtime.Flow.GameFlow.SaysNothing(_driver != null ? _driver.Request : null)) { _skipped = true; return; }
            if (_skipped) { _skipped = false; _feed.Reset(); }
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            _captionMs = 0;
            long t1 = t0;
            try
            {
                UpdateHatch(w);   // before the feed: the crack on this tick already plays as the hatch's own
            }
            finally   // a fault there still goes to the log, but it never costs the tick its sounds
            {
                t1 = System.Diagnostics.Stopwatch.GetTimestamp();
                _feed.OnTick(w, this);
            }
            for (int i = 0; i < FuseVoices; i++)
                if (_fuseSlot[i] >= 0 && w.Tick >= _fuseEnd[i])
                {
                    _fuseSlot[i] = -1;
                    _fuseChanged[i] = true;
                }
            long t2 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (Ms(t0, t2) > SimDriverBehaviour.FreezeMs)
                MeasuredLine.Warn($"[CM.Freeze] in the sound tick: hatch {Ms(t0, t1):0} ms, events {Ms(t1, t2):0} ms, of that captions {_captionMs:0} ms (tick {w.Tick})");
        }

        // ------------------------------------------------------------------ starting
        // No pauses: a tick only decides and writes down what starts. The audio engine itself is asked once a frame, here, so many
        // ticks in one frame ask it once for each voice and not once for each tick, and a slow answer never sits inside a tick.

        private double _captionMs, _slowMs;
        private bool _skipped;
        private string _slowWhat;

        static double Ms(long from, long to) => (to - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        private void Caption(int cue, float pan)
        {
            long t = System.Diagnostics.Stopwatch.GetTimestamp();
            _captions.Show(cue, pan, Time.unscaledTime, CaptionShown);
            _captionMs += Ms(t, System.Diagnostics.Stopwatch.GetTimestamp());
        }

        /// <summary>One engine call is over: remembers the slowest one of this frame by name.</summary>
        private void Took(string call, AudioClip clip, ref long t)
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            double ms = Ms(t, now);
            t = now;
            if (ms <= _slowMs) return;
            _slowMs = ms;
            if (ms > 1.0) _slowWhat = call + " " + (clip != null ? clip.name + " (" + clip.loadState + ")" : "no clip");
        }

        /// <summary>Starts everything written down since the last call.</summary>
        private void FlushStarts()
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp(), t = t0;
            _slowMs = 0;
            _slowWhat = null;
            int n = 0;
            for (int i = 0; i < Voices; i++)
            {
                if (!_starts.Take(i, out SoundStart p)) continue;
                _lpf[i].cutoffFrequency = p.Cutoff;
                Begin(_src[i], in p, ref t);
                n++;
            }
            for (int i = 0; i < SubVoices; i++)
            {
                if (!_subStarts.Take(i, out SoundStart p)) continue;
                Begin(_sub[i], in p, ref t);
                n++;
            }
            for (int i = 0; i < FuseVoices; i++)
            {
                if (!_fuseChanged[i]) continue;
                _fuseChanged[i] = false;
                AudioSource s = _fuse[i];
                s.Stop();
                n++;
                if (_fuseSlot[i] >= 0)
                {
                    s.clip = _clips[_fuseCue[i]][0];
                    s.volume = 0f;
                    if (!_paused) s.Play();
                }
                Took("fuse", s.clip, ref t);
            }
            double all = Ms(t0, t);
            if (all > SimDriverBehaviour.FreezeMs)
                MeasuredLine.Warn($"[CM.Freeze] the audio engine held the game for {all:0} ms while {n} sounds started; the slowest call: {_slowWhat} {_slowMs:0} ms");
        }

        private void Begin(AudioSource s, in SoundStart p, ref long t)
        {
            s.Stop();
            Took("stop", s.clip, ref t);
            s.clip = p.Clip;
            s.pitch = p.Pitch;
            s.panStereo = p.Pan;
            s.volume = p.Volume;
            Took("set", p.Clip, ref t);
            if (p.Delay > 0.005f) s.PlayDelayed(p.Delay);
            else s.Play();
            Took("play", p.Clip, ref t);
        }

        // ------------------------------------------------------------------ playing

        private bool PlayUiCue(int cue, float gain)
        {
            if (cue < 0) return false;
            return PlayCue(cue, _lx, _lz, true, false, gain, 1f, Time.frameCount);
        }

        // px lane F: the slot and mixer gain of the last cue PlayCue started (the feedback ledger's source and value).
        private int _lastSlot = -1;
        private float _lastGain;
        private double _nextBeat;
        private int _heartCue = -2;

        /// <summary>
        /// px lane F: the autopilot cue outside the event stream (a HUD or flow caller). AutopilotChanged itself is routed by
        /// the feed (SoundTable Pick.Autopilot), so the event never needs this. Captioned ("Autopilot on" / "You have control").
        /// </summary>
        public static bool PlayAutopilot(bool on) => Instance != null && Instance.PlayUiCue(SoundTable.IndexOf(on ? "autopilot_on" : "autopilot_off"), 1f);

        /// <summary>
        /// px lane F, combine hook for CriticalHit (A victim, B attacker, Value kind 1 counter / 2 punish / 3 back hit): a hard
        /// crack with a high ring at the victim, own priority when I am either side, a little brighter for a back hit. The event
        /// itself is routed by the feed (SoundTable Pick.Critical); this is for a caller outside the event stream.
        /// </summary>
        public static bool PlayCritical(int victim, int attacker, int kind)
        {
            SoundDirector d = Instance;
            World w = d != null && d._driver != null ? d._driver.World : null;
            if (w == null || victim < 0 || victim >= w.ActorCount) return false;
            int cue = SoundTable.IndexOf("critical_hit");
            bool own = victim == LocalSeat.Actor || attacker == LocalSeat.Actor;
            return d.PlayCue(cue, w.X[victim], w.Z[victim], own, victim == LocalSeat.Actor, own ? 1f : 0.7f, kind == 3 ? 1.08f : 1f, w.Tick);
        }

        /// <summary>px lane F: one heartbeat every 1 / rate seconds while the feed's Heartbeat is on; the music dips slightly.</summary>
        private void UpdateHeartbeat()
        {
            float rate = _feed.Heart.Rate;
            bool live = rate > 0f && !_paused && !_muted && !_title;
            MusicDirector.LowHealthDuck = live ? Heartbeat.MusicDuck : 1f;
            double now = Time.unscaledTimeAsDouble;
            if (!live) { _nextBeat = 0; return; }
            if (now < _nextBeat) return;
            _nextBeat = now + 1.0 / rate;
            if (_heartCue == -2) _heartCue = SoundTable.IndexOf("heartbeat");
            if (PlayUiCue(_heartCue, 1f) && _lastSlot >= 0)
                CriticalMass.Runtime.Game.PlayerFeedback.Report(CriticalMass.Runtime.Game.FeedbackChannel.LowHealthCue, LocalSeat.Actor, rate, _src[_lastSlot]);
        }

        /// <summary>Gain after distance (0 = inaudible), pan and the low-pass cutoff for a cue at sim (x, z).</summary>
        private float Audible(CueDef c, double x, double z, bool own, out float pan, out float cutoff)
        {
            pan = 0f;
            cutoff = SoundSpace.OpenCutoff;
            _below = 0f;
            if (c.Range == SoundRange.Ui) return 1f;
            float dx = (float)x - _lx, dz = (float)z - _lz;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            SoundSpace.Range(c.Range, out float near, out float far);
            _below = 0f;
            if (_cam != null && _unitsPerHalfH > 0f)
            {
                // b15: placed by where it is on screen (pan by screen x, distance by screen distance, darker below centre)
                Vector3 v = _cam.WorldToViewportPoint(SimSpace.ToWorld(x, 0.0, z));
                float vx = v.z > 0f ? v.x : 0.5f, vy = v.z > 0f ? v.y : -1f;
                SoundSpace.Screen(vx, vy, _aspect, _unitsPerHalfH, out pan, out d, out _below);
            }
            else pan = SoundSpace.Pan(dx, -dz, _rx, _rz);   // Sim z runs south; world z = -sim z (SimSpace).
            float g = SoundSpace.Gain(d, near, far);
            if (own) { g = Mathf.Max(g, 0.8f); _below = 0f; }
            cutoff = SoundSpace.DepthCutoff(SoundSpace.LowPass(d, near, far), _below);
            return g * SoundSpace.DepthGain(_below);
        }

        // b15: the screen-space camera state (UpdateListener) and the last placement's depth below the centre row
        private UnityEngine.Camera _cam;
        private float _aspect = 16f / 9f, _unitsPerHalfH, _below;
        private double _lastBehind = double.NegativeInfinity;
        private int _behindCue = -2, _climbCue = -2;

        /// <summary>b15: the "behind you" tick, panned to where the threat is (a UI-range cue, so its pan is set here).</summary>
        private void PlayBehindTick(float pan, int tick)
        {
            if (_behindCue == -2) _behindCue = SoundTable.IndexOf("sb_behind_tick");
            if (_behindCue < 0 || _clips[_behindCue].Length == 0) return;
            CueDef c = SoundTable.Cue(_behindCue);
            double now = Time.unscaledTimeAsDouble;
            AudioClip clip = _clips[_behindCue][0];
            _plan.BeginFrame(Time.frameCount);
            int slot = _plan.Request(_behindCue, SoundSpace.Priority(c.Priority, 1f, false, true), now, clip.length, false);
            if (slot < 0) return;
            _lastBehind = now;
            _base[slot] = c.Gain;
            _own[slot] = true;
            _hero[slot] = false;
            _busOf[slot] = c.Bus;
            _starts.Set(slot, new SoundStart { Clip = clip, Pitch = 1f, Pan = Mathf.Clamp(pan * 1.2f, -1f, 1f), Cutoff = SoundSpace.OpenCutoff, Volume = c.Gain * DuckFor(c.Bus, true) });
            Played++;
            if (c.Caption != null && !_title) Caption(_behindCue, pan);
        }

        /// <summary>b15: a hit on a barricade slot: a Builder wall gets the stone chip (sb_wall_hit), a barricade its wood knock.
        /// Called by StructureDamage with the slot index.</summary>
        public static bool PlayStructureHit(int slot, double simX, double simZ)
        {
            SoundDirector d = Instance;
            World w = d != null && d._driver != null ? d._driver.World : null;
            // px lane F: the sim's StructureHit event already played this knock (SoundFeed Pick.Structure): no second one.
            if (w != null && w.Tick - d._feed.LastStructureTick <= 3) return false;
            bool wall = w != null && CriticalMass.Sim.Core.BuilderWalls.IsWallSlot(w, slot);
            return PlayCueAt(wall ? "sb_wall_hit" : "barricade_hit", simX, simZ);
        }

        private bool PlayCue(int cue, double x, double z, bool own, bool threat, float gainScale, float rateScale, int tick)
        {
            CueDef c = SoundTable.Cue(cue);
            if (c == null || c.Loop) return false;
            if (!Ready) { Refused++; return false; }   // asked from outside before the voices are built; InitCore has logged why
            bool uiBus = c.Bus == SoundBus.Ui || c.Bus == SoundBus.Stinger;
            if (_muted || (_paused && !uiBus)) { Refused++; return false; }
            AudioClip[] clips = _clips[cue];
            if (clips.Length == 0) { Refused++; return false; }
            if (c.Bus == SoundBus.Sub) return PlaySub(cue, gainScale, true);

            float dist = 0f;
            if (c.Range != SoundRange.Ui)
            {
                float dx = (float)x - _lx, dz = (float)z - _lz;
                dist = Mathf.Sqrt(dx * dx + dz * dz);
                if (c.FarCue != null && dist > c.FarDistance)
                {
                    int far = SoundTable.IndexOf(c.FarCue);
                    // a1-sounds: a Lab twin only while its switch is on; else the near cue plays on, as before
                    if (far >= 0 && far != cue && (!SoundTable.Cue(far).Lab || SoundLab.KaijuFar)) return PlayCue(far, x, z, own, threat, gainScale, rateScale, tick);
                }
            }
            // b15: LESS SOUND keeps your own sounds, threats and the big ones (priority 50+) from the crowd
            if (GameSettings.LessSound && !own && !threat && c.Bus == SoundBus.Sfx && c.Priority < 50) { Refused++; return false; }
            float g = Audible(c, x, z, own, out float pan, out float cutoff);
            float heroLevel = Hero(cue);
            bool hero = heroLevel > 0f;
            if (g < 0.02f && !hero) { Refused++; return false; }
            float below = _below;
            float delay = c.Range >= SoundRange.Far ? SoundSpace.Delay(dist) : 0f;
            if (hero) { g = Mathf.Max(g, 0.85f); cutoff = SoundSpace.OpenCutoff; delay = 0f; }

            uint seed = (uint)tick * 0x9E3779B1u ^ (uint)cue * 0x85EBCA77u ^ ++_serial * 0xC2B2AE3Du;
            float pj = (SoundSynth.Unit(seed, 1) * 2f - 1f) * c.PitchJitter;
            float vj = (SoundSynth.Unit(seed, 2) * 2f - 1f) * c.VolJitter;
            float pitch = Mathf.Clamp(c.Rate * rateScale * (1f + pj), 0.3f, 3f);
            // Never the same variation twice in a row.
            int n = clips.Length;
            int idx = n == 1 ? 0 : (_cursor[cue] + 1 + (int)(SoundSynth.Unit(seed, 3) * (n - 1) * 0.999f)) % n;
            _cursor[cue] = idx;
            AudioClip clip = clips[idx];
            double now = Time.unscaledTimeAsDouble;
            float worldGain = uiBus ? 1f : TitleWorldGain(_title, MusicDirector.CurrentState, CriticalMass.Runtime.Menus.StoryIntro.IsPlaying) * FilmWorldGain;
            if (worldGain <= 0f) { Refused++; return false; }
            float gain = Mathf.Clamp01(c.Gain * gainScale * g * (1f + vj) * worldGain * (own ? 1.1f : 1f));
            CriticalMass.Runtime.Game.Shout about = _title || c.Range != SoundRange.Ui && !hero && dist > NearNews ? CriticalMass.Runtime.Game.Shout.None : CriticalMass.Runtime.Game.LoudOrder.Of(c.Id);
            gain *= CriticalMass.Runtime.Game.LoudOrder.Level(about, now);
            if (hero) gain *= heroLevel;

            _plan.BeginFrame(Time.frameCount);
            int slot = _plan.Request(cue, SoundSpace.Priority(c.Priority, g, own, threat), now, clip.length / pitch + delay, own);
            if (slot < 0) { Refused++; return false; }
            CriticalMass.Runtime.Game.LoudOrder.Rings(about, now);
            _lastSlot = slot;
            _lastGain = gain;
            _base[slot] = gain;
            _own[slot] = own;
            _hero[slot] = hero;
            _busOf[slot] = c.Bus;
            _starts.Set(slot, new SoundStart { Clip = clip, Pitch = pitch, Pan = pan, Cutoff = cutoff, Volume = hero ? gain : gain * DuckFor(c.Bus, own), Delay = delay });
            Played++;
            if (c.Caption != null && g >= 0.15f && !_title) Caption(cue, pan);
            if (SoundSpace.BehindYou(threat, own, below, now, _lastBehind)) PlayBehindTick(pan, tick);
            return true;
        }

        /// <summary>A kaiju's blow or fall farther away than this (sim units) is no news to this player: it stays a sound of the world.</summary>
        private const float NearNews = 20f;

        private bool PlaySub(int cue, float intensity, bool shakeOff)
        {
            if (_muted || _paused || cue < 0) return false;
            AudioClip[] clips = _clips[cue];
            if (clips.Length == 0) return false;
            double now = Time.unscaledTimeAsDouble;
            CueDef c = SoundTable.Cue(cue);
            if (now - _subLast[cue] < c.Cooldown) { Refused++; return false; }
            int k = _subEnds[0] <= _subEnds[1] ? 0 : 1;
            _subStarts.Set(k, new SoundStart { Clip = clips[0], Pitch = 1f, Volume = Mathf.Clamp01(c.Gain * Mathf.Clamp01(intensity) * (shakeOff ? 1f : SubWithShake) * _duckSfx) });
            _subEnds[k] = now + clips[0].length;
            _subLast[cue] = now;
            Played++;
            return true;
        }

        private float DuckFor(SoundBus bus, bool own)
        {
            switch (bus)
            {
                case SoundBus.Ui:
                case SoundBus.Stinger: return 1f;
                case SoundBus.Ambience: return _duckAmb;
                default: return own ? _duckOwn : _duckSfx;
            }
        }

        private void StopAll(bool loopsToo)
        {
            _starts.Clear();
            _subStarts.Clear();
            for (int i = 0; i < FuseVoices; i++) _fuseChanged[i] = false;
            if (_src == null) return;
            for (int i = 0; i < Voices; i++) _src[i].Stop();
            for (int i = 0; i < SubVoices; i++) { _sub[i].Stop(); _subEnds[i] = 0; }
            _plan?.ReleaseAll();
            for (int i = 0; i < FuseVoices; i++) { _fuse[i].Stop(); _fuseSlot[i] = -1; }
            _wind.Stop();
            _water.Stop();
            _berserk.Stop();
            if (loopsToo) _berserkCue = -1;
        }

        // ------------------------------------------------------------------ per frame (mixing only: no allocation)

        private void LateUpdate() { var c = CriticalMass.Runtime.Game.FrameCost.Enter(); try { LateUpdateBody(); } finally { CriticalMass.Runtime.Game.FrameCost.Exit(CriticalMass.Runtime.Game.FrameCost.Slot.Sound, c); } }

        private void LateUpdateBody()
        {
            if (!UpdateGuard()) return;
            if (_driver == null && (_lookupFrames++ % 15) == 0)
            {
                _driver = FindAnyObjectByType<SimDriverBehaviour>();
                _input = _driver != null ? _driver.GetComponent<HumanInputSource>() : null;
            }
            if (_driver != _subscribedDriver)
            {
                if (_subscribedDriver != null) _subscribedDriver.Ticked -= OnTicked;
                _subscribedDriver = _driver;
                _feed.Reset();
                if (_driver != null) _driver.Ticked += OnTicked;
            }
            WorldForceBus bus = WorldForceBus.Active;
            if (bus != _forceBus)
            {
                if (_forceBus != null) _forceBus.Unsubscribe(this);
                _forceBus = bus;
                bus?.Subscribe(this);
            }
            World w = _driver != null ? _driver.World : null;
            _title = _driver != null && (CriticalMass.Runtime.Flow.GameFlow.SaysNothing(_driver.Request) || _driver.TryGetComponent(out TitleScreen _));   // the home and class pages too, not only the title

            bool paused = _input != null && _input.State.Paused;
            if (paused != _paused)
            {
                _paused = paused;
                if (paused)
                {
                    for (int i = 0; i < Voices; i++) if (_busOf[i] != SoundBus.Ui && _busOf[i] != SoundBus.Stinger) { _starts.Drop(i); _src[i].Stop(); _plan.Release(i); }
                    _subStarts.Clear();
                    for (int i = 0; i < SubVoices; i++) _sub[i].Stop();
                    for (int i = 0; i < FuseVoices; i++) _fuse[i].Pause();
                    _wind.Pause();
                    _water.Pause();
                    _berserk.Pause();
                }
                else
                {
                    for (int i = 0; i < FuseVoices; i++) if (_fuseSlot[i] >= 0) _fuse[i].UnPause();
                    _wind.UnPause();
                    _water.UnPause();
                    _berserk.UnPause();
                }
            }

            UpdateListener(w);
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            bool announcer = Announcer.IsSpeaking;
            bool moment = Time.unscaledTimeAsDouble < _momentUntil;
            _rawSfx = DuckMix.Step(_rawSfx, DuckMix.Target(SoundBus.Sfx, false, announcer, moment), dt);
            _rawOwn = DuckMix.Step(_rawOwn, DuckMix.Target(SoundBus.Sfx, true, announcer, moment), dt);
            _rawAmb = DuckMix.Step(_rawAmb, DuckMix.Target(SoundBus.Ambience, false, announcer, moment), dt);
            try { UpdateHatch(w); }
            finally { AfterHatch(w, now); }   // a fault there still goes to the log, but it never costs the frame its other sounds
        }

        /// <summary>The rest of the frame: the levels, what starts now, the loops and the small sounds of the place.</summary>
        private void AfterHatch(World w, float now)
        {
            float hush = HatchMix.World(_hatchT, HatchClock.Shared.Berserk);
            _duckSfx = _rawSfx * hush;
            _duckAmb = _rawAmb * hush;
            _duckOwn = _rawOwn * HatchMix.Own(_hatchT, HatchClock.Shared.Berserk);

            FlushStarts();   // what this frame's ticks asked for, before the levels below are set on it
            if (!_muted)
            {
                double dnow = Time.unscaledTimeAsDouble;
                int busy = _plan.BusyCount(dnow);
                for (int i = 0; i < Voices; i++)
                {
                    if (!_plan.Busy(i, dnow)) continue;
                    if (_hero[i]) continue;   // the hatch's own sounds stay at the level they started
                    _src[i].volume = _base[i] * DuckFor(_busOf[i], _own[i]) * SoundSpace.Crowd(busy, _own[i] || _busOf[i] != SoundBus.Sfx);
                }
                UpdateLoops(w);
                UpdateBirds(w);
                UpdateBridges(w);
                UpdateHeartbeat();
                if (Time.unscaledTimeAsDouble >= _levelUpAt)
                {
                    _levelUpAt = double.MaxValue;
                    PlayUiCue(SoundTable.EdgeCue(SoundEdge.LevelUp), 1f);
                }
            }
            FlushStarts();   // the birds, the heartbeat and the level up of just now
            if (!_fallsFound && w != null && (Time.frameCount % 30) == 0 && _fallTries < 40) FindFalls(w);
            // b14 review: no sound caption over the Characters screen, Controls page or another menu that covers the match
            // review fix round 2 (pass-2 defect 5): no caption line under my feet during a fight (PxFight); they come back after
            _captions.Update(now, SoundCaptions.HiddenNow(_paused, _title) || CriticalMass.Runtime.Hud.Player.PxFight.Active);
        }

        private void UpdateListener(World w)
        {
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam != null)
            {
                Transform t = cam.transform;
                Vector3 p = t.position, f = t.forward;
                Vector3 focus = f.y < -0.05f ? p + f * (-p.y / f.y) : p;
                SimSpace.ToSim(focus, out double sx, out double sz);
                _lx = (float)sx;
                _lz = (float)sz;
                Vector3 r = t.right;
                float len = Mathf.Sqrt(r.x * r.x + r.z * r.z);
                if (len > 1e-4f) { _rx = r.x / len; _rz = r.z / len; }
                // b15: the screen's scale at the centre row (world units from the focus to the right edge / aspect)
                _cam = cam;
                _aspect = Mathf.Max(0.5f, cam.aspect);
                Ray edge = cam.ViewportPointToRay(new Vector3(1f, 0.5f, 0f));
                if (f.y < -0.05f && edge.direction.y < -1e-3f)
                {
                    Vector3 g = edge.origin + edge.direction * (-edge.origin.y / edge.direction.y);
                    float half = new Vector2(g.x - focus.x, g.z - focus.z).magnitude;
                    _unitsPerHalfH = half > 0.5f ? half / _aspect : 0f;
                }
                else _unitsPerHalfH = 0f;
            }
            else
            {
                _cam = null;
                if (w != null && w.ActorCount > 0)
                {
                    _lx = (float)w.X[LocalSeat.Actor];
                    _lz = (float)w.Z[LocalSeat.Actor];
                }
            }
        }

        private void UpdateLoops(World w)
        {
            bool world = w != null && !_paused;
            int windCue = SoundTable.EdgeCue(SoundEdge.Wind), waterCue = SoundTable.EdgeCue(SoundEdge.Water);
            // Wind: under the match only (never on the title or under the film; b12-jz).
            float rim = 1f;
            if (world && w.Map != null && w.Map.Width > 0 && w.Map.Height > 0)
            {
                float rx = 2f * _lx / w.Map.Width - 1f, rz = 2f * _lz / w.Map.Height - 1f;
                rim = NearBeds.RimWind(Mathf.Sqrt(rx * rx + rz * rz));
            }
            float windGain = WindGain(_title, SoundTable.Cue(windCue).Gain * rim, _duckAmb, FilmWorldGain);
            Loop(_wind, windCue, world && windGain > 0f, windGain, 0f);
            UpdatePlaces(w, world, waterCue);
            // Berserk: at the Kaiju.
            if (_berserkCue >= 0 && world)
            {
                CueDef c = SoundTable.Cue(_berserkCue);
                float g = Audible(c, w.Kaiju.X, w.Kaiju.Z, false, out float pan, out float cutoff);
                _berserkLpf.cutoffFrequency = cutoff;
                Loop(_berserk, _berserkCue, true, Mathf.Max(0.35f, g) * c.Gain * _rawSfx * HatchMix.Loop(_hatchT), pan);
            }
            else if (_berserk.isPlaying) _berserk.Stop();
            // Fuses: where they lie.
            for (int i = 0; i < FuseVoices; i++)
            {
                if (_fuseSlot[i] < 0) continue;
                CueDef c = SoundTable.Cue(_fuseCue[i]);
                float g = Audible(c, _fuseX[i], _fuseZ[i], false, out float pan, out float cutoff);
                _fuseLpf[i].cutoffFrequency = cutoff;
                _fuse[i].volume = g * c.Gain * _duckSfx;
                _fuse[i].panStereo = pan;
                if (!_fuse[i].isPlaying && world) _fuse[i].Play();
            }
        }

        /// <summary>
        /// b12-jz (pure; tests): the wind bed's volume. Zero on the title screen (it was the steady hiss heard at boot,
        /// under the attract match, before the title's own music) and zero under the film; in a match it is the cue gain
        /// times the ambience duck and the film ramp.
        /// </summary>
        public static float WindGain(bool title, float cueGain, float duckAmb, float filmWorldGain) =>
            title ? 0f : Mathf.Max(0f, cueGain * duckAmb * filmWorldGain);

        /// <summary>
        /// b12-jz (pure; tests): the gain of world (non-UI) one-shots. In a match 1. On the title they wait for the title's
        /// own audio: silent until the title music is playing or the story intro owns the screen, then TitleGain. So no
        /// world sound plays at boot before the title's music or film.
        /// </summary>
        public static float TitleWorldGain(bool title, MusicState music, bool storyPlaying) =>
            !title ? 1f : music != MusicState.Silent || storyPlaying ? TitleGain : 0f;

        private void Loop(AudioSource s, int cue, bool on, float volume, float pan)
        {
            if (!on || cue < 0 || _clips[cue].Length == 0)
            {
                if (s.isPlaying && !_paused) s.Stop();
                return;
            }
            if (s.clip != _clips[cue][0]) s.clip = _clips[cue][0];
            s.volume = volume;
            s.panStereo = pan;
            if (!s.isPlaying) s.Play();
        }

        /// <summary>The water's voice plays the strongest of the places near the middle of the screen: a waterfall, the hill or trees.</summary>
        private void UpdatePlaces(World w, bool world, int waterCue)
        {
            if (!world || _title) { if (_water.isPlaying && !_paused) _water.Stop(); _beds.Reset(); return; }
            if (_bedCue[0] == -2)
            {
                _bedCue[NearBeds.Water] = waterCue;
                _bedCue[NearBeds.Hill] = SoundTable.IndexOf("amb_hill");
                _bedCue[NearBeds.Leaves] = SoundTable.IndexOf("amb_leaves");
            }
            if ((Time.frameCount % 12) == 0)
            {
                _nearFall = Nearest(_fallX, _fallZ, _fallCount);
                _nearTree = Nearest(_treeX, _treeZ, _treeCount);
                _nearBridge = Nearest(_bridgeX, _bridgeZ, _bridgeCount);
                _nearShore = SoundLab.ShoreWater ? Nearest(_shoreX, _shoreZ, _shoreCount) : -1;
            }
            HillDef hill = w.Map != null ? w.Map.Hill : null;
            _bedGain[NearBeds.Water] = _nearFall >= 0 ? PlaceGain(_nearFall, _fallX, _fallZ, 4f, 26f, waterCue) : 0f;
            float shore = _nearShore >= 0 && _nearShore < _shoreCount ? PlaceGain(_nearShore, _shoreX, _shoreZ, NearBeds.ShoreNear, NearBeds.ShoreFar, waterCue) * NearBeds.ShoreShare : 0f;
            bool shoreWins = shore > _bedGain[NearBeds.Water];
            if (shoreWins) _bedGain[NearBeds.Water] = shore;
            _bedGain[NearBeds.Hill] = hill == null ? 0f : SoundSpace.Gain(Far((float)hill.X, (float)hill.Z), (float)hill.R, (float)hill.R + 9f) * SoundTable.Cue(_bedCue[NearBeds.Hill]).Gain;
            _bedGain[NearBeds.Leaves] = _nearTree >= 0 ? PlaceGain(_nearTree, _treeX, _treeZ, 2f, 10f, _bedCue[NearBeds.Leaves]) : 0f;
            float g = _beds.Step(_bedGain, Time.unscaledDeltaTime) * _duckAmb * FilmWorldGain, pan = 0f;
            int now = _beds.Now;
            if (now == NearBeds.Water && shoreWins) pan = SoundSpace.Pan(_shoreX[_nearShore] - _lx, -(_shoreZ[_nearShore] - _lz), _rx, _rz);
            else if (now == NearBeds.Water && _nearFall >= 0) pan = SoundSpace.Pan(_fallX[_nearFall] - _lx, -(_fallZ[_nearFall] - _lz), _rx, _rz);
            else if (now == NearBeds.Hill && hill != null) pan = SoundSpace.Pan((float)hill.X - _lx, -((float)hill.Z - _lz), _rx, _rz);
            else if (now == NearBeds.Leaves && _nearTree >= 0) pan = SoundSpace.Pan(_treeX[_nearTree] - _lx, -(_treeZ[_nearTree] - _lz), _rx, _rz);
            Loop(_water, _bedCue[now], true, g, pan);
        }

        private float Far(float x, float z) => Mathf.Sqrt((x - _lx) * (x - _lx) + (z - _lz) * (z - _lz));
        private float PlaceGain(int i, float[] x, float[] z, float near, float far, int cue) => SoundSpace.Gain(Far(x[i], z[i]), near, far) * SoundTable.Cue(cue).Gain;

        private int Nearest(float[] x, float[] z, int count)
        {
            int best = -1;
            float bd = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                float dx = x[i] - _lx, dz = z[i] - _lz, d = dx * dx + dz * dz;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        /// <summary>A bridge close by gives a creak now and then, as the birds do.</summary>
        private void UpdateBridges(World w)
        {
            if (w == null || _paused || _title || GameSettings.LessSound || _nearBridge < 0) return;
            double now = Time.unscaledTimeAsDouble;
            if (now < _nextCreak || Far(_bridgeX[_nearBridge], _bridgeZ[_nearBridge]) > 7f) return;
            _nextCreak = now + 3.5 + 5.0 * SoundSynth.Unit(++_serial * 0x27D4EB2Fu, 5);
            if (_creakCue == -2) _creakCue = SoundTable.IndexOf("amb_bridge");
            if (w.Match.Phase != MatchPhase.Ended) PlayCue(_creakCue, _bridgeX[_nearBridge], _bridgeZ[_nearBridge], false, false, 1f, 1f, w.Tick);
        }

        private void UpdateBirds(World w)
        {
            if (w == null || _paused || GameSettings.LessSound) return;   // b15: LESS SOUND has no birds
            double now = Time.unscaledTimeAsDouble;
            if (now < _nextBird) return;
            uint seed = ++_serial * 0x27D4EB2Fu;
            KaijuState k = w.Kaiju != null ? w.Kaiju.State : KaijuState.Egg;
            // Birds go quiet once the Kaiju is up and vanish in berserk.
            double gap = 3.0 + 6.0 * SoundSynth.Unit(seed, 1);
            if (k != KaijuState.Egg) gap *= 3.0;
            _nextBird = now + gap;
            if (k == KaijuState.Berserk || w.Match.Phase == MatchPhase.Ended) return;
            float ang = SoundSynth.Unit(seed, 2) * Mathf.PI * 2f, r = 6f + 10f * SoundSynth.Unit(seed, 3);
            int cue = SoundTable.EdgeCue(SoundSynth.Unit(seed, 4) < 0.7f ? SoundEdge.Bird : SoundEdge.BirdTrill);
            PlayCue(cue, _lx + Mathf.Cos(ang) * r, _lz + Mathf.Sin(ang) * r, false, false, 1f, 1f, w.Tick);
        }

        private void FindFalls(World w)
        {
            _fallTries++;
            WorldView view = FindAnyObjectByType<WorldView>();
            if (view == null || view.Plan == null) return;
            _fallCount = 0;
            List<WorldPlacement> ps = view.Plan.Placements;
            _treeCount = _bridgeCount = 0;
            for (int i = 0; i < ps.Count; i++)
            {
                string piece = ps[i].Piece;
                if (piece == null) continue;
                if (string.Equals(piece, "env_waterfall", StringComparison.Ordinal) && (!View.Dressing.WaterLight.On || View.Dressing.WaterLight.Pouring(ps[i], View.Dressing.WaterLight.Yaw, out _))) Add(ps[i], _fallX, _fallZ, ref _fallCount);
                else if (piece.IndexOf("tree", StringComparison.Ordinal) >= 0) Add(ps[i], _treeX, _treeZ, ref _treeCount);
                else if (piece.IndexOf("bridge", StringComparison.Ordinal) >= 0) Add(ps[i], _bridgeX, _bridgeZ, ref _bridgeCount);
            }

            static void Add(in WorldPlacement p, float[] x, float[] z, ref int count)
            {
                if (count >= x.Length) return;
                x[count] = (float)p.SimX;
                z[count++] = (float)p.SimZ;
            }
            _shoreCount = w != null && w.Map != null ? NearBeds.ShorePoints(w.Map.Cells, w.Map.Width, w.Map.Height, _shoreX, _shoreZ) : 0;
            _fallsFound = true;
        }
    }

    /// <summary>One sound to start: what the audio engine is told.</summary>
    public struct SoundStart
    {
        public AudioClip Clip;
        public float Pitch, Pan, Cutoff, Volume, Delay;
    }

    /// <summary>The sounds waiting to start, at most one for each voice: a newer one takes the place of one that never began. Pure.</summary>
    public sealed class StartList
    {
        readonly SoundStart[] _at;
        readonly bool[] _on;
        public int Waiting { get; private set; }

        public StartList(int voices) { _at = new SoundStart[voices]; _on = new bool[voices]; }

        public void Set(int voice, in SoundStart s)
        {
            if (!_on[voice]) Waiting++;
            _on[voice] = true;
            _at[voice] = s;
        }

        /// <summary>Hands the voice's waiting sound over, once.</summary>
        public bool Take(int voice, out SoundStart s)
        {
            s = _at[voice];
            return Drop(voice);
        }

        public bool Drop(int voice)
        {
            if (!_on[voice]) return false;
            _on[voice] = false;
            Waiting--;
            return true;
        }

        public void Clear() { for (int i = 0; i < _on.Length; i++) Drop(i); }
    }

    /// <summary>
    /// Captions for important non-speech cues (bottom centre, above the announcer's subtitle band): up to three chunky
    /// stickers in the HUD's Panel Navy and Warm Cream, each 2.4 s, the same cue at most every 4 s, with a side marker
    /// when the sound is off to the left or right. Shown while subtitles are on (the Access tab's SUBTITLES line). Text
    /// comes from the words pack (Resources Lore/sound-captions.json: { "captions": [ { "id", "text" } ] }) when present,
    /// else the table's built-in caption. Every string is built at load: showing one never allocates.
    /// </summary>
    public sealed class SoundCaptions
    {
        /// <summary>fix/hud-containment-3 (walk: stacked captions; "Hill captured" up with "contested"): ONE caption at a
        /// time on the lowest caption row. A caption of the same family (hill_captured / hill_contested / hill_lost) replaces
        /// the one shown at once, past the repeat gap, so the words always match the hill now. A different caption waits
        /// until the shown one has been up MinShow seconds (one waiting, the newest wins).</summary>
        public const int Lines = 1;
        public const float MinShow = 0.8f;
        private readonly string[] _family;
        private int _pendCue = -1;
        private float _pendPan;
        private Action<string> _pendRaised;
        public const float Life = 2.4f, RepeatGap = 4f, Fade = 0.15f, LineH = HudZones.CaptionH, LineW = HudZones.CaptionW, Gap = HudZones.CaptionGap;

        [Serializable] private sealed class Row { public string id; public string text; }
        [Serializable] private sealed class Pack { public Row[] captions; }

        private readonly Canvas _canvas;
        private readonly RectTransform _space;
        private readonly CanvasGroup[] _group = new CanvasGroup[Lines];
        private readonly Text[] _text = new Text[Lines];
        private readonly float[] _start = new float[Lines], _until = new float[Lines];
        private readonly int[] _cue = new int[Lines];
        private readonly string[][] _words;
        private readonly float[] _last;

        /// <summary>b15 view polish (item 4): captions hide while paused, on the title, or under ANY menu or overlay (the
        /// shared MenuGate: they are a screen-space overlay canvas and drew over class select and the profile).</summary>
        public static bool HiddenNow(bool paused, bool title) => paused || title || CriticalMass.Runtime.Menus.MenuGate.AnyOpen;

        public SoundCaptions(Transform parent)
        {
            int n = SoundTable.Cues.Length;
            _words = new string[n][];
            _last = new float[n];
            _family = new string[n];
            var overrides = LoadPack();
            for (int i = 0; i < n; i++)
            {
                _last[i] = -100f;
                string id = SoundTable.Cues[i].Id ?? string.Empty;
                int us = id.IndexOf('_');
                _family[i] = us > 0 ? id.Substring(0, us) : id;
                string t = SoundTable.Cues[i].Caption;
                if (t == null) continue;
                if (overrides != null && overrides.TryGetValue(SoundTable.Cues[i].Id, out string o) && !string.IsNullOrEmpty(o)) t = o;
                _words[i] = new[] { "< " + t, t, t + " >" };
            }
            for (int k = 0; k < Lines; k++) _cue[k] = -1;

            var go = new GameObject("Sound Captions Canvas", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 29;   // just under the announcer's subtitles (30)
            var root = (RectTransform)go.transform;
            _space = MenuUi.Rt(root, "Space");
            _space.anchorMin = _space.anchorMax = new Vector2(0.5f, 0.5f);
            _space.pivot = new Vector2(0.5f, 0.5f);
            _space.sizeDelta = new Vector2(HudLayout.RefW, HudLayout.RefH);
            for (int k = 0; k < Lines; k++)
            {
                Rect cr = HudZones.Caption(k);   // hud-containment-1: the centre-bottom lane, above the subtitles
                VectorShape panel = MenuUi.Panel(_space, "Caption " + k, cr.x, cr.y, cr.width, cr.height);
                panel.OutlinePx = 3f;
                panel.RimPx = 2f;
                _group[k] = panel.gameObject.AddComponent<CanvasGroup>();
                _group[k].alpha = 0f;
                _group[k].interactable = false;
                _group[k].blocksRaycasts = false;
                _text[k] = MenuUi.Fit(MenuUi.Label(panel.transform, "Text", CMTokens.Ui, 20, CMTokens.WarmCream.Color, TextAnchor.MiddleCenter, 12f, 0f, LineW - 24f, LineH, string.Empty, 2f), 14);
            }
            _canvas.enabled = false;
        }

        private static Dictionary<string, string> LoadPack()
        {
            TextAsset ta = Resources.Load<TextAsset>("Lore/sound-captions");
            if (ta == null) return null;
            try
            {
                Pack p = JsonUtility.FromJson<Pack>(ta.text);
                if (p == null || p.captions == null) return null;
                var d = new Dictionary<string, string>();
                foreach (Row r in p.captions) if (r != null && r.id != null) d[r.id] = r.text;
                return d;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SoundCaptions] words pack unreadable: " + e.Message);
                return null;
            }
        }

        /// <summary>polish-3: the hill-state caption family ("hill_captured", "hill_lost", "hill_contested").</summary>
        public const string HillFamily = "hill";

        /// <summary>polish-3 (owner: HUD items "not respecting each other's time on screen"; capture showed a "Hill lost"
        /// pill above the banner "The hill is contested."): hill news is said ONCE. While the announcer's banner owns the
        /// hill news (saying or about to say a hill line) a hill caption is not shown, a shown one is cut at once (no fade,
        /// so no ghost outline is left behind) and a waiting one is dropped. Other captions are untouched.</summary>
        public static bool YieldsToBanner(string family, bool bannerOwnsHillNews) =>
            bannerOwnsHillNews && string.Equals(family, HillFamily, StringComparison.Ordinal);

        /// <summary>mv-6 readability-3 item 5: the banner's line holds the caption back (class moves only).</summary>
        static bool BannerHolds() => CriticalMass.Runtime.Hud.Player.WorldWords.MovesCap && Announcer.SubtitlesEnabled && Announcer.IsSpeaking;

        /// <summary>Below this the fading pill is snapped to fully clear (no faint outline left on screen).</summary>
        public const float GhostAlpha = 0.04f;

        /// <summary>The pill's alpha at a moment of its life: fades in and out over Fade, and never a faint ghost.</summary>
        public static float AlphaAt(float now, float start, float until)
        {
            if (now >= until || now < start) return 0f;
            float a = Mathf.Min(Mathf.Clamp01((now - start) / Fade), Mathf.Clamp01((until - now) / Fade));
            return a < GhostAlpha ? 0f : a;
        }

        public void Show(int cue, float pan, float now, Action<string> raised)
        {
            if (cue < 0 || cue >= _words.Length || _words[cue] == null) return;
            if (!Announcer.SubtitlesEnabled || CriticalMass.Runtime.Hud.DemoHud.Active) return;   // the sandbox screen has one line, for news
            if (YieldsToBanner(_family[cue], Announcer.OwnsHillNews)) return;
            // review fix round 2 (one message at a time, nothing over the fight): the autopilot captions drop during a fight
            // (the autopilot plate tells it)
            if (CriticalMass.Runtime.Hud.Player.PxFight.Active && _family[cue] == "autopilot") return;
            // mv-6 readability-3 item 5: under the class moves ONE bottom-centre line at a time: while the announcer's banner
            // line is up the caption waits (newest waiting wins, one queued) and shows when the banner is done
            if (BannerHolds())
            {
                if (now - _last[cue] < RepeatGap) return;
                _last[cue] = now;
                _pendCue = cue; _pendPan = pan; _pendRaised = raised;
                return;
            }
            bool up = _until[0] > now && _cue[0] >= 0;
            bool sameFamily = up && _cue[0] != cue && _family[_cue[0]] == _family[cue];
            if (!sameFamily && now - _last[cue] < RepeatGap) return;
            _last[cue] = now;
            if (up && !sameFamily && now - _start[0] < MinShow)
            {
                _pendCue = cue;   // waits its turn; the newest waiting caption wins
                _pendPan = pan;
                _pendRaised = raised;
                return;
            }
            if (sameFamily && _pendCue >= 0 && _family[_pendCue] == _family[cue]) _pendCue = -1;
            Place(cue, pan, now, raised);
        }

        /// <summary>A caption is up, or waits for its turn.</summary>
        public bool Busy(float now) => _pendCue >= 0 || (_cue[0] >= 0 && _until[0] > now);

        public void Clear()
        {
            _pendCue = -1;
            _pendRaised = null;
            for (int k = 0; k < Lines; k++)
            {
                _cue[k] = -1;
                _until[k] = 0f;
                if (_group[k].alpha != 0f) _group[k].alpha = 0f;
            }
            if (_canvas.enabled) _canvas.enabled = false;
        }

        private void Place(int cue, float pan, float now, Action<string> raised)
        {
            const int k = 0;
            string s = _words[cue][pan < -0.25f ? 0 : pan > 0.25f ? 2 : 1];
            HudText.Set(_text[k], s);
            _cue[k] = cue;
            _start[k] = now;
            _until[k] = now + Life;
            raised?.Invoke(s);
        }

        public void Update(float now, bool hidden)
        {
            // polish-3: the banner took the hill news (its line can start a frame after the caption): cut the hill pill at
            // once and drop a waiting hill caption, so the same news never shows twice.
            bool bannerHill = Announcer.OwnsHillNews;
            if (bannerHill)
            {
                if (_pendCue >= 0 && YieldsToBanner(_family[_pendCue], true)) { _pendCue = -1; _pendRaised = null; }
                if (_cue[0] >= 0 && _until[0] > now && YieldsToBanner(_family[_cue[0]], true)) { _until[0] = now; _cue[0] = -1; }
            }
            bool holds = BannerHolds();   // mv-6 readability-3 item 5
            if (holds && _cue[0] >= 0 && _until[0] > now) { _until[0] = now; _cue[0] = -1; }   // cut at once, no ghost under the banner
            if (!holds && _pendCue >= 0 && (_until[0] <= now || now - _start[0] >= MinShow))
            {
                int c = _pendCue;
                _pendCue = -1;
                Place(c, _pendPan, now, _pendRaised);
                _pendRaised = null;
            }
            bool any = false;
            for (int k = 0; k < Lines; k++)
            {
                float a = 0f;
                if (!hidden && now < _until[k])
                {
                    a = AlphaAt(now, _start[k], _until[k]);
                    if (a > 0f) any = true;
                }
                if (_group[k].alpha != a) _group[k].alpha = a;
            }
            if (_canvas.enabled != any) _canvas.enabled = any;
            if (!any) return;
            float s = HudLayout.Scale(Screen.width, Screen.height);
            if (s > 0f && Mathf.Abs(_space.localScale.x - s) > 1e-4f) _space.localScale = new Vector3(s, s, 1f);
        }
    }
}
