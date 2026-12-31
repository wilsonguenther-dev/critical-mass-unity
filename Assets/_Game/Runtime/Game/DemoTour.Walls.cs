using System;
using System.Collections;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.B13;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// The Builder's walls on open ground, from near by: the preview that says yes, one wall, two in a row, a stack, the preview that says
    /// no, cracked walls, and a Crimson one. The film picks the ground (nothing standing before the lens), puts the Builder there and
    /// cuts the camera to it; the walls themselves come from his own F key and mouse.
    /// </summary>
    public sealed partial class DemoTour
    {
        /// <summary>The lens for the walls: flatter and nearer than the match's, so that the stones can be seen.</summary>
        const float WallPitch = 36f;

        CameraFollowTarget _wallCamera;
        Vector3 _wallLook;
        float _wallYaw, _wallReach;
        double _aimX, _aimZ;
        bool _aiming;
        /// <summary>What stands between the lens and the chosen ground: 0, or the pictures do not count.</summary>
        int _before;

        IEnumerator Walls()
        {
            _wallCamera = FindAnyObjectByType<CameraFollowTarget>();
            if (_wallCamera == null || !FindGround(out TourRoute.WallPlace at, out _wallYaw)) { Miss("builder-walls", "no camera, or no open ground on the map"); yield break; }
            StandAt(0, at.StandX, at.StandZ(0));
            _aiming = false;
            LookAt(at.WallX, at.WallZ(0), 7.5f);
            Coroutine look = StartCoroutine(KeepLooking());
            yield return Seconds(0.8f);

            Aim(at.WallX, at.WallZ(0));
            yield return Seconds(0.4f);
            yield return Film("builder-preview-yes", 1f, 1);
            yield return Shoot("builder-preview-yes-shown", () => WallView.GhostCells == 3 && WallView.GhostOkShown, Preview());
            yield return Build("builder-one-wall", 1.8f);

            StandAt(0, at.StandX, at.StandZ(1));
            LookAt(at.WallX, (at.WallZ(0) + at.WallZ(1)) / 2, 10f);
            Aim(at.WallX, at.WallZ(1));
            yield return Seconds(0.8f);
            yield return Build("builder-two-in-a-row", 1.8f);

            StandAt(0, at.StandX, at.StandZ(0));
            LookAt(at.WallX, at.WallZ(0), 8.5f);
            Aim(at.WallX, at.WallZ(0));
            yield return Seconds(0.8f);
            yield return Build("builder-stack", 1.8f);
            yield return Build("builder-stack-higher", 1.8f);
            yield return Seconds(0.6f);
            yield return Film("builder-preview-no", 1f, 1);
            yield return Shoot("builder-preview-no-shown", () => WallView.GhostCells > 0 && !WallView.GhostOkShown, Preview());

            // Two of the walls beside the stack, hurt by the film itself (as WallShots does): one cracked, one nearly gone.
            _aiming = false;
            int hurt = 0;
            for (int s = 0; s < World.Barricades.Length && hurt < 2; s++)
            {
                if (BuilderWalls.SlotKind(World, s) != BuilderWalls.KindShort || World.Barricades[s].Team != Me.Team) continue;
                World.Barricades[s].Hp = BuilderWalls.SlotMaxHp(World, s) * (hurt == 0 ? 0.5 : 0.2);
                hurt++;
            }
            LookAt(at.WallX, at.WallZ(0), 6f);
            yield return Seconds(0.3f);
            yield return Film("builder-wall-cracked", 0.8f, 1);
            yield return Shoot("builder-wall-cracked-shown", () => hurt == 2 && WallView.CracksDrawn >= hurt, $"{hurt} walls hurt, {WallView.CracksDrawn} drawn cracked");
            yield return CrimsonWall();

            _aiming = false;
            StopCoroutine(look);
            _wallCamera.CutHome();
            yield return Seconds(0.3f);
        }

        /// <summary>The other team's Builder and his wall. A computer Builder walls in when a fight asks for it, so here the film gives him the
        /// place and the word; the rules build it.</summary>
        IEnumerator CrimsonWall()
        {
            if (!DemoHooks.EnemyIn(World, ClassId.Builder)) yield return Press("roster.enemy3", "+ BUILDER");
            int red = DemoHooks.EnemySlot(World, ClassId.Builder);
            yield return WaitFor(() => red >= 0 && World.Actors[red].Alive, 15f);
            if (red < 0 || !World.Actors[red].Alive) { Miss("builder-crimson-wall", "the red Builder did not come in"); yield break; }
            yield return Seconds(1.7f);   // he has landed
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            if (!FindGround(out TourRoute.WallPlace at, out _wallYaw)) { Miss("builder-crimson-wall", "no second place on open ground"); yield return Tap(Key.F2); yield break; }
            StandAt(red, at.StandX, at.StandZ(0));
            StandAt(0, at.StandX, at.StandZ(1) + 1);
            LookAt(at.WallX, at.WallZ(0), 7.5f);
            yield return Seconds(0.6f);
            int code = BuilderWalls.Build(World, red, at.WallX, at.WallZ(0));
            yield return Film("builder-crimson-wall", 1.8f, 1);
            yield return Shoot("builder-crimson-wall-up", () => code == BuilderWalls.Built && ShortWalls(World.Actors[red].Team) == 3 && _before == 0, $"code {code}, {_before} things before the lens, {ShortWalls(World.Actors[red].Team)} red squares stand");
            yield return Tap(Key.F2);
            yield return Press("roster.enemies", "REMOVE ALL");
        }

        /// <summary>F where he aims; then the film of it and a still.</summary>
        IEnumerator Build(string name, float seconds)
        {
            int before = World.Walls.Built[0];
            double x = _aimX, z = _aimZ;
            Hold(Key.F, true);
            yield return Frames(2);
            Hold(Key.F, false);
            yield return Film(name, seconds, 1);
            yield return Shoot(name + "-up", () => World.Walls.Built[0] == before + 1 && _before == 0,
                $"{World.Walls.Built[0] - before} built, {_before} things before the lens, refusal at ({F(x)}, {F(z)}) {BuilderWalls.Refusal(World, 0, x, z)}, he aims at ({F(World.Inputs[0].AimX)}, {F(World.Inputs[0].AimZ)})");
        }

        static string Preview() => $"preview squares {WallView.GhostCells}, ok {WallView.GhostOkShown}, why {WallView.GhostWhyShown}";

        static int ShortWalls(TeamId team)
        {
            int n = 0;
            for (int s = 0; s < World.Barricades.Length; s++)
                if (BuilderWalls.SlotKind(World, s) == BuilderWalls.KindShort && World.Barricades[s].Team == team) n++;
            return n;
        }

        /// <summary>For the film only: a fighter set down here, standing still.</summary>
        static void StandAt(int id, double x, double z)
        {
            World.X[id] = World.PrevX[id] = x;
            World.Z[id] = World.PrevZ[id] = z;
            World.Vx[id] = World.Vz[id] = 0;
        }

        void LookAt(double x, double z, float reach)
        {
            _wallLook = SimSpace.ToWorld(x, GroundHeight.At(World.Map, World.X[0], World.Z[0]) + 0.6, z);
            _wallReach = reach;
        }

        void Aim(double x, double z)
        {
            _aimX = x;
            _aimZ = z;
            _aiming = true;
        }

        /// <summary>Every frame: the camera where the film wants it, and the cursor on the square he aims at, at the height of his own feet. That
        /// is the ground the game aims on; the top of a stack is another place on the screen (MouseAt), and the cursor went past it.</summary>
        IEnumerator KeepLooking()
        {
            while (World != null && World.ActorCount > 0)
            {
                SimSpace.ToSim(_wallLook, out double x, out double z);
                _wallCamera.SetShot(x, z, _wallYaw);
                _wallCamera.SetCloseShot(_wallLook, WallPitch, _wallReach);
                UnityEngine.Camera cam = UnityEngine.Camera.main;
                if (_aiming && cam != null)
                {
                    Vector2 to = cam.WorldToScreenPoint(SimSpace.ToWorld(_aimX, GroundHeight.At(World.Map, World.X[0], World.Z[0]), _aimZ)), by = to - _cursor;
                    _cursor = to;
                    SendMouse(by.sqrMagnitude < 1f ? new Vector2(1f, 0f) : by);
                }
                yield return null;
            }
        }

        /// <summary>The open ground with the least standing between it and this lens; the match's own side of the camera first.</summary>
        bool FindGround(out TourRoute.WallPlace best, out float yaw)
        {
            best = default;
            yaw = 0f;
            GroundView view = GroundView.Current;
            if (view == null) return false;
            float own = GameplayCamera.Rotation(World.Config).eulerAngles.y;
            double least = double.PositiveInfinity;
            _before = 0;
            for (int turn = 0; turn < 4; turn++)
            {
                float y = own + turn * 90f;
                Vector3 back = Quaternion.Euler(WallPitch, y, 0f) * Vector3.back;
                foreach (TourRoute.WallPlace p in TourRoute.WallPlaces(World, 0, back.x > 0 ? 1 : -1))   // the wall stands on the lens's side of him
                {
                    double dx = p.WallX - World.Map.Hill.X, dz = p.WallZ(0) - World.Map.Hill.Z, score = turn * 0.5 + Math.Sqrt(dx * dx + dz * dz) * 0.001;
                    if (score >= least) continue;
                    int n = 0;
                    for (int k = 0; k < 2; k++)
                    {
                        Vector3 on = SimSpace.ToWorld(p.WallX, GroundHeight.At(World.Map, p.WallX, p.WallZ(k)), p.WallZ(k));
                        n += view.AnythingInWay(on + back * 10f, p.WallX, p.WallZ(k), 2.0, 2.5) + view.AnythingInWay(on + back * 10f, p.StandX, p.StandZ(k), 0.8, 1.8);
                    }
                    score += n;
                    if (score >= least || !TourRoute.KeepsWays(World, p)) continue;
                    least = score;
                    _before = n;
                    best = p;
                    yaw = y;
                }
            }
            if (least < double.PositiveInfinity)
                Debug.Log($"{LogTag} the walls go to ({F(best.WallX)}, {F(best.WallZ(0))}), the camera looks from {F(yaw)} degrees, {_before} things before the lens");
            return least < double.PositiveInfinity;
        }
    }
}
