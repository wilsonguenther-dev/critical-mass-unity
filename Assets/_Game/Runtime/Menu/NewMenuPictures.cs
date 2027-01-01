using System.Collections.Generic;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Moments;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Menu
{
    /// <summary>
    /// The new pictures of the fighters, the kaiju and the egg, painted from the models the game plays with. They wait for the
    /// owners' yes. A yes is one line: <see cref="Default"/> = true.
    /// <para>Each one has the name of the picture it stands for and lies in a folder "New" beside it (UI/Menu/New,
    /// UI/Icons/New, UI/BigMoments/New), so it is imported by the same rules. A picture is loaded when it is first shown, and
    /// only from one of the two places: the other set is never in memory.</para>
    /// <para>The egg's pictures wait for a yes of their own: they are new when the egg on the shrine is (NewKaijuEgg), whatever this
    /// switch says. So is the frightened baby's (KaijuLook.FrightenedBaby).
    /// The purple egg goes with the new egg (NewKaijuEgg.Purple), the kaiju and baby with lime crystals with KaijuLook.LimeWhenNobodys. They stand for
    /// no picture of today, so they lie beside them and not in "New".</para>
    /// </summary>
    public static class NewMenuPictures
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;

        public const string Sub = "New/";

        static bool _on = Default;

        /// <summary>The new set is in use. Changed only by tests and in the Editor, before a screen is built.</summary>
        public static bool On
        {
            get => _on;
            set
            {
                if (_on == value) return;
                _on = value;
                Forget();
            }
        }

        /// <summary>Another set is in use: what was loaded is looked up again.</summary>
        internal static void Forget()
        {
            UiIcons.Forget();
            WoodSprites.Forget();
            PictureSlot.Forget();
            MomentArt.Forget();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => On = Default;

        static readonly HashSet<string> Menu = new HashSet<string>(), Icons = new HashSet<string>(), Moments = new HashSet<string>();
        static readonly HashSet<string> Egg = new HashSet<string> { UiIcons.Egg, UiIcons.EggCracking, UiIcons.MapEgg, "portrait-kaiju-egg" };

        /// <summary>The new picture of this name is in use (an icon without its size): the egg's with the new egg, the others with the new set.</summary>
        public static bool Uses(string name) => Egg.Contains(name) ? NewKaijuEgg.On : _on;

        static NewMenuPictures()
        {
            foreach (string c in UiIcons.Classes)
            {
                foreach (string kind in new[] { "bold-figure-", "portrait-", "card-", "head-", "face-" }) Menu.Add(kind + c);
                foreach (string t in UiIcons.Teams)
                {
                    Menu.Add("portrait-" + c + "-" + t);
                    Icons.Add("portrait-" + c + "-" + t);
                    Moments.Add("bm-portrait-" + c + "-" + t);
                }
                Menu.Add("bold-figure-" + c + "-crimson");
            }
            foreach (string kind in new[] { "card", "head", "face" }) Menu.Add(kind + "-miner-crimson");   // red crystals (WoodSprites.For)
            foreach (string k in new[] { "azure", "crimson", "wild", "none", "egg" }) Menu.Add("portrait-kaiju-" + k);
            foreach (string k in UiIcons.Adult) Icons.Add(k);
            foreach (string k in new[] { UiIcons.Egg, UiIcons.EggCracking, UiIcons.MapEgg, UiIcons.Hatchling }) Icons.Add(k);
            foreach (string k in new[] { "neutral", "azure", "crimson", "berserk" }) Moments.Add("bm-kaiju-" + k);
        }

        /// <summary>The names the new set has in a folder of Resources (icons without their size).</summary>
        public static IReadOnlyCollection<string> In(string folder) =>
            folder == WoodSprites.Folder ? Menu : folder == UiIcons.Folder ? Icons : folder == MomentArt.Folder ? Moments : (IReadOnlyCollection<string>)new string[0];

        /// <summary>Where a picture is loaded from: its old place, or the new set's when that is in use and has it.</summary>
        public static string Path(string folder, string file)
        {
            if (file == null || !(_on || NewKaijuEgg.On)) return folder + file;
            int at = file.IndexOf('@');
            string name = at < 0 ? file : file.Substring(0, at);
            HashSet<string> set = folder == WoodSprites.Folder ? Menu : folder == UiIcons.Folder ? Icons : folder == MomentArt.Folder ? Moments : null;
            return set != null && set.Contains(name) && Uses(name) ? folder + Sub + file : folder + file;
        }

        /// <summary>The icon of a grown kaiju that is on no side: the new set has a calm grown one, where the old shows the hatchling.</summary>
        public static string NoSide => _on ? UiIcons.Adult[0] : UiIcons.Hatchling;

        /// <summary>The small picture of a kaiju moment: the new set shows the kaiju as it is, so a wild one never smiles.
        /// The frightened baby goes first when it has its yes.</summary>
        public static string Moment(KaijuState k) => !_on || k == KaijuState.Egg || Frightened(k) ? UiIcons.HatchlingFor(k) : PictureSlot.KaijuIcon(k);

        static bool Frightened(KaijuState k) => k == KaijuState.Berserk && KaijuLook.Fear;

        /// <summary>The kaiju on the results page: the friendly face, but in the new set a wild one looks wild.</summary>
        public static string Result(KaijuState k) => _on && k == KaijuState.Berserk && !Frightened(k) ? PictureSlot.ForKaiju(k) : BoldLook.HatchlingFor(k);
    }
}
