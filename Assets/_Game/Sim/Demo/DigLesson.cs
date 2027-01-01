// Demo tools: a Miner was offered "Dig" the whole match, and then had a block on the head, and nothing said what either is good for.
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Core
{
    public enum DigTell { None, Hole, Block }

    /// <summary>When a Miner is told about his tool, once each: what a hole does, at the first bridge he could dig one in, and what the block on his head is for, when he has one.
    /// Who has done it knows it. Only reads the World.</summary>
    public sealed class DigLesson
    {
        public const double ReadSeconds = 6;

        WatchGap _gap;
        int _had = -1;
        bool _dug, _placed, _stands;
        double _hole, _block;

        /// <summary>The next player.</summary>
        public void Forget() { _had = -1; _dug = _placed = _stands = false; _hole = _block = 0; }

        /// <summary>One frame. free: nothing with a better claim wants the line. offered: the prompt says "Dig" now (only to begin: the words do not go and come with his aim).</summary>
        public DigTell Step(World w, int me, bool free, bool offered, double dt)
        {
            if (_gap.Lost(w)) { _had = -1; _stands = false; }
            if (me < 0 || me >= w.ActorCount || w.Terraform == null || w.Actors[me].Cls != ClassId.Miner || !w.Actors[me].Alive) { _had = -1; _stands = false; return DigTell.None; }
            int has = w.Terraform.Carried[me];
            _dug |= _had >= 0 && has > _had;
            _placed |= _had >= 0 && has < _had;
            _had = has;
            if (!free) { _stands = false; return DigTell.None; }
            if (has > 0)
            {
                _stands = false;
                if (_placed || _block >= ReadSeconds) return DigTell.None;
                _block += dt;
                return DigTell.Block;
            }
            if (_dug || _hole >= ReadSeconds || !(_stands || (offered && AtABridge(w, me)))) { _stands = false; return DigTell.None; }
            _stands = true;
            _hole += dt;
            return DigTell.Hole;
        }

        /// <summary>The square he points at is a bridge's, and a dig now would make a hole in it (the proof that a way is left is the prompt's: it is not offered without).</summary>
        public static bool AtABridge(World w, int me)
        {
            InputFrame f = w.Inputs[me];
            if (f == null || Terraform.ModeOf(w, me) != TerraformMode.Dig || !Terraform.TargetCell(w, me, f.AimX, f.AimZ, out int cx, out int cz)) return false;
            return w.Map.Cells[cz * w.Map.Width + cx] == Cell.Bridge && !Terraform.LiftDig(w, cx, cz) && Terraform.VoidRefusalBeforeRoute(w, cx, cz) == 0;
        }
    }
}
