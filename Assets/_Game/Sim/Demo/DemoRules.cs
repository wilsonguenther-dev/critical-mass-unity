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

        /// <summary>Health of a short wall's cell: 57, a normal match's is 60. A played Miner's blow is exactly 57, so his pick, the tool for
        /// walls, again breaks one in one blow, where every other class needs two. Nobody else's count changes.</summary>
        public const double ShortWallHp = 57;

        /// <summary>THE walking pace of a sandbox match: every fighter of both teams, played or computer, walks this many times his normal
        /// speed (1 = as a normal match). Change it here and nowhere else; everything that has to go with it reads it.</summary>
        public const double WalkPace = 1.15;

        /// <summary>The hatched adult's walking pace in a sandbox match, times its normal speed (1 = as a normal match; WalkPace here would
        /// give back the chase of before everybody walked faster). Its claw and slam keep their timing. The young one is not touched:
        /// JuvenileDemoConfig.MoveSpeed.</summary>
        public const double KaijuPace = 1.15;

        /// <summary>What DemoConfig.HillOpensAfter is when the game is started with -hillOpens: the straight walk from the start to the
        /// hill takes 9 to 11 seconds, so this leaves a newcomer some seconds to look around first.</summary>
        public const double HillOpensAfter = 15;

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
            d.Build.ShortHp = ShortWallHp;
            d.Demo.Breaks.OwnWalls = true;    // a player's blows break his own side's walls too, at half damage
            d.Demo.Breaks.HitBlocks = true;   // and take raised blocks down
            d.Demo.Breaks.TouchFaces = true;  // anybody's swing counts on the nearest wall where it touches it, not only at its middle
            d.Demo.Slide.Players = true;      // a player slides along walls and round corners instead of running on the spot
            d.Demo.KaijuSense.On = true;      // the computer fighters keep the hill when the other side has the kaiju
            d.Demo.Slide.JumpStones = true; // a jump goes over the stones round the nest

            DemoHooks.LaneRules(cfg);
            Walk(cfg);
        }

        /// <summary>The pace goes onto the class speeds themselves, so whatever is a share of them keeps its share: the load, the shield walk,
        /// the walk during a swing, the end of a dodge, getting going and stopping (the same fraction of a second), and what the
        /// computer players reckon with. Left alone, because the reach of weapons and slams did not grow: how far a dodge, a
        /// knock and a throw go. The adult kaiju has its own number, KaijuPace; the young one keeps its speed.</summary>
        static void Walk(GameConfig cfg)
        {
            foreach (ClassConfig row in cfg.Classes) row.MoveSpeed *= WalkPace;
            foreach (ClassConfig row in cfg.Depth.CombatFeel.Classes) row.MoveSpeed *= WalkPace;
            // A jump flies at the walking speed: less time in the air, so nobody leaps a gap he could not leap before.
            cfg.Jump.AirTicks = Durations.Shorter30(cfg.Jump.AirTicks, WalkPace);
            cfg.Kaiju.MoveSpeed *= KaijuPace;
            cfg.Depth.PhysicsFeel.KaijuNetSpeedMax *= KaijuPace;   // the most it moves in a tick when it gives way to a pinned fighter
        }
    }
}
