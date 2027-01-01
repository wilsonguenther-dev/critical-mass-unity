using System.Collections;
using CriticalMass.Runtime.Camera;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart breaks: what answers when something solid is struck. The player's own wall, which stands; a block on a block;
    /// the other team's wall, swing by swing until it falls; then a hole dug in the ground and a step into it. The film sets the place,
    /// the blows come from the mouse and the digging from F.
    /// </summary>
    public sealed partial class DemoTour
    {
        IEnumerator BreakStops()
        {
            yield return Press("roster.others", "CLEAR");
            yield return Become(ClassId.Builder);
            _wallCamera = FindAnyObjectByType<CameraFollowTarget>();
            if (_wallCamera == null || !FindGround(out TourRoute.WallPlace at, out _wallYaw)) { Miss("strike-own-wall", "no camera, or no open ground on the map"); yield break; }
            double near = at.WallX - 1.15 * at.Side, wallX = at.WallX, z = at.WallZ(0);
            _aiming = false;
            StandAt(0, at.StandX, z);
            LookAt(wallX, z, 6.5f);
            Coroutine look = StartCoroutine(KeepLooking());
            Aim(wallX, z);
            yield return Seconds(0.8f);
            int own = BuilderWalls.Build(World, 0, wallX, z);
            yield return Seconds(1f);
            yield return Strikes("strike-own-wall", near, z, 3, () => own == BuilderWalls.Built && ShortWalls(Me.Team) == 3, "his own wall did not stand");

            StandAt(0, at.StandX, z);
            Aim(wallX, z);
            yield return Seconds(0.8f);
            int block = BuilderWalls.Build(World, 0, wallX, z);
            yield return Seconds(1f);
            yield return Strikes("strike-block", near, z, 2, () => block == BuilderWalls.Built, "code " + block);

            // the other team's wall: the same stones, painted over by the film
            foreach (Barricade b in World.Barricades) if (b.Active) b.Ttl = 0;
            yield return Seconds(1.5f);
            z = at.WallZ(1);
            StandAt(0, at.StandX, z);
            LookAt(wallX, z, 6.5f);
            Aim(wallX, z);
            yield return Seconds(0.8f);
            int red = BuilderWalls.Build(World, 0, wallX, z);
            TeamId theirs = Me.Team == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
            foreach (Barricade b in World.Barricades) if (b.Active) b.Team = theirs;
            yield return Seconds(1f);
            yield return Strikes("strike-their-wall", near, z, 3, () => red == BuilderWalls.Built && ShortWalls(theirs) < 3, "it still stands, code " + red);

            _aiming = false;
            StopCoroutine(look);
            _wallCamera.CutHome();
            yield return Seconds(0.3f);
            yield return DigStop("dig-and-step-in", Cell.Floor, null, null);
        }

        /// <summary>-tourPart own-walls, with -ownWalls and -hitBlocks: his own wall struck until it falls, then a block on a wall, swing by
        /// swing down to the ground. Without the flags the two are SKIPPED.</summary>
        IEnumerator OwnWallStops()
        {
            BreaksDemoConfig on = DemoHooks.Cfg(World).Breaks;
            if (!on.OwnWalls || !on.HitBlocks) { Debug.Log("[DemoTour] SKIPPED own-walls: started without -ownWalls and -hitBlocks"); yield break; }
            yield return Press("roster.others", "CLEAR");
            yield return Become(ClassId.Builder);
            _wallCamera = FindAnyObjectByType<CameraFollowTarget>();
            if (_wallCamera == null || !FindGround(out TourRoute.WallPlace at, out _wallYaw)) { Miss("own-wall-falls", "no camera, or no open ground on the map"); yield break; }
            double near = at.WallX - 1.15 * at.Side, wallX = at.WallX, z = at.WallZ(0);
            _aiming = false;
            StandAt(0, at.StandX, z);
            LookAt(wallX, z, 6.5f);
            Coroutine look = StartCoroutine(KeepLooking());
            Aim(wallX, z);
            yield return Seconds(0.8f);
            int own = BuilderWalls.Build(World, 0, wallX, z);
            yield return Seconds(1f);
            yield return Strikes("own-wall-falls", near, z, 4, () => own == BuilderWalls.Built && ShortWalls(Me.Team) < 3, "his own wall still stands, code " + own);

            foreach (Barricade b in World.Barricades) if (b.Active) b.Ttl = 0;
            yield return Seconds(1.5f);
            z = at.WallZ(1);
            StandAt(0, at.StandX, z);
            LookAt(wallX, z, 6.5f);
            Aim(wallX, z);
            yield return Seconds(0.8f);
            BuilderWalls.Build(World, 0, wallX, z);
            yield return Seconds(1f);
            int block = BuilderWalls.Build(World, 0, wallX, z), cell = (int)System.Math.Floor(z) * World.Map.Width + (int)System.Math.Floor(wallX);
            yield return Seconds(1f);
            yield return Strikes("block-comes-down", near, z, 6, () => block > 0 && World.Map.Lift[cell] == 0, "the block still stands, code " + block);
            _aiming = false;
            StopCoroutine(look);
            _wallCamera.CutHome();
        }

        /// <summary>So many swings from here at what he aims at, in one clip, and a picture of what they left.</summary>
        IEnumerator Strikes(string name, double x, double z, int swings, System.Func<bool> ok, string why)
        {
            StandAt(0, x, z);
            yield return Seconds(0.4f);
            yield return BeginClip(name);
            for (int k = 0; k < swings; k++)
            {
                int before = Me.SwingTick;
                Mouse(true);
                yield return WaitFor(() => Me.SwingTick != before, 2f);
                Mouse(false);
                yield return Seconds(1f);
            }
            yield return Shoot(name + "-after", ok, why);
            yield return Seconds(0.8f);
            EndClip();
        }
    }
}
