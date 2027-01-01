using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// The engine's own numbers in the truth file of a -hands run: once a second what a frame costs and draws ("engine"), every slow
    /// frame with what took the time ("slow"), warnings and errors of the console ("log"), and whatever is drawn with an empty mesh or a
    /// broken material ("bad", looked for while the game stands still). Counters are the engine's for the frame before.
    /// </summary>
    public sealed class HandsMeter : IDisposable
    {
        /// <summary>The game's share of a frame longer than this is a slow frame, ms.</summary>
        public const double SlowMs = 25;
        const int MostBad = 400, MostLogs = 400;

        sealed class Counter
        {
            public string Key;
            public ProfilerRecorder R;
            public double Div, Last, Sum, Worst;
        }

        readonly HandsTruth _truth;
        readonly List<Counter> _all = new List<Counter>();
        readonly Counter _game;
        readonly double[] _slots = new double[(int)FrameCost.Slot.Count], _cost = new double[(int)FrameCost.Slot.Count], _costSum = new double[(int)FrameCost.Slot.Count];
        readonly ConcurrentQueue<(LogType Type, string Text, string Where)> _logs = new ConcurrentQueue<(LogType, string, string)>();
        readonly Dictionary<string, int> _said = new Dictionary<string, int>();
        readonly HashSet<string> _bad = new HashSet<string>();
        readonly StringBuilder _b = new StringBuilder(1024);
        double _next;
        int _frames, _collections;

        public HandsMeter(HandsTruth truth)
        {
            _truth = truth;
            const double Ms = 1e6, Mb = 1 << 20;
            _game = Add("game_ms", "PlayerLoop", "PlayerLoop", Ms);   // without the Editor's own windows
            Add("main_ms", "Render", "CPU Main Thread Frame Time", Ms);
            Add("render_ms", "Render", "CPU Render Thread Frame Time", Ms);
            Add("gpu_ms", "Render", "GPU Frame Time", Ms);
            Add("update_ms", "PlayerLoop", "BehaviourUpdate", Ms);
            Add("late_ms", "PlayerLoop", "LateBehaviourUpdate", Ms);
            Add("physics_ms", "Physics", "Physics.Simulate", Ms);
            Add("draws", "Render", "Draw Calls Count", 1);
            Add("batches", "Render", "Batches Count", 1);
            Add("setpass", "Render", "SetPass Calls Count", 1);
            Add("tris", "Render", "Triangles Count", 1);
            Add("shadow_casters", "Render", "Shadow Casters Count", 1);
            Add("skinned", "Render", "Visible Skinned Meshes Count", 1);
            Add("gc_kb", "Memory", "GC Allocated In Frame", 1024);
            Add("heap_mb", "Memory", "GC Used Memory", Mb);
            Add("memory_mb", "Memory", "Total Used Memory", Mb);
            Add("gfx_mb", "Memory", "Gfx Used Memory", Mb);
            _collections = GC.CollectionCount(0);
            Application.logMessageReceivedThreaded += OnLog;
        }

        Counter Add(string key, string category, string name, double div)
        {
            var c = new Counter { Key = key, Div = div, R = ProfilerRecorder.StartNew(new ProfilerCategory(category), name, 1) };
            _all.Add(c);
            return c;
        }

        public void Dispose()
        {
            Application.logMessageReceivedThreaded -= OnLog;
            foreach (Counter c in _all) c.R.Dispose();
            _all.Clear();
        }

        static string N(double v) => v.ToString(Math.Abs(v) >= 100 ? "0" : "0.##", CultureInfo.InvariantCulture);

        /// <summary>At the end of each played frame. afterStop: the frame before it was a pause, its numbers mean nothing.</summary>
        public void Frame(double t, bool afterStop)
        {
            Logs(t);
            int collections = GC.CollectionCount(0) - _collections;
            _collections += collections;
            if (!afterStop)
            {
                foreach (Counter c in _all)
                {
                    c.Last = c.R.Valid ? c.R.LastValue / c.Div : 0;
                    c.Sum += c.Last;
                    c.Worst = Math.Max(c.Worst, c.Last);
                }
                _frames++;
                if (_game.Last > SlowMs || collections > 0) _truth.Note("slow", t, "ms", Numbers(c => c.Last), "parts", Parts(_cost, 1), "collections", collections.ToString(CultureInfo.InvariantCulture));
            }
            // The game's own sections of this frame: they belong to the counters that are read in the next one.
            for (int i = 0; i < _slots.Length; i++)
            {
                double total = FrameCost.Total((FrameCost.Slot)i);
                _cost[i] = total >= _slots[i] ? total - _slots[i] : total;
                _slots[i] = total;
                _costSum[i] += _cost[i];
            }
            if (t < _next || _frames == 0) return;
            _next = t + 1;
            _truth.Note("engine", t, "frames", _frames.ToString(CultureInfo.InvariantCulture), "mean", Numbers(c => c.Sum / _frames), "worst", Numbers(c => c.Worst), "parts", Parts(_costSum, _frames));
            foreach (Counter c in _all) c.Sum = c.Worst = 0;
            Array.Clear(_costSum, 0, _costSum.Length);
            _frames = 0;
        }

        /// <summary>What the frame just drawn from the free camera cost: the world stands still, so this is drawing only.</summary>
        public void Still(double t, int step)
        {
            foreach (Counter c in _all) c.Last = c.R.Valid ? c.R.LastValue / c.Div : 0;
            _truth.Note("still", t, "step", step.ToString(CultureInfo.InvariantCulture), "numbers", Numbers(c => c.Last));
        }

        string Numbers(Func<Counter, double> of)
        {
            _b.Clear().Append('{');
            foreach (Counter c in _all)
            {
                if (!c.R.Valid) continue;   // this machine or build has no such counter
                if (_b.Length > 1) _b.Append(',');
                _b.Append('"').Append(c.Key).Append("\":").Append(N(of(c)));
            }
            return _b.Append('}').ToString();
        }

        /// <summary>The game's sections that took at least 0.3 ms.</summary>
        string Parts(double[] ms, int frames)
        {
            _b.Clear().Append('{');
            for (int i = 0; i < ms.Length; i++)
            {
                if (ms[i] / frames < 0.3) continue;
                if (_b.Length > 1) _b.Append(',');
                _b.Append('"').Append((FrameCost.Slot)i).Append("\":").Append(N(ms[i] / frames));
            }
            return _b.Append('}').ToString();
        }

        // ---------------------------------------------------------------- the console

        void OnLog(string text, string stack, LogType type)
        {
            if (type == LogType.Log || _logs.Count > MostLogs) return;
            string where = stack ?? "";
            int cut = where.IndexOf('\n');
            _logs.Enqueue((type, text ?? "", cut > 0 ? where.Substring(0, cut) : where));
        }

        void Logs(double t)
        {
            while (_logs.TryDequeue(out (LogType Type, string Text, string Where) l))
            {
                string text = l.Text.Length > 300 ? l.Text.Substring(0, 300) : l.Text;
                _said.TryGetValue(text, out int n);
                if (n == 0 && _said.Count >= MostLogs) continue;
                _said[text] = ++n;
                if (n == 1 || n == 10 || n == 100 || n == 1000)
                    _truth.Note("log", t, "type", HandsTruth.Quote(l.Type.ToString()), "times", n.ToString(CultureInfo.InvariantCulture), "text", HandsTruth.Quote(text), "where", HandsTruth.Quote(l.Where));
            }
        }

        // ---------------------------------------------------------------- what is drawn wrongly

        /// <summary>Every renderer some camera saw in the last frame that has nothing to draw, or a material that cannot be right. Each
        /// is written once, with its place. Things the game draws without a renderer are not found.</summary>
        public void Audit(double t, int step)
        {
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (_bad.Count >= MostBad) return;
                if (!r.enabled || !r.isVisible) continue;
                string why = Wrong(r);
                if (why == null || !_bad.Add(r.name + "|" + why)) continue;
                Vector3 at = r.bounds.center;
                _truth.Note("bad", t, "step", step.ToString(CultureInfo.InvariantCulture), "what", HandsTruth.Quote(PathOf(r.transform)), "why", HandsTruth.Quote(why),
                    "x", N(at.x), "h", N(at.y), "z", N(-at.z));
            }
        }

        /// <summary>Why this renderer cannot look right, or null.</summary>
        public static string Wrong(Renderer r)
        {
            if (r is SkinnedMeshRenderer || r is MeshRenderer)
            {
                Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
                if (mesh == null) return r is MeshRenderer && !r.TryGetComponent(out MeshFilter _) ? null : "no mesh";   // words and the like draw themselves
                if (mesh.vertexCount == 0) return "empty mesh";
            }
            else if (r is ParticleSystemRenderer p && p.renderMode == ParticleSystemRenderMode.None) return null;
            Material[] all = r.sharedMaterials;
            if (all.Length == 0) return "no material";
            foreach (Material m in all)
            {
                if (m == null) return "a missing material";
                if (m.shader == null) return m.name + ": no shader";
                if (m.shader.name == "Hidden/InternalErrorShader") return m.name + ": the error shader (pink)";
                if (!m.shader.isSupported) return m.name + ": a shader that does not run here";
            }
            return null;
        }

        static string PathOf(Transform t)
        {
            string path = t.name;
            for (int i = 0; i < 3 && t.parent != null; i++) { t = t.parent; path = t.name + "/" + path; }
            return path;
        }
    }
}
