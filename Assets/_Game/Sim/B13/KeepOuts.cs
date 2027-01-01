// Which place keeps a wall, a block or a hole away. The rules themselves are BuilderWalls.CellRefusal and Terraform.VoidRefusalBeforeRoute, and
// they answer with one code for all of these; this says which one it was, in their order, so that the screen can give the true reason. Pure.
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Core
{
    /// <summary>NearTheHill = beside the hill, not on it.</summary>
    public enum KeepOut { None, Base, Egg, Hill, NearTheHill, Bulb, Crystals, Spring }

    public static class KeepOuts
    {
        static bool Near(double x, double z, double px, double pz, double r, bool edge = false)
        {
            double dx = x - px, dz = z - pz, d = dx * dx + dz * dz;
            return d < r * r || (edge && d <= r * r);
        }

        static KeepOut HillAt(World w, double x, double z) => Near(x, z, w.Map.Hill.X, w.Map.Hill.Z, w.Config.Hill.Radius, true) ? KeepOut.Hill : KeepOut.NearTheHill;

        static KeepOut Of(NodeKind k) => k == NodeKind.Corruption ? KeepOut.Crystals : KeepOut.Bulb;

        /// <summary>What keeps a piece off square (cx, cz): the places of BuilderWalls.CellRefusal. block = it is one block, which the upgrade
        /// stations at the bases keep off as well.</summary>
        public static KeepOut ForAPiece(World w, int cx, int cz, double hillKeepOut, bool block)
        {
            double x = cx + 0.5, z = cz + 0.5;
            SourcesConfig s = w.Config.Depth.Sources;
            MapDef map = w.Map;
            for (int k = 0; k < map.Pads.Length; k++) if (Near(x, z, map.Pads[k].X, map.Pads[k].Z, map.Pads[k].R + s.PadKeepOut)) return KeepOut.Base;
            if (Near(x, z, map.Shrine.X, map.Shrine.Z, s.ShrineKeepOut)) return KeepOut.Egg;
            if (Near(x, z, map.Hill.X, map.Hill.Z, hillKeepOut)) return HillAt(w, x, z);
            for (int k = 0; k < w.Nodes.Length; k++) if (Near(x, z, w.Nodes[k].X, w.Nodes[k].Z, s.NodeKeepOut)) return Of(w.Nodes[k].Kind);
            SourceNode[] src = w.Depth != null ? w.Depth.Sources : null;
            for (int k = 0; src != null && k < src.Length; k++) if (src[k] != null && Near(x, z, src[k].X, src[k].Z, s.NodeKeepOut)) return KeepOut.Spring;
            return block && TerrainHeight.InStationZone(w, cx, cz) ? KeepOut.Base : KeepOut.None;
        }

        /// <summary>What keeps a hole off square (cx, cz): the places of Terraform.VoidRefusalBeforeRoute. None: then somebody stands there.</summary>
        public static KeepOut ForAHole(World w, int cx, int cz)
        {
            double x = cx + 0.5, z = cz + 0.5;
            MapDef map = w.Map;
            for (int k = 0; k < 2; k++) if (Near(x, z, map.Pads[k].X, map.Pads[k].Z, Barricades.PadKeepout, true)) return KeepOut.Base;
            if (Near(x, z, map.Hill.X, map.Hill.Z, map.Hill.R)) return HillAt(w, x, z);
            if (Near(x, z, map.Shrine.X, map.Shrine.Z, Barricades.ShrineKeepout, true)) return KeepOut.Egg;
            for (int k = 0; k < w.Nodes.Length; k++) if (Near(x, z, w.Nodes[k].X, w.Nodes[k].Z, Barricades.NodeKeepout)) return Of(w.Nodes[k].Kind);
            return KeepOut.None;
        }

        /// <summary>A bulb or a crystal beside fighter id that gives him nothing when he holds the button, the nearest; or null.</summary>
        public static ResourceNode NodeThatGivesNothing(World w, int id)
        {
            double r = w.Config.Resources.NodeInteractRange + Collide.ActorRadius(w, id) + PlayerSeat.Cfg(w).InteractSlack, best = r * r;
            ResourceNode found = null;
            foreach (ResourceNode n in w.Nodes)
            {
                double dx = n.X - w.X[id], dz = n.Z - w.Z[id], d = dx * dx + dz * dz;
                if (d > best) continue;
                best = d;
                found = n;
            }
            return found;
        }
    }
}
