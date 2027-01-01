using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Fog;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// truth.jsonl of a -hands run: what really happened, for a reviewer AFTER the match, never part of an answer to the player. One
    /// JSON object a line, "k" says which kind; tools/hands/README.md lists them. Reads the World, never writes it.
    /// </summary>
    public sealed class HandsTruth : IDisposable
    {
        /// <summary>Samples of everybody a second of play.</summary>
        public const double SamplesPerSecond = 5;

        readonly StreamWriter _out;
        readonly StringBuilder _b = new StringBuilder(8192);
        readonly StringBuilder _frames = new StringBuilder(1024);
        readonly Dictionary<int, (string Why, double From)> _unseen = new Dictionary<int, (string, double)>();
        readonly List<int> _seenAgain = new List<int>();
        SimDriverBehaviour _driver;
        ActorViews _views;
        World _world;
        int _events;
        double _nextSample, _nextLook;
        FlowState _flow = (FlowState)(-1);
        bool? _autopilot;

        public HandsTruth(string file) => _out = new StreamWriter(new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 16), new UTF8Encoding(false));

        public World World => _world;
        public int Tick => _world != null ? _world.Tick : -1;

        // ---------------------------------------------------------------- lines

        static string N(double v, string format = "0.##") =>
            double.IsNaN(v) || double.IsInfinity(v) ? "null" : v.ToString(format, CultureInfo.InvariantCulture);

        /// <summary>A string as JSON. Pure (tests).</summary>
        public static string Quote(string s)
        {
            if (s == null) return "null";
            var b = new StringBuilder(s.Length + 2).Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c == '\n') b.Append("\\n");
                else if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }

        StringBuilder Line(string kind, double t) => _b.Clear().Append("{\"k\":\"").Append(kind).Append("\",\"t\":").Append(N(t, "0.###"));

        void End() => _out.WriteLine(_b.Append('}').ToString());

        /// <summary>A line of plain words: name and JSON value by turns.</summary>
        public void Note(string kind, double t, params string[] pairs)
        {
            Line(kind, t).Append(",\"tick\":").Append(Tick);
            for (int i = 0; i + 1 < pairs.Length; i += 2) _b.Append(",\"").Append(pairs[i]).Append("\":").Append(pairs[i + 1]);
            End();
        }

        public void Flush() => _out.Flush();

        public void Dispose()
        {
            Watch(null);
            _out.Dispose();
        }

        // ---------------------------------------------------------------- every frame

        void Watch(SimDriverBehaviour d)
        {
            if (_driver != null) _driver.Ticked -= OnTick;
            _driver = d;
            _views = d != null ? d.GetComponent<ActorViews>() : null;
            _world = d != null ? d.World : null;
            if (d == null) return;
            d.Ticked += OnTick;
            _events = _world != null ? _world.EventHead : 0;
            _unseen.Clear();
            _autopilot = null;
            Note("world", PlayClock.Now, "backdrop", Backdrop ? "true" : "false", "seed", (d.Request != null ? d.Request.Seed : 0).ToString(CultureInfo.InvariantCulture),
                "fighters", (_world != null ? _world.ActorCount : 0).ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>The world behind the menus, not a match.</summary>
        bool Backdrop => _driver != null && _driver.Request != null && _driver.Request.Backdrop;

        /// <summary>At the end of each frame that was played. ms: how long it took.</summary>
        public void Frame(double t, double ms, bool afterStop)
        {
            if (_frames.Length > 0) _frames.Append(',');
            _frames.Append(afterStop ? "null" : N(ms, "0.#"));   // the frame after a stop has no real length
            if (_driver == null || _driver.World != _world || t >= _nextLook)
            {
                _nextLook = t + 0.5;
                SimDriverBehaviour d = UnityEngine.Object.FindAnyObjectByType<SimDriverBehaviour>();
                if (d != _driver || (d != null && d.World != _world)) Watch(d);
            }
            if (GameFlow.State != _flow)
            {
                _flow = GameFlow.State;
                Note("page", t, "page", Quote(_flow.ToString()));
            }
            if (_driver != null && !Backdrop && _autopilot != _driver.HumanAutopilot)
            {
                _autopilot = _driver.HumanAutopilot;
                Note("autopilot", t, "plays", _autopilot.Value ? "true" : "false");   // the game's own idle rule, or a spectator
            }
            Bodies(t);
            if (t < _nextSample) return;
            _nextSample = t + 1 / SamplesPerSecond;
            Sample(t);
        }

        void OnTick(World w)
        {
            if (w != _world) { _world = w; _events = w.EventHead; }
            if (w.EventHead < _events) _events = 0;   // the world began again
            _events = Math.Max(_events, w.EventHead - World.EventCapacity);
            if (Backdrop) { _events = w.EventHead; return; }
            double t = PlayClock.Now;
            for (; _events < w.EventHead; _events++)
            {
                SimEvent e = w.Events[_events % World.EventCapacity];
                Line("event", t).Append(",\"tick\":").Append(w.Tick).Append(",\"type\":\"").Append(e.Type).Append("\",\"a\":").Append(e.A).Append(",\"b\":").Append(e.B)
                    .Append(",\"x\":").Append(N(e.X)).Append(",\"z\":").Append(N(e.Z)).Append(",\"v\":").Append(N(e.Value));
                if (e.Cause != DamageCause.None) _b.Append(",\"cause\":\"").Append(e.Cause).Append('"');
                if (e.Bio.HasValue) _b.Append(",\"of\":\"").Append(e.Bio.Value).Append('"');
                if (e.Impulse > 0) _b.Append(",\"push\":").Append(N(e.Impulse));
                End();
            }
        }

        // ---------------------------------------------------------------- everybody

        static UnityEngine.Camera Lens => UnityEngine.Camera.main;

        /// <summary>The middle of a fighter's body as it is drawn now, between two ticks.</summary>
        Vector3 Chest(int i)
        {
            double a = _driver.Alpha, x = _world.PrevX[i] + (_world.X[i] - _world.PrevX[i]) * a, z = _world.PrevZ[i] + (_world.Z[i] - _world.PrevZ[i]) * a;
            return SimSpace.ToWorld(x, GroundHeight.Body(_world.Map, x, z) + 0.9, z);
        }

        /// <summary>Where a fighter stands for the free camera; false when there is none.</summary>
        public bool TryPlace(int fighter, out Vector3 chest)
        {
            chest = default;
            if (_world == null || _driver == null || fighter < 0 || fighter >= _world.ActorCount) return false;
            chest = Chest(fighter);
            return true;
        }

        /// <summary>Every frame: who is in the camera's view and has no body there. One line when it begins, one when it ends.</summary>
        void Bodies(double t)
        {
            UnityEngine.Camera cam = Lens;
            if (_world == null || _views == null || Backdrop || cam == null || GameFlow.State != FlowState.Match || Menus.LoadingScreen.IsOpen)
            {
                _unseen.Clear();
                return;
            }
            for (int i = 0; i < _world.ActorCount; i++)
            {
                string why = Unseen(cam, i, out Vector3 chest, out _);
                bool was = _unseen.TryGetValue(i, out (string Why, double From) old);
                if (why != null && (!was || old.Why != why))
                {
                    _unseen[i] = (why, was ? old.From : t);
                    Note("unseen", t, "id", i.ToString(CultureInfo.InvariantCulture), "cls", Quote(_world.Actors[i].Cls.ToString()), "why", Quote(why),
                        "metres", N(Vector3.Distance(cam.transform.position, chest)));
                }
                else if (why == null && was)
                {
                    _unseen.Remove(i);
                    Note("seen", t, "id", i.ToString(CultureInfo.InvariantCulture), "after", N(t - old.From, "0.###"));
                }
            }
        }

        string Unseen(UnityEngine.Camera cam, int i, out Vector3 chest, out int triangles)
        {
            triangles = -1;
            Actor a = _world.Actors[i];
            chest = Chest(i);
            if (!a.Alive || FogOfWar.Hides(i)) return null;
            if (!DrawnBody.InView(cam.WorldToViewportPoint(chest), cam.nearClipPlane, cam.farClipPlane)) return null;
            string why = DrawnBody.Missing(_views.ModelOf(i), chest, out triangles);
            if (why != null && i == LocalSeat.Actor && GroundView.HideSelf) return null;   // first person: the lens is in his head
            return why;
        }

        void Sample(double t)
        {
            Line("sample", t);
            _b.Append(",\"page\":\"").Append(GameFlow.State).Append("\",\"ms\":[").Append(_frames).Append(']');
            _frames.Clear();
            UnityEngine.Camera cam = Lens;
            if (cam != null)
            {
                Vector3 p = cam.transform.position, e = cam.transform.eulerAngles;
                _b.Append(",\"camera\":[").Append(N(p.x)).Append(',').Append(N(p.y)).Append(',').Append(N(-p.z)).Append(',').Append(N(e.y, "0.#")).Append(',').Append(N(e.x, "0.#"))
                    .Append(',').Append(N(cam.fieldOfView, "0.#")).Append(']');
            }
            World w = _world;
            if (w != null && !Backdrop)
            {
                MatchState m = w.Match;
                _b.Append(",\"tick\":").Append(w.Tick).Append(",\"clock\":").Append(N(m.Time)).Append(",\"phase\":\"").Append(m.Phase).Append("\",\"hill\":\"").Append(m.HillState)
                    .Append("\",\"score\":[").Append(N(m.HillSeconds.Azure)).Append(',').Append(N(m.HillSeconds.Crimson)).Append("],\"hatched\":").Append(m.Hatched ? "true" : "false")
                    .Append(",\"winner\":\"").Append(m.Winner).Append('"');
                if (w.Kaiju != null)
                    _b.Append(",\"kaiju\":[\"").Append(w.Kaiju.State).Append("\",").Append(N(w.Kaiju.X)).Append(',').Append(N(w.Kaiju.Z)).Append(',').Append(N(w.Kaiju.Hp, "0.#")).Append(',').Append(N(w.Kaiju.MaxHp, "0.#")).Append(']');
                HumanInputSource hands = HumanInputSource.Latest;
                if (hands != null)
                    _b.Append(",\"me\":{\"id\":").Append(LocalSeat.Actor).Append(",\"aim\":[").Append(N(hands.State.AimX)).Append(',').Append(N(hands.State.AimZ)).Append("],\"by\":\"").Append(hands.Aim.Current)
                        .Append("\",\"paused\":").Append(hands.State.Paused ? "true" : "false").Append('}');
                _b.Append(",\"fighters\":[");
                for (int i = 0; i < w.ActorCount; i++)
                {
                    Actor a = w.Actors[i];
                    Vector3 chest = Chest(i);
                    bool view = cam != null && DrawnBody.InView(cam.WorldToViewportPoint(chest), cam.nearClipPlane, cam.farClipPlane);
                    _b.Append(i > 0 ? ",[" : "[").Append(i).Append(",\"").Append(a.Cls).Append("\",\"").Append(a.Team).Append("\",").Append(N(w.X[i])).Append(',').Append(N(w.Z[i])).Append(',')
                        .Append(N(a.Facing)).Append(',').Append(N(a.Hp, "0.#")).Append(',').Append(N(a.MaxHp, "0.#")).Append(a.Alive ? ",1,\"" : ",0,\"").Append(a.AiState).Append("\",\"")
                        .Append(a.Carry).Append("\",").Append(a.CarryAmount).Append(view ? ",1" : ",0").Append(FogOfWar.Hides(i) ? ",1]" : ",0]");
                }
                _b.Append(']');
            }
            End();
        }
    }
}
