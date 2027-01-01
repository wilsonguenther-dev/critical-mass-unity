using System;
using CriticalMass.Runtime.Camera;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// What a player is sent to is never opened for the view: the pillar he knocks over, and the egg's stand while the
    /// egg is on it (after the hatch the arch may open again, or it would hide the kaiju). They are kept by place, a few circles on the
    /// ground the shaders read only at a pixel that is about to be cut (CMFadeVolumes.hlsl, CMKeptWhole), so the material they share with
    /// the rest of the scenery stays as it is. A player who stands behind one is shown by the see-through shape instead (SeeThrough.cs).
    /// </summary>
    public static class KeepWhole
    {
        public const byte None = 0, Pillar = 1, Hill = 2, EggStand = 3, Stone = 4;
        // Stone: the third-person view's own word for what StoneShape knows; it has no circle here.
        /// <summary>Circles the shaders take.</summary>
        public const int Most = 16;
        /// <summary>Round a pillar's foot (u): the column is 4.4 u tall and leans up to 9 degrees when it is hit.</summary>
        public const float PillarReach = 1.35f;

        static readonly int AtId = Shader.PropertyToID("_CMKeepWhole"), CountId = Shader.PropertyToID("_CMKeepWholeCount");
        static readonly Vector4[] At = new Vector4[Most];
        static SeeThroughCylinder[] _from;
        static MapDef _map;
        static bool _egg;

        /// <summary>Circles in use (tests, pictures).</summary>
        public static int Count { get; private set; }
        public static Vector4 Circle(int i) => At[i];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests() { _from = null; _map = null; Count = 0; }

        /// <summary>What a piece of the dressed world is to the player.</summary>
        public static byte Of(string piece, string cat)
        {
            if (piece == null) return None;
            if (cat == "decor" && piece == DecorationView.ColumnPiece) return Pillar;
            // The hill's tall stones still open: the biggest fight stands behind them, and only the player himself has a see-through shape,
            // so an enemy behind a whole stone could not be seen. (Kind Hill stays for a piece that is low enough.)
            return piece == ClearFloor.Arch ? EggStand : None;
        }

        /// <summary>This column stays whole now.</summary>
        public static bool Holds(in SeeThroughCylinder c, bool eggThere) => c.Keep != None && (c.Keep != EggStand || eggThere);

        /// <summary>Once a frame; works only when the world, the map or the egg changed.</summary>
        public static void Follow(SeeThroughCylinder[] columns, MapDef map, bool eggThere)
        {
            if (map == null || (ReferenceEquals(columns, _from) && ReferenceEquals(map, _map) && eggThere == _egg)) return;
            _from = columns; _map = map; _egg = eggThere;
            Count = Build(columns, map, eggThere, At);
            Shader.SetGlobalVectorArray(AtId, At);
            Shader.SetGlobalFloat(CountId, Count);
        }

        /// <summary>The circles (world x, world z, radius): one a pillar, one a standing stone, one round the hill's ring of stones, one
        /// round the egg's stand.</summary>
        public static int Build(SeeThroughCylinder[] columns, MapDef map, bool eggThere, Vector4[] into)
        {
            Array.Clear(into, 0, into.Length);
            int n = 0;
            DecorationDef[] ds = map.Decorations;
            for (int k = 0; ds != null && k < ds.Length && n < into.Length; k++) into[n++] = Round(ds[k].Cx + 0.5, ds[k].Cz + 0.5, PillarReach);
            double ring = 0, stand = 0;
            for (int i = 0; i < columns.Length; i++)
            {
                SeeThroughCylinder c = columns[i];
                if (c.Keep == Hill && c.Wide) ring = Math.Max(ring, Far(c, map.Hill.X, map.Hill.Z));
                else if (c.Keep == Hill) { if (n < into.Length) into[n++] = Round(c.X, c.Z, c.R + 0.2); }
                else if (c.Keep == EggStand && eggThere) stand = Math.Max(stand, Far(c, map.Shrine.X, map.Shrine.Z));
            }
            if (ring > 0 && n < into.Length) into[n++] = Round(map.Hill.X, map.Hill.Z, ring + 0.2);
            if (stand > 0 && n < into.Length) into[n++] = Round(map.Shrine.X, map.Shrine.Z, stand + 0.2);
            return n;
        }

        static double Far(in SeeThroughCylinder c, double x, double z) => Math.Sqrt((c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z)) + c.R;

        static Vector4 Round(double x, double z, double r)
        {
            Vector3 p = SimSpace.ToWorld(x, 0, z);
            return new Vector4(p.x, p.z, (float)r, 0f);
        }

        /// <summary>Adds the kept columns that may stand between the lens and the player to the see-through test; gives back the new count.</summary>
        public static int Gather(double lx, double lz, double x, double y, double z, SeeThroughCylinder[] into, int n, int most)
        {
            if (_from == null) return n;
            for (int i = 0; i < _from.Length && n < most; i++)
                if (Holds(_from[i], _egg) && SceneryFade.Near(_from[i], lx, lz, x, y, z)) into[n++] = _from[i];
            return n;
        }
    }
}
