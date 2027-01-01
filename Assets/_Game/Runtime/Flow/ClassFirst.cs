using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.Online;
using CriticalMass.Sim.Config;
using UnityEngine;

namespace CriticalMass.Runtime.Flow
{
    /// <summary>
    /// The switch for the class page before the very first match of the demo; it waits for the owners' yes, because PLAY is then two presses the first
    /// time. A yes is one line: <see cref="Default"/> = true. On: the first PLAY opens the page with the six classes, the Warrior chosen, and one press
    /// on it starts the match; every later PLAY goes straight in with the class played last. Back leaves it for the next PLAY. Off: PLAY always goes straight in.
    /// A start by a start line (-sandbox, -autoplay, films) never stops at the page.
    /// </summary>
    public static class ClassFirst
    {
        public const bool Default = false;
        public const string Flag = "-classFirst";
        /// <summary>Set once a class was taken on the page.</summary>
        public const string DoneKey = "cm.demo.classfirst.done";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool? _asked;
        public static bool On => Override ?? (_asked ?? (_asked = FilmLooks.InUse(Default, Flag))).Value;

        /// <summary>Films and tests: this is the first PLAY, or it is not, whatever this Mac has played before; then nothing is written down. Null = what is written down.</summary>
        public static bool? First;

        public static bool Done => CmPrefs.GetInt(DoneKey, 0) != 0;

        /// <summary>Does PLAY stop at the page? Pure.</summary>
        public static bool IsDue(bool on, bool first, bool byItself) => on && first && !byItself;
        public static bool Due => IsDue(On, First ?? !Done, GameFlow.Autoplay);

        /// <summary>The page over the main menu. False when there is no menu to come back to: then PLAY goes straight in.</summary>
        public static bool Show()
        {
            FlowDirector d = FlowDirector.Current;
            if (d == null || d.Loading) return false;
            MatchSetupChoice c = PlayNow.SandboxChoice();
            d.HideFlowScreens();
            ClassSelect.SelectedClass = c.Class;
            ClassSelect.ShowSetup(c.Team, Take, () => d.ShowMenu());
            return true;
        }

        static void Take(ClassId cls)
        {
            Taken(cls);
            PlayNow.GoSandbox();
        }

        /// <summary>He has chosen: the next PLAY starts with this class and without the page, also after the game was closed.</summary>
        public static void Taken(ClassId cls)
        {
            MatchSetupChoice s = SetupPrefs.EnsureLoaded();
            s.Class = cls;
            GameFlow.LastSetup = s;
            if (First.HasValue)
            {
                First = false;
                return;
            }
            CmPrefs.SetInt(SetupPrefs.ClassKey, (int)cls);
            CmPrefs.SetInt(DoneKey, 1);
            CmPrefs.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = First = null;
            _asked = null;
        }
    }
}
