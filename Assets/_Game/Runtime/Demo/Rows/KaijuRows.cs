using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Demo.Rows
{
    /// <summary>Lane 3's rows on the demo panel (corruption, the young kaiju, the hatch; Order 300 to 399). How to add one:
    /// docs/demo/HOOKS.md.</summary>
    public static class KaijuRows
    {
        public static void Register()
        {
            // The worked example in docs/demo/HOOKS.md: a line of text, one button, one command.
            DemoPanelRows.Add(new DemoPanelRow
            {
                Id = "kaiju.hatch",
                Section = "KAIJU EGG",
                Order = 390,
                Text = c => c.World.Match.Hatched ? "It has hatched. Restart to change this." : "The egg is waiting.",
                Buttons = new[]
                {
                    new DemoPanelButton("HATCH NOW", c => c.Send(new DemoCommand(DemoCommandKind.HatchNow)), c => !c.World.Match.Hatched),
                },
            });
        }
    }
}
