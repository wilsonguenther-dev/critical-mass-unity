using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// A knot of fighters that can be read from above. It waits for the owners' yes; a yes is one line: <see cref="Default"/> = true.
    /// On: a painted fighter keeps his own colours on hair, hat, shoulders, weapon and pack, which from above are most of him and say what he
    /// is; his team is in his cloth, his glow, the line round him, his ring and his bar, as they are. And from above the player's own fighter
    /// is drawn over those who stand close before him. Off: as it was, team colour laid over everything that faces up. View only.
    /// </summary>
    public static class ClearKnot
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;
        public const string Property = "_OwnNear";

        static bool? _on;
        public static bool On => _on ?? (_on = Default || FilmLooks.Asked(FilmLooks.Knot)).Value;
        /// <summary>Tests and pictures.</summary>
        public static void Set(bool on) => _on = on;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests() => _on = null;

        /// <summary>Team colour over what faces up (ArtMaterials.ForTeam): none on a fighter with a painted picture, which marks his cloth itself.</summary>
        public static float TopTint(bool painted, float asItWas) => On && painted ? 0f : asItWas;

        /// <summary>So much nearer to the lens his depth is laid (u): more than a fighter's height and a raised weapon from above.</summary>
        public const float Nearer = 2.5f;
        /// <summary>Another fighter this close, and until he is this far: beyond it the two do not touch on the screen, so nothing is seen to change.</summary>
        public const double Comes = 2.6, Goes = 3.2;
        /// <summary>Not beside the kaiju (he would be cut out of its body), nor with a wall this close before him.</summary>
        public const double KaijuRoom = 5, WallRoom = 1.8;

        /// <summary>He is drawn over the others now. (downX, downZ) is the way down the screen on the ground, was what it was a frame ago.</summary>
        public static bool Over(World w, int me, double downX, double downZ, bool was)
        {
            if (w == null || me < 0 || me >= w.ActorCount || !w.Actors[me].Alive) return false;
            double x = w.X[me], z = w.Z[me], far = was ? Goes : Comes;
            if (w.Match.Hatched && Near(w.Kaiju.X - x, w.Kaiju.Z - z, KaijuRoom)) return false;
            bool any = false;
            for (int i = 0; i < w.ActorCount && !any; i++)
                any = i != me && w.Actors[i].Alive && !DemoHooks.Benched(w, i) && Near(w.X[i] - x, w.Z[i] - z, far);
            return any && SegmentClear.Clear(w.Map, x, z, x + downX * WallRoom, z + downZ * WallRoom);
        }

        static bool Near(double dx, double dz, double r) => dx * dx + dz * dz <= r * r;
    }
}
