using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// Whose kaiju it is, at a glance: a ring in its side's colour lies under the hatched one, closed and double for Azure, toothed for
    /// Crimson, so nobody needs the colour. Knocked out, the ring is a clock that fills until it gets up, stars go round its head and the word
    /// over it counts. The young one has none of it. View only; drawn by FxScene.KaijuSide. Waits for the owners' yes:
    /// <see cref="Default"/> = false, a film asks for it with -kaijuSide.
    /// </summary>
    public static class KaijuSide
    {
        public const bool Default = false;

        static bool? _on;
        public static bool On => _on ?? (_on = Default || FilmLooks.Asked(FilmLooks.Side)).Value;
        /// <summary>Tests and pictures.</summary>
        public static void Set(bool on) => _on = on;

        /// <summary>It is on and this is a sandbox match.</summary>
        public static bool In(World w) => On && DemoHooks.On(w);

        // ---------------------------------------------------------------- the knock-out

        static World _seen;
        static double _koIn, _length;

        /// <summary>Each frame, before anything asks: remembers how long the knock-out is that it lies in.</summary>
        public static void See(World w)
        {
            if (!ReferenceEquals(_seen, w)) { _seen = w; _koIn = 0; _length = 0; }
            if (w.Kaiju.KoIn > _koIn) _length = w.Kaiju.KoIn;
            _koIn = w.Kaiju.KoIn;
        }

        /// <summary>The whole length of the knock-out. Without the last-act rule every one is as long as the config says.</summary>
        public static double KoLength(World w)
        {
            if (w.Demo == null || !w.Config.Depth.Demo.LastAct.On) return w.Config.Kaiju.KoSeconds;
            See(w);
            return _length > 0 ? _length : w.Config.Kaiju.KoSeconds;
        }

        /// <summary>How much of it has gone, 0 to 1 (pure).</summary>
        public static float Gone(double koIn, double length) => length > 0 ? Mathf.Clamp01(1f - (float)(koIn / length)) : 1f;

        /// <summary>It stirs: the last seconds before it gets up.</summary>
        public const double Stirs = 3;

        static readonly string[] Back = new string[100];

        /// <summary>The word over one that is down. Each second's words are built once.</summary>
        public static string Word(World w)
        {
            if (DemoHooks.DownToTheEnd(w)) return DemoHudWords.DownToTheEnd;
            return BackIn((int)Math.Ceiling(Flow.MatchSpeed.ToReal(w.Kaiju.KoIn)));
        }

        public static string BackIn(int seconds)
        {
            int i = Mathf.Clamp(seconds, 1, Back.Length - 1);
            return Back[i] ??= DemoHudWords.BackIn + i;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests() { _on = null; _seen = null; _koIn = _length = 0; }
    }
}
