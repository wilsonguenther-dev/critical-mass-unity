using System;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// Whether the machine runs on its battery. On a Mac the question goes to a system service that can take its time to
    /// answer, and it was asked on the game's own thread twice a second: now a thread of its own asks every few seconds and
    /// the game reads the last answer. Elsewhere, and if the Mac's call is missing, the engine is asked, rarely.
    /// </summary>
    public static class PowerWatch
    {
        public const int EverySeconds = 5;

        static volatile bool _onBattery, _known, _stop, _engine = true;
        static Thread _thread;
        static double _askAt;

        public static bool OnBattery => _onBattery;
        /// <summary>For the heartbeat file.</summary>
        public static string Text => !_known ? "Unknown" : _onBattery ? "Discharging" : "OnPower";

        /// <summary>The Mac's answer: seconds left on battery, -1 while it works that out, -2 on mains power (pure; tests).</summary>
        public static bool FromEstimate(double seconds) => seconds > -1.5;

        /// <summary>Main thread, any time: starts the watch once; asks the engine itself only where there is no thread.</summary>
        public static void Tick(double now)
        {
            if (_thread == null && Application.platform == RuntimePlatform.OSXPlayer)
            {
                _stop = _engine = false;
                _thread = new Thread(Watch) { IsBackground = true, Name = "CM power" };
                _thread.Start();
            }
            if (!_engine || now < _askAt) return;
            _askAt = now + EverySeconds;
            _onBattery = SystemInfo.batteryStatus == BatteryStatus.Discharging;
            _known = true;
        }

        public static void Stop() => _stop = true;

        static void Watch()
        {
            while (!_stop)
            {
                try
                {
                    _onBattery = FromEstimate(IOPSGetTimeRemainingEstimate());
                    _known = true;
                }
                catch (Exception)
                {
                    _engine = true;   // no such call here: the engine is asked instead
                    return;
                }
                for (int i = 0; i < EverySeconds * 4 && !_stop; i++) Thread.Sleep(250);
            }
        }

        [DllImport("/System/Library/Frameworks/IOKit.framework/IOKit")]
        static extern double IOPSGetTimeRemainingEstimate();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            _stop = true;
            _thread = null;
            _engine = true;
            _onBattery = _known = false;
            _askAt = 0;
        }
    }
}
