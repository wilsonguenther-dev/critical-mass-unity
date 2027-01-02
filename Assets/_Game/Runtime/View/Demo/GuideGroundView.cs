using System.Collections.Generic;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Online;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View
{
    /// <summary>
    /// The guide in the world: one ring with an arrow over it where the job is, and, while he carries something the egg takes, dots
    /// on the ground from his feet along the way to the egg and a ring where he stands to feed it. Lime is biomass, purple is dark
    /// crystals, cream is everything else, so no mark looks like a team or like his own gold ring. Everything is built at loading; it only
    /// reads the World. The dots and the ring round the hill are part of FirstMinutes; the mark on the thing a line names is always there.
    /// With EggTrail on, the dots to the egg are drawn in every sandbox match too, for biomass until he has fed the egg twice in this
    /// sitting, as solid discs with the prop's ink line, and never over ground a fighter cannot walk on.
    /// </summary>
    [GameOverlay(Order = 62, Scope = OverlayScope.MatchOnly)]
    [DefaultExecutionOrder(57)]
    public sealed class GuideGroundView : MonoBehaviour
    {
        public const int Dots = 8;
        /// <summary>The first dot lies this far from him, and each so much further than the one before: 6 m in all.</summary>
        public const float FirstDot = 1f, DotGap = 0.72f;
        const double Stride = 0.24, LookAgain = 1;

        SimDriverBehaviour _driver;
        Transform _ring, _arrow, _feed;
        Renderer _ringLook, _arrowLook, _feedLook;
        readonly Transform[] _dots = new Transform[Dots];
        readonly Renderer[] _dotLooks = new Renderer[Dots];
        Material _lime, _purple, _cream;
        FlowField _way;
        readonly List<PointXZ> _egg = new List<PointXZ>();
        int _wayVersion = -1;
        float _wayAt;
        bool _trail;          // EggTrail, read once when the match is made
        World _seen;          // ... and the events it has read for his feeds
        int _seenEpoch, _seenHead;

        /// <summary>Is the ring, and is the path, on the ground now (tests, films)?</summary>
        public bool RingShown { get; private set; }
        public bool PathShown { get; private set; }

        /// <summary>The size of the ring and the height of its arrow for a step. Pure.</summary>
        public static float RingSize(GuideStep s) => s == GuideStep.ThrowTnt || s == GuideStep.LandTnt || s == GuideStep.ThrowAgain ? 1.3f : s == GuideStep.Bridge || s == GuideStep.Dig || s == GuideStep.PutBack || s == GuideStep.Wall || s == GuideStep.Stack ? 0.7f : 1.1f;
        public static float ArrowHeight(GuideStep s) => s == GuideStep.Pillar ? 3.4f : s == GuideStep.Friends || s == GuideStep.Heal ? FirstMinutes.ArrowHeight : 2.2f;

        /// <summary>Does what he carries have somewhere to go? Pure.</summary>
        public static bool ShowsTheWay(CarryKind carry, int amount, bool alive, bool hatched, bool wildAlready) =>
            alive && !hatched && !wildAlready && amount > 0 && (carry == CarryKind.Biomass || carry == CarryKind.Corruption);

        void Start()
        {
            _driver = GetComponent<SimDriverBehaviour>();
            World w = _driver != null ? _driver.World : null;
            if (w == null || !DemoHooks.On(w)) { enabled = false; return; }
            _lime = ToonMaterials.Prop(Palette.Biomass, false);
            _purple = ToonMaterials.Prop(Palette.Corruption, false);
            _cream = ToonMaterials.Prop(Palette.Cream, false);
            Transform root = new GameObject("Guide Marks").transform;
            root.SetParent(transform, false);
            Mesh ring = FirstMinutes.RingMesh();
            _ring = Part(root, "Guide Ring", ring, out _ringLook);
            _arrow = Part(root, "Guide Arrow", FirstMinutes.ArrowMesh(), out _arrowLook);
            _feed = Part(root, "Feed Ring", ring, out _feedLook);
            _trail = View.Demo.EggTrail.On;
            Mesh dot = _trail ? View.Demo.EggTrail.DotMesh() : ring;
            for (int i = 0; i < Dots; i++) _dots[i] = Part(root, "Way Dot " + i, dot, out _dotLooks[i]);
            ShrineDef egg = w.Map.Shrine;
            double r = w.Config.KaijuFeed.ShrineInteractRange;
            for (int z = (int)(egg.Z - r); z <= egg.Z + r; z++)
                for (int x = (int)(egg.X - r); x <= egg.X + r; x++)
                {
                    double dx = x + 0.5 - egg.X, dz = z + 0.5 - egg.Z;
                    if (dx * dx + dz * dz <= r * r && MapGrid.IsWalkable(w.Map, x, z)) _egg.Add(new PointXZ(x + 0.5, z + 0.5));
                }
            if (FirstMinutes.On || _trail) FindTheWay(w);
            if (_trail) _driver.Ticked += Counted;
        }

        void OnDestroy()
        {
            if (_trail && _driver != null) _driver.Ticked -= Counted;
        }

        /// <summary>EggTrail: his feeds of the egg, once a tick, into the count of this sitting.</summary>
        void Counted(World w)
        {
            if (w == null) return;
            if (!ReferenceEquals(w, _seen) || w.Epoch != _seenEpoch || w.EventHead < _seenHead)
            {
                _seen = w;
                _seenEpoch = w.Epoch;
                _seenHead = w.EventHead;
                return;
            }
            View.Demo.EggTrail.CountFeeds(View.Demo.EggTrail.FeedsSince(w, LocalSeat.Actor, _seenHead));
            _seenHead = w.EventHead;
        }

        static Transform Part(Transform root, string name, Mesh mesh, out Renderer look)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            look = go.AddComponent<MeshRenderer>();
            look.shadowCastingMode = ShadowCastingMode.Off;
            look.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        void FindTheWay(World w)
        {
            _wayVersion = w.GridVersion;
            _wayAt = Time.unscaledTime;
            _way = FlowField.ComputeFlowField(w.Map, _egg, _way, w.GridVersion);
        }

        void LateUpdate()
        {
            World w = _driver.World;
            int me = LocalSeat.Actor;
            bool live = w != null && me >= 0 && me < w.ActorCount && w.Match.Phase == MatchPhase.Playing && DemoHud.Active;
            Mark(w, live && w.Actors[me].Alive);
            if (FirstMinutes.On) Way(w, me, live);   // the dots to the egg belong to the first minutes; the mark of a goal is always there
            else if (_trail) Way(w, me, live);   // ... or to EggTrail
        }

        void Mark(World w, bool live)
        {
            double x = 0, z = 0;
            bool on = live && DemoGuide.Ground(w, out x, out z);
            RingShown = on;
            Show(_ring, on);
            Show(_arrow, on);
            if (!on) return;
            GuideStep s = DemoGuide.MarkStep;
            Material look = s == GuideStep.Bush || s == GuideStep.Gather ? _lime : _cream;
            if (_ringLook.sharedMaterial != look) { _ringLook.sharedMaterial = look; _arrowLook.sharedMaterial = look; }
            float beat = FeelGate.ReduceMotion ? 0f : Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f);
            Vector3 at = SimSpace.ToWorld(x, GroundHeight.At(w.Map, x, z) + 0.08, z);
            _ring.position = at;
            _ring.localScale = Vector3.one * (RingSize(s) * (1f + 0.06f * beat));
            _arrow.position = at + new Vector3(0f, ArrowHeight(s) + 0.12f * beat, 0f);
        }

        void Way(World w, int me, bool live)
        {
            bool on = live && !w.Match.Hatched && (FirstMinutes.On
                ? ShowsTheWay(w.Actors[me].Carry, w.Actors[me].CarryAmount, w.Actors[me].Alive, w.Match.Hatched, w.Match.BerserkLocked)
                : View.Demo.EggTrail.Shows(_trail, w.Actors[me].Carry, w.Actors[me].CarryAmount, w.Actors[me].Alive, w.Match.Hatched, w.Match.BerserkLocked, View.Demo.EggTrail.FedThisSitting));
            PathShown = on;
            Show(_feed, on);
            if (!on)
            {
                for (int i = 0; i < Dots; i++) Show(_dots[i], false);
                return;
            }
            if (_wayVersion != w.GridVersion && Time.unscaledTime - _wayAt > LookAgain) FindTheWay(w);
            Material look = w.Actors[me].Carry == CarryKind.Biomass ? _lime : _purple;
            if (_feedLook.sharedMaterial != look)
            {
                _feedLook.sharedMaterial = look;
                for (int i = 0; i < Dots; i++) _dotLooks[i].sharedMaterial = look;
            }
            ShrineDef egg = w.Map.Shrine;
            float r = (float)w.Config.KaijuFeed.ShrineInteractRange;
            _feed.position = SimSpace.ToWorld(egg.X, GroundHeight.At(w.Map, egg.X, egg.Z) + 0.08, egg.Z);
            _feed.localScale = Vector3.one * (r / FirstMinutes.RingRadius);
            double x = w.PrevX[me] + (w.X[me] - w.PrevX[me]) * _driver.Alpha, z = w.PrevZ[me] + (w.Z[me] - w.PrevZ[me]) * _driver.Alpha;
            float run = FeelGate.ReduceMotion ? 0f : Mathf.Repeat(Time.unscaledTime * 0.9f, 1f) * DotGap, gone = 0f;
            int dot = 0;
            while (dot < Dots)
            {
                double ex = egg.X - x, ez = egg.Z - z, d = System.Math.Sqrt(ex * ex + ez * ez);
                if (d <= r) break;   // he is there
                if (_way == null || !FlowField.SampleFlowDir(_way, w.Map, x, z, out double dx, out double dz))
                {
                    if (_trail) break;   // EggTrail: no way from here (unreachable, or at the egg): no dot rather than a straight line over a hole or water
                    dx = ex / d; dz = ez / d;
                }
                x += dx * Stride;
                z += dz * Stride;
                if (_trail && !MapGrid.IsWalkable(w.Map, (int)System.Math.Floor(x), (int)System.Math.Floor(z))) break;   // a corner cut into a hole or water
                gone += (float)Stride;
                if (gone < FirstDot + run + dot * DotGap) continue;
                Show(_dots[dot], true);
                _dots[dot].position = SimSpace.ToWorld(x, GroundHeight.At(w.Map, x, z) + 0.07, z);
                _dots[dot].localScale = Vector3.one * DotSize(gone);
                dot++;
            }
            for (; dot < Dots; dot++) Show(_dots[dot], false);
        }

        /// <summary>A dot gets smaller with the distance from his feet, down to nothing at the end of the path. Pure.</summary>
        public static float DotSize(float metres) => 0.24f * Mathf.Clamp01((FirstDot + (Dots + 1) * DotGap - metres) / 3f);

        static void Show(Transform t, bool on)
        {
            if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        }
    }
}
