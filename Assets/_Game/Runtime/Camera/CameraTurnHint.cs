using System;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using UnityEngine;

namespace CriticalMass.Runtime.Camera
{
    /// <summary>
    /// How to turn the camera, on the prompt line, for whoever plays in third person for the first time: for the device in his hand,
    /// until he has turned it once (LearnDeg degrees in all). Remembered between launches, but in the demo only
    /// until somebody goes back to the title: the next player has not turned it yet.
    /// </summary>
    public static class CameraTurnHint
    {
        public const string PrefKey = "cm.hint.turnCamera";
        public const double LearnDeg = 30;
        /// <summary>For this long into a match it goes before the words about the ground; after that it takes the line when it is free.</summary>
        public const double FirstSeconds = 30;
        /// <summary>It has been read after so many seconds on the screen: who leaves the camera alone is not told again until the next player.</summary>
        public const double ShowSeconds = 8;
        /// <summary>After the stick's picture, by itself, and before the pictures of the two keys.</summary>
        public const string WithStick = "looks around", WithMouse = "Move the mouse to look around", WithKeys = "Look around with";

        static bool _read, _done;
        static double _turned, _shown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Forget()
        {
            _read = _done = false;
            _turned = _shown = 0;
        }

        public static bool Done
        {
            get
            {
                if (!_read) { _read = true; _done = !Demo.DemoBuild.On && CmPrefs.GetInt(PrefKey, 0) != 0; }   // the demo is handed from one person to the next
                return _done;
            }
        }

        /// <summary>There is still something to say: he has not turned the camera, and the words were not there long enough to be read.</summary>
        public static bool Fresh => _shown < ShowSeconds && !Done;

        /// <summary>He plays in third person and has not turned the camera yet.</summary>
        public static bool Due => GroundView.ActiveView == CameraView.ThirdPerson && Fresh;

        /// <summary>The words stood on the screen for this long more.</summary>
        public static void Showed(double seconds) { if (seconds > 0) _shown += seconds; }

        /// <summary>His hand turned the camera by so many degrees.</summary>
        public static void Note(double degrees)
        {
            if (Done) return;
            _turned += Math.Abs(degrees);
            if (_turned < LearnDeg) return;
            _done = true;
            CmPrefs.SetInt(PrefKey, 1);
            CmPrefs.Save();
        }

        /// <summary>The words for a device (pure; tests). keysFree: the two keys are not given to something else.</summary>
        public static string Words(ControlDevice device, bool keyboardOnly, bool keysFree) =>
            device == ControlDevice.Gamepad ? WithStick : keyboardOnly && keysFree ? WithKeys : WithMouse;
    }
}
