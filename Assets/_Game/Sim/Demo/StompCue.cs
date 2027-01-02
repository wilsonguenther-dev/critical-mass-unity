// Demo tools: when does "jump now" save somebody from the kaiju's stomp? Only reads the World, so it is in no fingerprint and the no-Unity tests can play it.
using System;

namespace CriticalMass.Sim.Core
{
    public enum StompCall { None, GetReady, JumpNow }

    /// <summary>
    /// The words for one fighter inside the ring of a stomp. They came when the stomp began, and a jump is shorter than that: who obeyed at once was down again when it
    /// landed. So first he is told to get ready, and to jump only when a jump that he begins after a person's reaction is still in the air at the blow. Everything is
    /// taken from the match itself: the ticks until the blow, the flight that a jump would have from here (Jump.PlanJump) and the pace.
    /// </summary>
    public sealed class StompCue
    {
        /// <summary>A person presses so long after the words come, in real seconds.</summary>
        public const double Quick = 0.1, Slow = 0.4;

        /// <summary>The stomp that "jump now" was said for: the match, the fighter and the tick in which it lands. Nobody asks between two stomps, so nothing may have to be cleared.</summary>
        World _w;
        int _id = -1, _lands = -1, _seen;
        bool _said;

        /// <summary>One look, as often as wanted. Ask only for somebody whom this stomp can hit.</summary>
        public StompCall Step(World w, int id)
        {
            int blow = TicksToBlow(w);
            Actor a = w.Actors[id];
            if (blow <= 0 || !a.Alive) { _lands = -1; return StompCall.None; }
            if (w != _w || id != _id || w.Tick + blow != _lands || w.Tick < _seen) { _w = w; _id = id; _lands = w.Tick + blow; _said = false; }
            _seen = w.Tick;
            if (a.AirLen - a.AirTick > blow) return StompCall.None;   // he has jumped, and is still up when it lands
            if (a.AirLen > 0 || a.StandUp > 0 || a.HitStunTicks > 0 || Dodge.Active(w, id)) return StompCall.GetReady;
            int air = Flight(w, id);
            if (air <= 0) return StompCall.GetReady;
            return (_said |= InTime(blow, air, w.Config.SimHz * w.Dur.Pace)) ? StompCall.JumpNow : StompCall.GetReady;
        }

        /// <summary>How many ticks from now the stomp lands; 0 = there is none.</summary>
        public static int TicksToBlow(World w)
        {
            Kaiju k = w.Kaiju;
            if (k == null || k.State == KaijuState.Egg || !(k.TelegraphIn > 0)) return 0;
            return (int)Math.Ceiling(k.TelegraphIn / SimStep.Dt(w.Config) - 1e-6);
        }

        /// <summary>
        /// Do the words belong here? A jump read by the n-th tick from now is in the air from that tick on for air - 1 blows. The quickest must still be up and the slowest must
        /// have left the ground. Where one flight is too short for both, the words stand in the middle. Pure.
        /// </summary>
        public static bool InTime(int blow, int air, double ticksPerSecond)
        {
            int quick = 1 + (int)Math.Floor(Quick * ticksPerSecond + 1e-9), slow = 1 + (int)Math.Ceiling(Slow * ticksPerSecond - 1e-9);
            int first = quick + air - 2;
            if (first < slow) first = (first + slow) / 2;
            return blow <= first && blow >= Math.Min(slow, first);
        }

        static int Flight(World w, int id)
        {
            double vx = w.Vx[id], vz = w.Vz[id], dt = SimStep.Dt(w.Config);
            DemoHooks.StoneSpring(w, id, dt, ref vx, ref vz);
            return Jump.PlanJump(w, id, vx, vz, dt);
        }
    }
}
