// Demo tools, Foundation lane: the rules of a sandbox match, written on that match's own fresh config. Pure sim, so the
// no-Unity tests run exactly what the game runs.
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Core
{
    /// <summary>What a sandbox match switches on and off. Nothing here touches a default: normal and online matches never call it.</summary>
    public static class DemoRules
    {
        /// <summary>The sandbox clock: a normal match's own length, so somebody wins. A presenter is never cut off: once the demo
        /// board has been opened the match does not end by itself (DemoHooks.FreePlay).</summary>
        public const double MatchSeconds = 480;

        /// <summary>Fighters a side before lane 1's spare slots.</summary>
        public const int FightersPerTeam = 5;

        /// <summary>Wall wood each team starts with. Wood gathering is off, so the usual 4 would run out and never come back.</summary>
        public const double WallWood = 999;

        /// <summary>Players per team the world is built with: the fighters plus the spare slots lane 1 asks for
        /// (RosterDemoConfig.SpareSlotsPerTeam), capped at what the sim allows.</summary>
        public static int TeamSize(GameConfig cfg)
        {
            int n = FightersPerTeam + cfg.Depth.Demo.Roster.SpareSlotsPerTeam;
            return n < 1 ? 1 : n > cfg.TeamSizeMax ? cfg.TeamSizeMax : n;
        }

        /// <summary>Turns cfg (one match's own config) into a sandbox match's rules. Call it last: it also undoes a play build's class moves.</summary>
        public static void ApplySandbox(GameConfig cfg)
        {
            DepthConfig d = cfg.Depth;
            d.Demo.On = true;

            cfg.MatchSeconds = MatchSeconds;
            // HatchSeconds is left at the config's own value: the egg still hatches on the clock.

            // OFF. The hut must stay off: with it on, digging and placing belong to the Builder and the Miner can only dig
            // (Terraform.OwnerClass), and "dig the bridge, put it back" is the Miner's whole demonstration.
            d.Hut.On = false;
            d.HutChoices.Enabled = false;
            d.Stations.Enabled = false;
            d.Pickups.Enabled = false;
            d.Sources.Enabled = false;
            d.Events.Enabled = false;
            d.Comeback.Enabled = false;
            d.KaijuTypes.On = false;
            d.Corruption.On = false;   // the full corruption system; nodes, feeding, instability and the wild Kaiju are base rules and stay
            d.Pings.Enabled = false;
            d.CombatFeel.CancelEnabled = false;
            d.CombatFeel.CritEnabled = false;
            d.Mech.AfkAutopilot = false;   // the sim's idle take-over; the view's is PlayModes.SuppressIdleAutopilot
            MovesConfig.AllOff(d.Moves);
            d.Moves.DemoTntOnDigOnly = true;

            // ON, said out loud so a changed default elsewhere cannot quietly take them away. Falling pillars (Topple) have no
            // switch: they are always on.
            d.CombatFeel.Enabled = true;
            d.PhysicsFeel.Enabled = true;
            d.Seat.On = true;
            d.BotBrain.Enabled = true;
            d.Roles.Enabled = true;
            d.TerrainHeight.Enabled = true;
            d.Dodge.On = true;
            d.Build.On = true;
            d.Build.StartWood = WallWood;

            DemoHooks.LaneRules(cfg);
        }
    }
}
