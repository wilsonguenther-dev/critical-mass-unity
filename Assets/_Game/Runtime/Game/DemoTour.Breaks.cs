using System.Collections;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Input;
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

        /// <summary>-tourPart own-walls: his own wall struck until it falls, then a block on a wall, swing by swing down to the ground.
        /// With -noOwnWalls or -noHitBlocks the two are SKIPPED.</summary>
        IEnumerator OwnWallStops()
        {
            BreaksDemoConfig on = DemoHooks.Cfg(World).Breaks;
            if (!on.OwnWalls || !on.HitBlocks) { Debug.Log("[DemoTour] SKIPPED own-walls: started with -noOwnWalls or -noHitBlocks"); yield break; }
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

        /// <summary>-tourPart wall-falls: what a Warrior, a Miner and a Builder feel when they strike a wall: each of them breaks his own short
        /// wall, his own tall one, the other team's and a raised block, in a clip each, and the log counts the swings.</summary>
        IEnumerator WallFallStops()
        {
            yield return Press("roster.others", "CLEAR");
            yield return Become(ClassId.Builder);
            _wallCamera = FindAnyObjectByType<CameraFollowTarget>();
            if (_wallCamera == null || !FindGround(out TourRoute.WallPlace at, out _wallYaw)) { Miss("wall-falls", "no camera, or no open ground on the map"); yield break; }
            double near = at.WallX - 1.15 * at.Side, wallX = at.WallX, z = at.WallZ(0);
            int cell = (int)System.Math.Floor(z) * World.Map.Width + (int)System.Math.Floor(wallX);
            byte ground = World.Map.Cells[cell];
            TeamId mine = Me.Team, theirs = mine == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
            _aiming = false;
            LookAt(wallX, z, 6.5f);
            Coroutine look = StartCoroutine(KeepLooking());
            int[] tiers = World.Config.Depth.Build.TierAtHutLevel;
            World.Config.Depth.Build.TierAtHutLevel = new[] { 1 };   // tall walls without the hut's level; the film's own match only
            foreach (ClassId who in new[] { ClassId.Builder, ClassId.Miner, ClassId.Warrior })
                foreach (string what in new[] { "own-short", "own-tall", "their-short", "block" })
                {
                    yield return Become(ClassId.Builder);
                    StandAt(0, at.StandX, z);
                    Aim(wallX, z);
                    // on his wheel, as a player does: written into the match behind the wheel's back, the wheel turns it back to its own piece
                    BuilderToolbelt.Local?.Pick(World, 0, what == "own-tall" ? BuilderTool.TallWall : BuilderTool.ShortWall);
                    yield return Seconds(0.8f);
                    int code = BuilderWalls.Build(World, 0, wallX, z);
                    yield return Seconds(1f);
                    byte kind = 0;
                    for (int s = 0; s < World.Barricades.Length; s++) if (World.Barricades[s].Active && World.Walls.SlotCell[s] == cell) kind = BuilderWalls.SlotKind(World, s);
                    if (kind != (what == "own-tall" ? BuilderWalls.KindTall : BuilderWalls.KindShort))
                    {
                        Miss($"wall-{who}-{what}".ToLowerInvariant(), $"another wall went up: kind {kind}, code {code}");
                        foreach (Barricade w in World.Barricades) if (w.Active) w.Ttl = 0;
                        yield return Seconds(1.2f);
                        continue;
                    }
                    if (what == "block") { code = BuilderWalls.Build(World, 0, wallX, z); yield return Seconds(0.8f); }
                    if (what == "their-short") foreach (Barricade w in World.Barricades) if (w.Active) w.Team = theirs;
                    if (who != ClassId.Builder) yield return Become(who);
                    string name = $"wall-{who}-{what}".ToLowerInvariant();
                    bool Down() => World.Map.Cells[cell] == ground && (World.Map.Lift == null || World.Map.Lift[cell] == 0);
                    Aim(wallX, z);
                    StandAt(0, near, z);
                    yield return Seconds(0.4f);
                    yield return BeginClip(name);
                    int swings = 0;
                    for (; swings < 12 && !Down(); swings++)
                    {
                        int before = Me.SwingTick;
                        Mouse(true);
                        yield return WaitFor(() => Me.SwingTick != before, 2f);
                        Mouse(false);
                        yield return Seconds(0.9f);
                    }
                    yield return Seconds(1f);
                    Debug.Log($"{LogTag} {name}: code {code}, {swings} swings, down {Down()}");
                    yield return Shoot(name + "-after", Down, $"it still stands after {swings} swings, code {code}");
                    EndClip();
                    foreach (Barricade w in World.Barricades) if (w.Active) w.Ttl = 0;
                    yield return Seconds(1.2f);
                    if (!Down()) { z = at.WallZ(1); cell = (int)System.Math.Floor(z) * World.Map.Width + (int)System.Math.Floor(wallX); LookAt(wallX, z, 6.5f); }
                }
            World.Config.Depth.Build.TierAtHutLevel = tiers;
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
