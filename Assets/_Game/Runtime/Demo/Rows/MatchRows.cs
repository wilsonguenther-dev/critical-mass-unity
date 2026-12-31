using CriticalMass.Runtime.Menu;

namespace CriticalMass.Runtime.Demo.Rows
{
    /// <summary>Lane 4's rows on the demo panel (restart; Order 400 to 499). How to add one: docs/demo/HOOKS.md.</summary>
    public static class MatchRows
    {
        public static void Register()
        {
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

        static void Restart(DemoPanelContext c)
        {
            PauseMenu menu = c.Driver != null ? c.Driver.GetComponent<PauseMenu>() : null;
            if (menu != null) menu.RestartMatch();
        }
    }
}
