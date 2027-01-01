// Demo tools, Foundation lane: the only way a button reaches the sim.
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Core
{
    /// <summary>
    /// What a demo button asks for. The number's hundreds name the lane that applies it (DemoHooks.Apply), so a lane can ask
    /// for a new kind in its own hundred without moving another's. Values are part of the match fingerprint: never renumber.
    /// </summary>
    public enum DemoCommandKind
    {
        None = 0,

        // 1 to 99: Foundation (DemoHooks.cs)
        /// <summary>Hatch the egg on the next tick through the natural hatch path. Nothing after the hatch.</summary>
        HatchNow = 1,
        /// <summary>The demo board was opened: from now on this match does not end by itself (DemoHooks.FreePlay).</summary>
        BoardOpened = 2,
        /// <summary>A player's blows also break his own side's walls: Amount 1 = on, 0 = off.</summary>
        SetOwnWalls = 3,
        /// <summary>A player's blows take raised blocks down: Amount 1 = on, 0 = off.</summary>
        SetHitBlocks = 4,
        /// <summary>An enemy within reach at the press cannot simply walk out of a swing: Amount 1 = on, 0 = off.</summary>
        SetSwingsLand = 5,

        // 100s: lane 1, DemoHooks.Roster.cs
        /// <summary>Actor becomes Class.</summary>
        SwitchClass = 100,
        /// <summary>Bring in the spare enemy of Class. Amount DemoHooks.StandStill = it waits for ReleaseEnemies.</summary>
        SpawnEnemy = 101,
        /// <summary>Take the spare enemy of Class away.</summary>
        RemoveEnemy = 102,
        /// <summary>The same for all six, Amount too.</summary>
        SpawnAllEnemies = 103,
        RemoveAllEnemies = 104,
        /// <summary>Clear the match's own bots, so a presenter has an empty field.</summary>
        ClearOtherBots = 105,
        /// <summary>Amount 1 = freeze, 0 = unfreeze.</summary>
        FreezeBots = 106,
        /// <summary>Full health for the player and every spawned enemy.</summary>
        RefillHealth = 107,
        /// <summary>The enemies brought in to stand still start moving, RosterDemoConfig.ReleaseSeconds from now.</summary>
        ReleaseEnemies = 108,

        // 200s: lane 2, DemoHooks.Biomass.cs
        /// <summary>Actor's load changes by Amount (may be negative).</summary>
        AddBiomass = 200,
        /// <summary>Actor's load becomes Amount.</summary>
        SetBiomass = 201,
        /// <summary>Actor throws Amount units toward the ground point (X, Z); Amount 0 = everything.</summary>
        ThrowBiomass = 202,

        // 300s: lane 3, DemoHooks.Juvenile.cs
        /// <summary>The corruption number (Match.Instability) becomes Amount, 0 to 100.</summary>
        SetCorruption = 300,
        /// <summary>The corruption number changes by Amount.</summary>
        AddCorruption = 301,

        // 500s: lane 5, DemoHooks.Feel.cs (none yet)
    }

    /// <summary>One button press. Plain data: the same seed, inputs and commands always give the same match.</summary>
    public struct DemoCommand
    {
        public DemoCommandKind Kind;
        /// <summary>The fighter it acts on (0 = the player).</summary>
        public int Actor;
        public ClassId Class;
        public int Amount;
        /// <summary>A ground point, for commands that aim.</summary>
        public double X, Z;

        public DemoCommand(DemoCommandKind kind, int amount = 0, ClassId cls = ClassId.Warrior, int actor = 0, double x = 0, double z = 0)
        {
            Kind = kind;
            Actor = actor;
            Class = cls;
            Amount = amount;
            X = x;
            Z = z;
        }
    }
}
