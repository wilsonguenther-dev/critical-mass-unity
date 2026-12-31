using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Demo.Rows
{
    /// <summary>Lane 3's rows on the demo panel (corruption, the young kaiju, the hatch; Order 300 to 399). How to add one:
    /// docs/demo/HOOKS.md.</summary>
    public static class KaijuRows
    {
        /// <summary>Two kaiju share the island: the big one from the egg and a small one that walks about from the start. Only a
        /// corrupted kaiju is ever called wild; the small one is harmless.</summary>
        public static string YoungOne(DemoPanelContext c) =>
            c.World.Match.Hatched ? "Egg hatched. Young kaiju: no side yet." : "Young kaiju. It has no side yet.";

        public static void Register()
        {
            DemoPanelRows.Add(new DemoPanelRow
            {
                Id = "kaiju.corruption",
                Section = "CORRUPTION",
                Order = 300,
                Text = c => DemoHooks.CorruptionOpen(c.World) ? "At 100 it goes wild and attacks everyone." : "It has hatched. Restart to change this.",
                Buttons = new[]
                {
                    new DemoPanelButton("-10", c => c.Send(new DemoCommand(DemoCommandKind.AddCorruption, amount: -10)),
                        c => DemoHooks.CorruptionOpen(c.World) && DemoHooks.CorruptionNumber(c.World) > 0),
                    // The number itself sits between the two buttons; there is nothing to press on it.
                    new DemoPanelButton(c => DemoHooks.CorruptionNumber(c.World).ToString(), c => { }, c => DemoHooks.CorruptionOpen(c.World))
                        { Reading = true, Colour = CMTokens.Corruption.Color, Weight = 0.65f },
                    new DemoPanelButton("+10", c => c.Send(new DemoCommand(DemoCommandKind.AddCorruption, amount: 10)),
                        c => DemoHooks.CorruptionOpen(c.World) && DemoHooks.CorruptionNumber(c.World) < DemoHooks.CorruptionMax),
                },
            });
            DemoPanelRows.Add(new DemoPanelRow
            {
                Id = "kaiju.young",
                Section = "KAIJU",
                Look = DemoRowLook.Aside,
                Order = 310,
                Text = YoungOne,
                Buttons = new[]
                {
                    new DemoPanelButton(c => JuvenileFollow.On ? "STOP FOLLOWING" : "FOLLOW IT", c => JuvenileFollow.Toggle(), c => JuvenileView.Shown),
                },
            });
            // The worked example in docs/demo/HOOKS.md: a line of text, one button, one command.
            DemoPanelRows.Add(new DemoPanelRow
            {
                Id = "kaiju.hatch",
                Section = "KAIJU",
                Look = DemoRowLook.Aside,
                Under = c => JuvenileView.Shown ? YoungOne(c) : c.World.Match.Hatched ? "It has hatched. Restart to change this." : "The egg is waiting.",
                Order = 390,
                Text = c => c.World.Match.Hatched ? "It has hatched. Restart to change this." : "The egg is waiting.",
                Buttons = new[]
                {
                    new DemoPanelButton("HATCH NOW", c => HatchShot.Press(() => c.Send(new DemoCommand(DemoCommandKind.HatchNow))), c => !c.World.Match.Hatched),
                },
            });
        }
    }
}
