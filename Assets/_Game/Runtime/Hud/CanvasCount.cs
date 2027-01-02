using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CriticalMass.Runtime.Game;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// Measurement only: with <c>-canvasCount</c> on the command line, one "[CM.Canvas]" line a second; without it nothing is
    /// hooked and <see cref="Watch"/> returns at once (zero cost).
    /// <para>Watched: "depth" and "mechanics" (the two HUD canvases) always; with -tagLayer also "depth tags", "stun" and
    /// "chevrons" (the canvases that switch adds). Every line says which mode the build is in.</para>
    /// <para>What it counts, per watched HUD canvas: the frames in which at least one active RectTransform that belongs to that
    /// canvas (not to a canvas nested in it) was written. The engine sets Transform.hasChanged when a write
    /// really changes the transform; a place written again as it stands does not (HudArtTests, 6000.3.28f1). The flag is read
    /// and cleared in Canvas.willRenderCanvases, after every LateUpdate and before the canvases are built. In a still second
    /// (the clock held, nobody moving) a canvas with a piece that still moves shows about one changed frame per frame; one
    /// whose pieces stand still shows about zero, also when their places are written again every frame. "(moved N)": the canvas's own transform changed in N
    /// frames (a screen-space canvas follows its camera); a change of a parent marks the pieces too, so a second with a
    /// moved count near its frame count says nothing about the pieces and is not a still second.</para>
    /// <para>The belief under test: the write that sets hasChanged is the same transform change that sends a canvas to
    /// build its batch again. The counter shows the writes; the Canvas.BuildBatch milliseconds show what they cost.</para>
    /// <para>Besides, when this player has them (a development player or the editor; a release player may not record them):
    /// the calls and milliseconds of the engine marker "Canvas.BuildBatch" and the milliseconds of
    /// "PostLateUpdate.PlayerUpdateCanvases", found by name in ProfilerRecorderHandle.GetAvailable (as PerfOverlay does);
    /// "n/a" when the player does not offer them.</para>
    /// <para><c>-canvasStillAt S</c> (with -canvasCount): at match second S the clock is held for <see cref="StillSeconds"/>
    /// (TimeScale 0, as the film shots hold it), so those lines are still seconds; they say STILL. The sim only waits: its
    /// results do not change.</para>
    /// </summary>
    public static class CanvasCount
    {
        public const string Flag = "-canvasCount", StillFlag = "-canvasStillAt";
        public const float StillSeconds = 10f;

        sealed class Watched
        {
            public string Name;
            public Canvas Canvas;
            public readonly List<RectTransform> Own = new List<RectTransform>(256);
            public int Changed, Moved;
        }

        static bool? _on;
        /// <summary>True when the command line asks for the count (read once).</summary>
        public static bool On => _on ??= Has(Environment.GetCommandLineArgs(), Flag);

        static readonly List<Watched> Canvases = new List<Watched>(4);
        static readonly List<RectTransform> Scratch = new List<RectTransform>(512);
        static ProfilerRecorder _batch, _update;
        static bool _hooked, _held, _stillDone;
        static int _frames;
        static float _since, _refresh, _stillLeft;
        static long _batchCalls;
        static double _batchMs, _updateMs, _stillAt = -1, _savedScale;
        static SimDriverBehaviour _driver;

        /// <summary>Counts this canvas's changed frames under a short name (no-op without -canvasCount).</summary>
        public static void Watch(Canvas canvas, string name)
        {
            if (!On || canvas == null) return;
            foreach (Watched w in Canvases) if (w.Canvas == canvas) return;
            Canvases.Add(new Watched { Name = name, Canvas = canvas });
            if (_hooked) return;
            _hooked = true;
            _batch = StartByName("Canvas.BuildBatch");
            _update = StartByName("PostLateUpdate.PlayerUpdateCanvases");
            _stillAt = Number(Environment.GetCommandLineArgs(), StillFlag);
            Canvas.willRenderCanvases += Frame;
            Debug.Log("[CM.Canvas] counting (tagLayer " + (TagLayer.On ? "on" : "off") + "): Canvas.BuildBatch " + (_batch.Valid ? "recorded" : "n/a in this player") +
                      ", PlayerUpdateCanvases " + (_update.Valid ? "recorded" : "n/a in this player") +
                      (_stillAt >= 0 ? ", clock held " + StillSeconds.ToString("0", CultureInfo.InvariantCulture) + " s from match second " +
                                       _stillAt.ToString("0.#", CultureInfo.InvariantCulture) : ""));
        }

        /// <summary>Pure (tests): is the flag on the command line (any case)?</summary>
        public static bool Has(string[] args, string flag)
        {
            if (args == null) return false;
            foreach (string a in args) if (string.Equals(a, flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Pure (tests): the number after the flag, or -1.</summary>
        public static double Number(string[] args, string flag)
        {
            if (args == null) return -1;
            for (int i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase) &&
                    double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v >= 0) return v;
            return -1;
        }

        static ProfilerRecorder StartByName(string name)
        {
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            foreach (ProfilerRecorderHandle h in handles)
            {
                ProfilerRecorderDescription d = ProfilerRecorderHandle.GetDescription(h);
                if (d.Name != name) continue;
                ProfilerRecorder r = ProfilerRecorder.StartNew(d.Category, d.Name, 1);
                if (r.Valid) return r;
                r.Dispose();
            }
            return default;
        }

        /// <summary>The RectTransforms whose nearest canvas is this one (a nested canvas keeps its own).</summary>
        static void Collect(Watched w)
        {
            w.Own.Clear();
            Scratch.Clear();
            w.Canvas.GetComponentsInChildren(true, Scratch);
            foreach (RectTransform rt in Scratch)
                if (rt != null && rt.GetComponentInParent<Canvas>(true) == w.Canvas) w.Own.Add(rt);
            Scratch.Clear();
        }

        static void Frame()
        {
            float dt = Time.unscaledDeltaTime;
            _frames++;
            _since += dt;
            if (_batch.Valid && _batch.Count > 0)
            {
                ProfilerRecorderSample s = _batch.GetSample(0);
                _batchCalls += s.Count;
                _batchMs += s.Value / 1e6;
            }
            if (_update.Valid && _update.Count > 0) _updateMs += _update.GetSample(0).Value / 1e6;
            _refresh -= dt;
            bool collect = _refresh <= 0f;
            if (collect) _refresh = 1f;
            for (int k = Canvases.Count - 1; k >= 0; k--)
            {
                Watched w = Canvases[k];
                if (w.Canvas == null) { Canvases.RemoveAt(k); continue; }
                if (collect) Collect(w);
                bool any = false, moved = false;
                Transform self = w.Canvas.transform;
                foreach (RectTransform rt in w.Own)
                {
                    if (rt == null || !rt.hasChanged) continue;
                    rt.hasChanged = false;
                    if (rt == self) { moved = true; continue; }
                    if (rt.gameObject.activeInHierarchy) any = true;
                }
                if (any) w.Changed++;
                if (moved) w.Moved++;
            }
            Still(dt);
            if (_since < 1f) return;
            var sb = new StringBuilder(160);
            sb.Append("[CM.Canvas] tagLayer ").Append(TagLayer.On ? "on" : "off").Append(", ").Append(_frames).Append(" frames in ").Append(_since.ToString("0.00", CultureInfo.InvariantCulture)).Append(" s");
            if (_held) sb.Append(" STILL");
            sb.Append(": changed frames");
            for (int k = 0; k < Canvases.Count; k++)
            {
                Watched w = Canvases[k];
                sb.Append(' ').Append(w.Name).Append(' ').Append(w.Changed);
                if (w.Moved > 0) sb.Append(" (moved ").Append(w.Moved).Append(')');
                w.Changed = w.Moved = 0;
            }
            sb.Append("; Canvas.BuildBatch ");
            if (_batch.Valid) sb.Append(_batchCalls).Append(" calls ").Append(_batchMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(" ms");
            else sb.Append("n/a");
            sb.Append("; PlayerUpdateCanvases ");
            if (_update.Valid) sb.Append(_updateMs.ToString("0.00", CultureInfo.InvariantCulture)).Append(" ms");
            else sb.Append("n/a");
            Debug.Log(sb.ToString());
            _frames = 0;
            _since = 0f;
            _batchCalls = 0;
            _batchMs = _updateMs = 0;
        }

        /// <summary>-canvasStillAt: hold the clock once, for StillSeconds, from that match second.</summary>
        static void Still(float dt)
        {
            if (_stillAt < 0 || _stillDone) return;
            if (_driver == null) _driver = UnityEngine.Object.FindAnyObjectByType<SimDriverBehaviour>();
            if (_driver == null || _driver.World == null) return;
            if (!_held)
            {
                if (_driver.World.Match.Time < _stillAt) return;
                _held = true;
                _stillLeft = StillSeconds;
                _savedScale = _driver.TimeScale > 0 ? _driver.TimeScale : 1;
                AutoplayArgs.ClockHeld = true;
                _driver.TimeScale = 0;
                Debug.Log("[CM.Canvas] clock held at match second " + _driver.World.Match.Time.ToString("0.0", CultureInfo.InvariantCulture));
                return;
            }
            _stillLeft -= dt;
            if (_stillLeft > 0f) return;
            _driver.TimeScale = _savedScale;
            AutoplayArgs.ClockHeld = false;
            _held = false;
            _stillDone = true;
            Debug.Log("[CM.Canvas] clock released");
        }
    }
}
