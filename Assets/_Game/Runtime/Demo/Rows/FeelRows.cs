using CriticalMass.Runtime.View.Anim;

namespace CriticalMass.Runtime.Demo.Rows
{
    /// <summary>Lane 5's rows on the demo panel (attack timing; Order 500 to 599). How to add one: docs/demo/HOOKS.md.</summary>
    public static class FeelRows
    {
        public static void Register()
        {
            DemoPanelRows.Add(new DemoPanelRow
            {
                Id = "feel.steering", Section = "FEEL", Order = 500,
                Look = DemoRowLook.Aside,
                Note = _ => HitFeelDemo.SteeringHelp ? "Steering help is on" : "Steering help is off",
                Text = _ => HitFeelDemo.SteeringHelp ? "Steering help: ON" : "Steering help: OFF",
                Buttons = new[] { new DemoPanelButton(_ => HitFeelDemo.SteeringHelp ? "Turn off" : "Turn on", _ => HitFeelDemo.SteeringHelp = !HitFeelDemo.SteeringHelp) },
            });
        }
    }
}
