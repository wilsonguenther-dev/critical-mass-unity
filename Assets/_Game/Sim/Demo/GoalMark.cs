// Demo tools: where the thing is that a goal of a class names, for the mark that leads to it. Pure sim, so that the player in the tests who
// goes only where the screen points (GoalsDoableTests) follows the very mark the screen shows.
using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Core
{
    /// <summary>The nearest place where an ask can be done now. It keeps to the one it has pointed at, so that on a way round a gap the mark does
    /// not jump between two that are equally far; it lets go when that one has nothing left, or another is clearly nearer.</summary>
    public sealed class GoalMark
    {
        /// <summary>Another place has to be this much nearer to take the mark over.</summary>
        public const double Keep = 0.7;
        /// <summary>How often it looks again, in ticks. A friend moves, so his place is read each time.</summary>
        public const int EveryTicks = 6;

        World _world;
        DemoAsk _ask;
        int _tick = -1, _id = -1;
        double _x, _z;

        /// <summary>False: nothing to point at, or it has a mark of its own (the hill always, the egg for whoever carries something).</summary>
        public bool Look(World w, int me, DemoAsk ask, out double x, out double z)
        {
            x = z = 0;
            if (w == null || me < 0 || me >= w.ActorCount || !Has(ask)) { _id = -1; _tick = -1; return false; }
            if (w != _world || ask != _ask) { _world = w; _ask = ask; _id = -1; _tick = -1; }
            if (_tick < 0 || w.Tick < _tick || w.Tick - _tick >= EveryTicks || ask == DemoAsk.HealAFriend)
            {
                _tick = w.Tick;
                _id = Nearest(w, me, ask, _id, out _x, out _z);
            }
            x = _x;
            z = _z;
            return _id >= 0;
        }

        /// <summary>The asks that have to be looked for. The enemy comes to the hill, and a wall can stand anywhere: there the hill's mark is enough.</summary>
        public static bool Has(DemoAsk ask) => ask == DemoAsk.FeedTheEgg || ask == DemoAsk.OpenTheHillWall || ask == DemoAsk.HealAFriend;

        static int Nearest(World w, int me, DemoAsk ask, int kept, out double x, out double z)
        {
            double best = double.PositiveInfinity, bx = 0, bz = 0;
            int found = -1;
            void See(int id, double px, double pz)
            {
                double dx = px - w.X[me], dz = pz - w.Z[me], d = Math.Sqrt(dx * dx + dz * dz) * (id == kept ? Keep : 1);
                if (d >= best) return;
                best = d;
                found = id;
                bx = px;
                bz = pz;
            }
            switch (ask)
            {
                case DemoAsk.FeedTheEgg:
                    if (w.Actors[me].CarryAmount > 0) break;   // now it is the egg, and that has its mark
                    for (int i = 0; i < w.Nodes.Length; i++)
                        if (w.Nodes[i].Kind == NodeKind.Biomass && w.Nodes[i].Charges > 0) See(i, w.Nodes[i].X, w.Nodes[i].Z);
                    break;
                case DemoAsk.OpenTheHillWall:
                    for (int i = 0; i < w.Map.Cells.Length; i++)
                        if (DemoAsks.HillWall(w, i)) See(i, i % w.Map.Width + 0.5, i / w.Map.Width + 0.5);
                    break;
                case DemoAsk.HealAFriend:
                    for (int i = 0; i < w.ActorCount; i++)
                        if (DemoAsks.HurtFriend(w, me, i)) See(i, w.X[i], w.Z[i]);
                    break;
            }
            x = bx;
            z = bz;
            return found;
        }
    }
}
