using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Demo
{
    /// <summary>What a row may use: the match on screen and the way to ask it for something. A row reads the World and never writes it.</summary>
    public sealed class DemoPanelContext
    {
        public World World;
        public SimDriverBehaviour Driver;

        /// <summary>The player's fighter id.</summary>
        public int Player => LocalSeat.Actor;

        /// <summary>Queues a command for the next sim tick; false when the match is over or this is not a sandbox match.</summary>
        public bool Send(DemoCommand c) => DemoHooks.Queue(World, c);
    }

    /// <summary>One button on a row.</summary>
    public sealed class DemoPanelButton
    {
        /// <summary>The words on the button, read every time it is drawn (so + can become -).</summary>
        public Func<DemoPanelContext, string> Label;
        public Action<DemoPanelContext> Press;
        /// <summary>Null = always usable.</summary>
        public Func<DemoPanelContext, bool> Enabled;
        /// <summary>What it does again and again while it is held down; the number is how big a step to take, 1 at first (DemoHold).
        /// Null = holding it does nothing more.</summary>
        public Action<DemoPanelContext, int> Hold;
        /// <summary>The choice that is on now: a gold button, or a red enemy tile. Null = never.</summary>
        public Func<DemoPanelContext, bool> On;
        /// <summary>The fighter on a class or enemy tile.</summary>
        public ClassId Class;
        /// <summary>A number to read, not to press: it sits on paper over a line of this colour.</summary>
        public bool Reading;
        public UnityEngine.Color Colour = UnityEngine.Color.white;
        /// <summary>Its share of the line's width beside its neighbours; 0 = an equal share.</summary>
        public float Weight;

        public DemoPanelButton(string label, Action<DemoPanelContext> press, Func<DemoPanelContext, bool> enabled = null)
            : this(_ => label, press, enabled) { }

        public DemoPanelButton(Func<DemoPanelContext, string> label, Action<DemoPanelContext> press, Func<DemoPanelContext, bool> enabled = null)
        {
            Label = label;
            Press = press;
            Enabled = enabled;
        }
    }

    /// <summary>
    /// A button held down: after a short wait it repeats, quickly in its own small steps, then in bigger ones that come slowly
    /// enough to let go on the number you want. + 10 held from nothing passes 100 in 0.9 seconds and 500 in 2.5.
    /// </summary>
    public static class DemoHold
    {
        public const float Wait = 0.3f;
        const float Quick = 0.06f, Steady = 0.2f;
        const int Small = 10, Middle = 28;

        /// <summary>Seconds from repeat n (0 = the first) to the next one.</summary>
        public static float Gap(int n) => n < Small - 1 ? Quick : Steady;

        /// <summary>How many of the button's own steps repeat n takes at once.</summary>
        public static int Size(int n) => n < Small ? 1 : n < Middle ? 5 : 10;

        /// <summary>The change that takes `now` one step on, to a round number of steps once the steps are big.</summary>
        public static int Change(int now, int by, int size)
        {
            int step = Math.Abs(by) * size;
            if (size == 1) return by;
            int over = now % step;
            return by > 0 ? step - over : over > 0 ? -over : -step;
        }
    }

    /// <summary>Which parts of the panel a row uses. A row that says nothing is a line of equal buttons under its heading.</summary>
    public enum DemoRowLook
    {
        /// <summary>A line of buttons under the heading.</summary>
        Line,
        /// <summary>Beside the heading, on its line.</summary>
        Aside,
        /// <summary>A stone tile per button with that class's face, six across.</summary>
        ClassTiles,
        /// <summary>A tile per button with the class's face and + or -, three across.</summary>
        EnemyTiles,
        /// <summary>The one wide button at the very bottom.</summary>
        Footer,
    }

    /// <summary>One row: an optional line of text and any number of buttons. It says what to show and which kind of
    /// part to use (Look), never colours or sizes, so the panel can be restyled without touching a lane's rows.</summary>
    public sealed class DemoPanelRow
    {
        /// <summary>Unique; registering the same id again replaces the row.</summary>
        public string Id;
        /// <summary>The heading it sits under. Rows with the same section are drawn together.</summary>
        public string Section;
        /// <summary>Top to bottom. Lane n uses n * 100 to n * 100 + 99; a section sits where its first row does.</summary>
        public int Order;
        /// <summary>Null = no text.</summary>
        public Func<DemoPanelContext, string> Text;
        public DemoRowLook Look;
        /// <summary>A few words beside the heading (a Line row without them shows Text there).</summary>
        public Func<DemoPanelContext, string> Note;
        /// <summary>A line of words under the row.</summary>
        public Func<DemoPanelContext, string> Under;
        public DemoPanelButton[] Buttons = Array.Empty<DemoPanelButton>();
    }

    /// <summary>The panel's rows. Each lane fills its own Rows/*.cs file; nobody else's file changes when a row is added.</summary>
    public static class DemoPanelRows
    {
        static readonly List<DemoPanelRow> List = new List<DemoPanelRow>();

        /// <summary>Every row, in drawing order.</summary>
        public static IReadOnlyList<DemoPanelRow> All => List;

        /// <summary>Called by the panel once per match.</summary>
        public static void Build()
        {
            List.Clear();
            Rows.RosterRows.Register();
            Rows.BiomassRows.Register();
            Rows.KaijuRows.Register();
            Rows.MatchRows.Register();
            Rows.FeelRows.Register();
        }

        public static void Add(DemoPanelRow row)
        {
            if (row == null || string.IsNullOrEmpty(row.Id)) throw new ArgumentException("a demo panel row needs an id");
            List.RemoveAll(r => r.Id == row.Id);
            int at = List.Count;
            while (at > 0 && List[at - 1].Order > row.Order) at--;
            List.Insert(at, row);
        }
    }
}
