using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>What DemoHooks.Breaks does to whole sandbox matches, to read and not to pass. Run with --all WallNumbers; one line per match.
    /// A stand-in plays slot 0 as a person: the bot brain fights for him, and he goes and strikes walls.
    /// He puts up a wall two steps ahead every 8 s. STRIKER: of four, two stay, one he strikes until it falls, one he stacks a block on and
    /// strikes that. BYSTANDER: the same walls and blocks, but he never means to strike them: what breaks, breaks by accident in a fight.
    /// Both against Easy enemies (as the sandbox starts) and Normal ones (an even match). He does the same whether the settings are on or
    /// not, and gives up after 8 s. Computer Builders put up no walls in a sandbox match, so his own are nearly all there are.</summary>
    [TestFixture, Category("Slow")]
    public sealed class WallNumbersTests
    {
        const int Each = 25;

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void WholeMatches(int part)
        {
            string only = Environment.GetEnvironmentVariable("CM_WALL_PART");   // four at a time: one part per process
            if (!string.IsNullOrEmpty(only) && only != part.ToString()) return;
            for (int seed = part * Each + 1; seed <= (part + 1) * Each; seed++)
                foreach (BotDifficulty enemy in new[] { BotDifficulty.Easy, BotDifficulty.Normal })
                    foreach (bool means in new[] { true, false })
                        for (int arm = 0; arm < 4; arm++) Match(seed, enemy, means, (arm & 1) != 0, (arm & 2) != 0);
        }

        sealed class StandIn
        {
            public int Struck, At = -1, GiveUp, NextBuild = 150, Count, Stacks;
            public bool Means;
            bool _stackNext;
            int _stackTick;

            static bool Standing(World w, int cell)
            {
                byte t = w.Map.Cells[cell];
                return t == Cell.LowWall || t == Cell.Barricade || TerrainHeight.Raised(w.Map, cell);
            }

            public void Frame(World w, InputFrame f)
            {
                BotsState st = BotBrain.GetBotsState(w);
                if (w.Actors[0].Alive && w.Tick % 5 == 0) BotFsm.ThinkBot(w, st, 0);
                BotBrain.FillBotInput(w, 0, f);
                st.HumanDrivenTick = -10;   // for the rules he is a person
                Actor a = w.Actors[0];
                if (!a.Alive) { At = -1; return; }
                if (At < 0 && w.Tick >= NextBuild) Put(w);
                if (At < 0) return;
                if (!Standing(w, At) || w.Tick > GiveUp) { At = -1; NextBuild = Math.Max(NextBuild, w.Tick + 60); return; }
                double x = At % w.Map.Width + 0.5, z = At / w.Map.Width + 0.5, dx = x - w.X[0], dz = z - w.Z[0], d = Math.Sqrt(dx * dx + dz * dz);
                f.AimX = JsMath.F32(x); f.AimZ = JsMath.F32(z);
                f.Ability = f.Terraform = f.Jump = f.Dodge = false;
                f.MoveX = d > 1.0 ? dx / d : 0; f.MoveZ = d > 1.0 ? dz / d : 0;
                f.Attack = d < 1.5;
            }

            void Put(World w)
            {
                double fx = Math.Cos(w.Actors[0].Facing), fz = Math.Sin(w.Actors[0].Facing), x = w.X[0] + 2 * fx, z = w.Z[0] + 2 * fz;
                if (_stackNext)
                {
                    if (w.Tick < _stackTick) return;
                    _stackNext = false;
                    int built = BuilderWalls.Build(w, 0, _sx, _sz);
                    NextBuild = w.Tick + 240;
                    if (built > 0) { Stacks++; Strike(w, _sx, _sz); }
                    return;
                }
                int code = BuilderWalls.Build(w, 0, x, z);
                if (code <= 0) { NextBuild = w.Tick + 15; return; }
                NextBuild = w.Tick + 240;
                int k = Count++ % 4;
                if (k == 1) Strike(w, x, z);
                else if (k == 3) { _stackNext = true; _stackTick = w.Tick + 25; NextBuild = w.Tick; _sx = x; _sz = z; }
            }

            double _sx, _sz;

            void Strike(World w, double x, double z) { if (!Means) return; At = (int)Math.Floor(z) * w.Map.Width + (int)Math.Floor(x); GiveUp = w.Tick + 240; Struck++; }
        }

        static void Match(int seed, BotDifficulty enemy, bool means, bool own, bool blocks)
        {
            World w = DemoKit.Sandbox(seed, ClassId.Builder, c => { c.Depth.Demo.Breaks.OwnWalls = own; c.Depth.Demo.Breaks.HitBlocks = blocks; }, enemy);
            TeamId mine = w.Actors[0].Team;
            var he = new StandIn { Means = means };
            InputFrame f = SimInput.EmptyInput(), scratch = SimInput.EmptyInput();
            int head = 0, built = 0, builtThem = 0, broken = 0, brokenThem = 0, ended = 0, hits = 0, knocked = 0, blockHits = 0, blocksDown = 0;
            for (int t = 0; t < 14500 && w.Match.Phase != MatchPhase.Ended; t++)
            {
                he.Frame(w, f);
                MatchTick.Advance(w, f, scratch);
                for (; head < w.EventHead; head++)
                {
                    SimEvent e = w.Events[head % w.Events.Length];
                    if (e.Type == SimEventType.WallBuilt && e.Value > 0) { if (w.Actors[e.A].Team == mine) built++; else builtThem++; }
                    else if (e.Type == SimEventType.BarricadeBroken)
                    {
                        bool us = e.A >= 0 && w.Actors[e.A].Team == mine;
                        if (e.Value != Barricades.BarricadeDestroyed) ended++;
                        else if (us) broken++;
                        else brokenThem++;
                    }
                    else if (e.Type == SimEventType.StructureHit && e.A == 0 && e.B == PlayerReasons.StructureBlock) { blockHits++; if (e.Radius == 0) blocksDown++; }
                    else if (e.Type == SimEventType.StructureHit && e.A == 0 && e.Value > 0) hits++;
                    else if (e.Type == SimEventType.Death && e.A == 0) knocked++;
                }
            }
            bool azure = mine == TeamId.Azure;
            double us2 = azure ? w.Match.HillSeconds.Azure : w.Match.HillSeconds.Crimson, them = azure ? w.Match.HillSeconds.Crimson : w.Match.HillSeconds.Azure;
            Console.WriteLine($"[wall numbers] seed {seed} enemy {enemy} who {(means ? "striker" : "bystander")} own {(own ? 1 : 0)} blocks {(blocks ? 1 : 0)} seconds {w.Tick / 30.0:F1} won {(w.Match.Winner == (azure ? MatchResult.Azure : MatchResult.Crimson) ? 1 : w.Match.Winner == MatchResult.Draw ? 0.5 : 0)} " +
                              $"hill {us2:F1} them {them:F1} built {built} builtthem {builtThem} cellsbroken {broken} cellsbrokenthem {brokenThem} cellsended {ended} hits {hits} " +
                              $"goes {he.Struck} stacks {he.Stacks} blockhits {blockHits} blocksdown {blocksDown} knocked {knocked}");
            Assert.AreEqual(MatchPhase.Ended, w.Match.Phase);
        }
    }
}
