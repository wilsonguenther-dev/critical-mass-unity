using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Demo.Rows
{
    /// <summary>Lane 4's rows on the demo panel (restart; Order 400 to 499). How to add one: docs/demo/HOOKS.md.</summary>
    public static class MatchRows
    {
        public static void Register()
        {
            BreakLines();
            // One press, no question: the same restart as the pause menu's. The class stays; everything else on this panel
            // goes back to how it started, because the new match is a new world.
            DemoPanelRows.Add(new DemoPanelRow
            {
                Id = "match.restart",
                Section = "MATCH",
                Order = 490,
                Look = DemoRowLook.Footer,
                Buttons = new[] { new DemoPanelButton(PauseMenu.DemoRestart, Restart) },
            });
        }

        /// <summary>Comparing what a blow can take down (BreakRules): a line for each setting, there only when the game was started without one; and SWINGS, only when it was started with it (SwingRules).</summary>
        static void BreakLines()
        {
            if (SwingRules.On) Line("swings.land", "SWINGS", 482, DemoCommandKind.SetSwingsLand, w => DemoHooks.Cfg(w).Swings.SwingsLand, "AS BEFORE", "LAND");
            if (!BreakRules.Offered) return;
            Line("walls.own", "OWN WALLS", 480, DemoCommandKind.SetOwnWalls, w => DemoHooks.Cfg(w).Breaks.OwnWalls);
            Line("walls.blocks", "BLOCKS", 481, DemoCommandKind.SetHitBlocks, w => DemoHooks.Cfg(w).Breaks.HitBlocks);
        }

        static void Line(string id, string heading, int order, DemoCommandKind kind, System.Func<World, bool> on, string no = "STAND", string yes = "CAN BE BROKEN") => DemoPanelRows.Add(new DemoPanelRow
        {
            Id = id,
            Section = heading,
            Order = order,
            Look = DemoRowLook.Aside,
            Buttons = new[]
            {
                new DemoPanelButton(no, c => c.Send(new DemoCommand(kind, 0)), c => on(c.World)) { On = c => !on(c.World) },
                new DemoPanelButton(yes, c => c.Send(new DemoCommand(kind, 1)), c => !on(c.World)) { On = c => on(c.World) },
            },
        });

        static void Restart(DemoPanelContext c)
        {
            PauseMenu menu = c.Driver != null ? c.Driver.GetComponent<PauseMenu>() : null;
            if (menu != null) menu.RestartMatch();
        }
    }
}
