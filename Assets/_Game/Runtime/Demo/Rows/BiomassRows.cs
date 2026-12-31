using CriticalMass.Runtime.Hud;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Demo.Rows
{
    /// <summary>Lane 2's rows on the demo panel (biomass and carry speed; Order 200 to 299). How to add one: docs/demo/HOOKS.md.</summary>
    public static class BiomassRows
    {
        public static void Register()
        {
            DemoPanelRows.Add(new DemoPanelRow
            {
                Id = "biomass.load", Section = "BIOMASS I CARRY", Order = 200,
                Text = c => "Carrying: " + Load(c) + "     Speed now: " + CarryWeightHud.SpeedText(c.World, c.Player),
                Buttons = new[] { Change(-10), Change(-1), Change(1), Change(10), new DemoPanelButton("EMPTY", c => Send(c, DemoCommandKind.SetBiomass, 0), c => Load(c) > 0) },
            });
        }

        static int Load(DemoPanelContext c) => DemoHooks.CarryLoad(c.World, c.Player);

        static DemoPanelButton Change(int by) => new DemoPanelButton(by > 0 ? "+" + by : by.ToString(), c => Send(c, DemoCommandKind.AddBiomass, by),
            c => c.World.Actors[c.Player].Alive && (by > 0 || Load(c) > 0));

        static void Send(DemoPanelContext c, DemoCommandKind kind, int amount) => c.Send(new DemoCommand(kind, amount, actor: c.Player));
    }
}
