using CriticalMass.Runtime.Demo;
using CriticalMass.Sim.Core;
using UnityEditor;
using UnityEngine;

namespace CriticalMass.Editor
{
    /// <summary>Ticks SWINGS LAND (SwingRules) for sandbox matches played in the Editor; a match that is running takes it at once.</summary>
    public static class SwingsLandMenu
    {
        private const string Item = "Critical Mass/Demo/Swings land";

        [MenuItem(Item)]
        private static void Toggle()
        {
            bool on = CriticalMass.Runtime.CmPrefs.GetInt(SwingRules.PrefKey, 0) != 1;
            CriticalMass.Runtime.CmPrefs.SetInt(SwingRules.PrefKey, on ? 1 : 0);
            CriticalMass.Runtime.CmPrefs.Save();
            SwingRules.Set(null);
            if (Application.isPlaying)
            {
                var driver = Object.FindAnyObjectByType<CriticalMass.Runtime.Game.SimDriverBehaviour>();
                if (driver != null && DemoHooks.On(driver.World)) DemoHooks.Queue(driver.World, new DemoCommand(DemoCommandKind.SetSwingsLand, on ? 1 : 0));
            }
            Debug.Log("[Demo] Swings land: " + (on ? "ON" : "OFF"));
        }

        [MenuItem(Item, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(Item, CriticalMass.Runtime.CmPrefs.GetInt(SwingRules.PrefKey, 0) == 1);
            return true;
        }
    }
}
