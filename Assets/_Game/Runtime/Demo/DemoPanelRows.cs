using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Game;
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

        public DemoPanelButton(string label, Action<DemoPanelContext> press, Func<DemoPanelContext, bool> enabled = null)
            : this(_ => label, press, enabled) { }

        public DemoPanelButton(Func<DemoPanelContext, string> label, Action<DemoPanelContext> press, Func<DemoPanelContext, bool> enabled = null)
        {
            Label = label;
            Press = press;
            Enabled = enabled;
        }
    }

    /// <summary>One row: an optional line of text and any number of buttons. It says what to show, never how it looks, so the
    /// panel can be restyled without touching a lane's rows.</summary>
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
