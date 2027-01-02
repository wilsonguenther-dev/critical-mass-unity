using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.B13;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Runtime.View.Fog;
using CriticalMass.Sim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart NAME[,NAME]: only these camera stops, for the things one picture of a normal match cannot settle.
    /// <list type="bullet">
    /// <item>menus: the very first launch (the notice, then the menu), the credits, the pause menu.</item>
    /// <item>loads: six fighters with 1, 10, 25, 50, 100 and 200 side by side.</item>
    /// <item>dig: a wooden bridge, a stone one, open ground, dug and put back; the crater of a charge.</item>
    /// <item>slam: the kaiju's slam on ground, on a bridge and at an edge, at normal and half speed.</item>
    /// <item>hatch: ten seconds before to fifteen after, from two cameras, for a side and wild; then its face.</item>
    /// <item>hits: two swings of every class from one camera, a dug bridge, a hill held and contested, a slam of a kaiju who fights for the
    /// player and of one who fights against them (DemoTour.Hits); once as it is and once with -hitLooks2.</item>
    /// <item>bridge: three who walk over a bridge, a landing, the kaiju on it, from above and from behind (DemoTour.Bridge); once as it is
    /// and once with -bridgeGive.</item>
    /// <item>camera-hands: the third-person camera: turns of 45, 90 and 180 while walking, turned by hand, a strafe before an enemy, and
    /// the top-down camera that stays as it is (DemoTour.CameraHands).</item>
    /// <item>zoom-above: the view from above near, in the middle and far, and the hand that changes it (DemoTour.ZoomAbove); with -zoomAbove.</item>
    /// <item>tall-walls: a wall built with two presses, a Warrior who comes at it, over his own, and blows at the other side's, from above and in third person (DemoTour.TallWalls);</item>
    /// <item>in-reach: an enemy too far away, within reach, three of them and a fight, from above and in third person (DemoTour.InReach); once as it is and once with
    /// -inReach.</item>
    /// <item>cracked-stone: a wall of the hill and one at the shrine: whole, one blow, broken, from above and in third person (DemoTour.CrackedStone).</item>
    /// <item>weak-walls: a wall of the hill, one at the shrine, a pillar and rock that never breaks, from above and in third person (DemoTour.WeakWalls); once as it is
    /// and once with -weakWalls.</item>
    /// <item>falls-feet: the foot of two falls and the rock beside it, from above, in third person and from near by (DemoTour.FallsFeet).</item>
    /// <item>clear-knot: all six classes in one knot and a pair, from above and in third person (DemoTour.ClearKnot); once as it is and once with -clearKnot.</item>
    /// <item>egg-feels: a load of ten into the egg by each side, one in the last half minute and the hatch, from above and in third person (DemoTour.EggFeels); once as it is and once with -eggFeels.</item>
    /// <item>hill-watch: knocked out far from the hill, near it, on it and far with reduced motion; the wait's pictures and the get-up (DemoTour.HillWatch); once as it is and once with -hillWatch.</item>
    /// <item>reach-line: the last stretch staged: catchable, level, out of reach with MATCH POINT, the small win shown, in progress and done, the kaiju down for less and for more than the match has left, a close finish (DemoTour.ReachLine); once as it is and once with -reachLine.</item>
    /// <item>my-number, hill-free, guard-nest: three choices of words and marks, from above, at the normal and at TV size (DemoTour.PlainWords); once as it is and once with -yourNumber, -hillFree, -guardNest.</item>
    /// <item>crowd: 16 against 16 on the hill, one stopped moment on Low, Medium and High.</item>
    /// </list>
    /// The film puts people and the kaiju in place (as DemoTour.Walls does); what they then do comes from the keys and the rules. The camera
    /// is the match's own unless the name says "near". What this build does not have is SKIPPED in the log, not missed.
    /// </summary>
    public sealed partial class DemoTour
    {
        public const string PartFlag = "-tourpart";
        public static readonly string[] PartNames = { "menus", "loads", "dig", "slam", "hatch", "hits", "hatch-moment", "breaks", "bridge", "crowd", "camera-hands", "first-minutes", "class-fun", "water", "own-walls", "wall-falls", "clear-screen", "egg-race", "kaiju-side", "find-the-hill", "heal-spot", "class-first", "zoom-above", "in-reach", "cracked-stone", "weak-walls", "clear-knot", "egg-feels", "falls-feet", "hill-watch", "reach-line", "my-number", "hill-free", "guard-nest", "kaiju-close", "young-close", "big-bang", "tall-walls", "his-hill-rule", "egg-trail", "edge-fall" };
        /// <summary>The loads in the one picture, from left to right.</summary>
        public static readonly int[] LoadsShown = { 1, 10, 25, 50, 100, 200 };
        public const double HatchBefore = 10, HatchAfter = 15;

        /// <summary>The clock's speed for a stop: 1, 0.5 in slow motion, 0 for a stopped moment (then nothing may wait in match time).</summary>
        double _slow = 1;
        CameraFollowTarget _lens;
        TourPlaces.Spot _spot;
        int _inWay;

        /// <summary>"dig,loads" as the stops to film, in the order of PartNames; false when a word is not one of them (pure; tests).</summary>
        public static bool ParseParts(string words, out List<string> parts)
        {
            parts = new List<string>();
            var asked = new HashSet<string>((words ?? "").ToLowerInvariant().Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            foreach (string name in PartNames) if (asked.Remove(name)) parts.Add(name);
            return asked.Count == 0 && parts.Count > 0;
        }

        IEnumerator Parts(string words)
        {
            if (!ParseParts(words, out List<string> parts)) Miss("tour-part", words + " is not a list of " + string.Join(", ", PartNames));
            yield return WaitFor(() => D != null && !D.Loading && (MenuUp() || Title() != null), 90f);
            yield return Seconds(1f);
            if (!MenuUp() && D != null) D.ShowMenu();
            yield return WaitFor(MenuUp, 10f);
            bool menus = parts.Remove("menus"), crowd = parts.Remove("crowd"), classFirst = parts.Remove("class-first"), knot = parts.Remove("clear-knot");
            if (menus) yield return MenuStops();
            if (classFirst) yield return ClassFirstStops();
            if (menus || parts.Count > 0)
            {
                if (MenuUp() && D.MainMenu.PlayItem != null) D.MainMenu.PlayItem.Submitted?.Invoke();   // PLAY
                if (menus)
                {
                    yield return WaitFor(() => LoadingScreen.IsOpen, 10f);
                    yield return Shoot("loading", () => LoadingScreen.IsOpen, "no loading screen after PLAY");
                }
                yield return WaitFor(() => InSandbox() && World.Match.Time > 0.5, 90f);
                yield return Shoot("match-start", InSandbox, "PLAY did not lead to a sandbox match");
                if (!InSandbox()) yield break;
                if (menus)
                {
                    yield return KeepPlaying();
                    yield return Tap(Key.Escape);
                    yield return Seconds(0.8f);
                    yield return Shoot("pause-menu", () => Pause != null && Pause.IsOpen, "Escape did not open the pause menu");
                    yield return KeepPlaying();
                }
                if (parts.Count > 0) { StartRecorder(); Follow(Driver); }
                for (int i = 0; i < parts.Count; i++)
                {
                    if (i > 0 && !(parts[i] == "dig" && parts[i - 1] == "loads")) yield return FreshMatch();
                    _part = parts[i];
                    _scenes = 0;
                    if (!InSandbox()) { Miss(parts[i], "no match to film it in"); PartDone(parts[i]); continue; }
                    if (parts[i] == "loads") yield return LoadStop();
                    else if (parts[i] == "dig") yield return DigStops();
                    else if (parts[i] == "slam") yield return SlamStops();
                    else if (parts[i] == "hatch") yield return HatchStops();
                    else if (parts[i] == "hits") yield return HitStops();
                    else if (parts[i] == "bridge") yield return BridgeStops();
                    else if (parts[i] == "hatch-moment") yield return HatchMomentStops();
                    else if (parts[i] == "kaiju-side") yield return KaijuSideStops();
                    else if (parts[i] == "kaiju-close") yield return KaijuCloseStops();
                    else if (parts[i] == "young-close") yield return YoungCloseStops();
                    else if (parts[i] == "breaks") yield return BreakStops();
                    else if (parts[i] == "own-walls") yield return OwnWallStops();
                    else if (parts[i] == "wall-falls") yield return WallFallStops();
                    else if (parts[i] == "camera-hands") yield return CameraHandsStops();
                    else if (parts[i] == "first-minutes") yield return FirstMinutesStops();
                    else if (parts[i] == "water") yield return WaterStops();
                    else if (parts[i] == "class-fun") yield return ClassFunStops();
                    else if (parts[i] == "clear-screen") yield return ClearScreenStops();
                    else if (parts[i] == "egg-race") yield return EggRaceStops();
                    else if (parts[i] == "find-the-hill") yield return FindTheHillStops();
                    else if (parts[i] == "zoom-above") yield return ZoomAboveStops();
                    else if (parts[i] == "heal-spot") yield return HealSpotStops();
                    else if (parts[i] == "in-reach") yield return InReachStops();
                    else if (parts[i] == "tall-walls") yield return TallWallStops();
                    else if (parts[i] == "cracked-stone") yield return CrackedStoneStops();
                    else if (parts[i] == "weak-walls") yield return WeakWallsStops();
                    else if (parts[i] == "falls-feet") yield return FallsFeetStops();
                    else if (parts[i] == "egg-feels") yield return EggFeelsStops();
                    else if (parts[i] == "hill-watch") yield return HillWatchStops();
                    else if (parts[i] == "reach-line") yield return ReachLineStops();
                    else if (parts[i] == "my-number") yield return MyNumberStops();
                    else if (parts[i] == "hill-free") yield return HillFreeStops();
                    else if (parts[i] == "guard-nest") yield return GuardNestStops();
                    else if (parts[i] == "big-bang") yield return BigBangStops();
                    else if (parts[i] == "his-hill-rule") yield return HisHillRuleStops();
                    else if (parts[i] == "egg-trail") yield return EggTrailStops();
                    else if (parts[i] == "edge-fall") yield return EdgeFallStops();
                    EndClip();
                    PartDone(parts[i]);
                    _slow = 1;
                }
            }
            if (crowd) yield return CrowdStop();
            if (knot) { _part = "clear-knot"; _scenes = 0; yield return ClearKnotStop(); PartDone("clear-knot"); }
        }

        /// <summary>This build has nothing to show here yet: one quiet line, neither reached nor missed.</summary>
        static void Skip(string name, string why) => Debug.Log($"{LogTag} {name} SKIPPED: {why}");

        IEnumerator FreshMatch()
        {
            yield return Restart();
            if (InSandbox()) Follow(Driver);
        }

        // ---------------------------------------------------------------- the menus

        /// <summary>The first launch as a person sees it. An automated run never stops on the notice by itself, so the film asks for it the way
        /// the first launch does.</summary>
        IEnumerator MenuStops()
        {
            bool shown = D != null && PhotosensitivityNotice.Show(D.gameObject, null);
            yield return Film("first-launch", 2f, 2);
            yield return Shoot("first-launch-notice", () => shown && PhotosensitivityNotice.IsShowing, "the notice did not come up");
            yield return Tap(Key.Enter);
            yield return Seconds(0.3f);
            if (PhotosensitivityNotice.IsShowing)
            {
                Debug.Log($"{LogTag} ENTER did not close the notice; closing it");
                PhotosensitivityNotice.Instance.Dismiss();
            }
            yield return Seconds(1f);
            yield return Shoot("first-launch-menu", () => MenuUp() && !PhotosensitivityNotice.IsShowing, "the main menu is not there after the notice");

            MenuItem credits = MenuUp() ? D.MainMenu.Item(OverlayRegistry.Credits) : null;
            credits?.Submitted?.Invoke();
            yield return WaitFor(() => Credits.IsOpen, 5f);
            yield return Seconds(0.8f);
            yield return Shoot("credits", () => Credits.IsOpen, credits == null ? "the main menu has no CREDITS" : "CREDITS opened nothing");
            Credits.Hide();
            yield return WaitFor(MenuUp, 5f);
            if (!MenuUp() && D != null) D.ShowMenu();
            yield return WaitFor(MenuUp, 5f);
        }

        // ---------------------------------------------------------------- the camera

        static double UpX => HumanInputState.ScreenUpX;
        static double UpZ => HumanInputState.ScreenUpZ;

        /// <summary>Puts the match camera on the first of these places with nothing standing before it (or the least); _inWay says how much.</summary>
        IEnumerator LookClear(List<TourPlaces.Spot> places, double radius, double height)
        {
            _lens = FindAnyObjectByType<CameraFollowTarget>();
            _inWay = -1;
            if (_lens == null) yield break;
            int least = int.MaxValue;
            foreach (TourPlaces.Spot p in places)
            {
                _lens.SetOverride(p.X, p.Z);
                yield return Frames(6);
                UnityEngine.Camera cam = UnityEngine.Camera.main;
                int n = cam != null && GroundView.Current != null ? GroundView.Current.AnythingInWay(cam.transform.position, p.X, p.Z, radius, height) : 0;
                if (n >= least) continue;
                least = n;
                _spot = p;
                if (n == 0) break;
            }
            _inWay = least;
            _lens.SetOverride(_spot.X, _spot.Z);
            yield return Frames(20);
        }

        /// <summary>The same place from near by, from the match's own side.</summary>
        void LookNear(double x, double z, float up, float pitch, float reach)
        {
            _lens.SetShot(x, z, (float)CameraHeading.UnityYaw(CameraHeading.Active));
            _lens.SetCloseShot(SimSpace.ToWorld(x, GroundHeight.At(World.Map, x, z) + up, z), pitch, reach);
        }

        // ---------------------------------------------------------------- six loads in one picture

        IEnumerator LoadStop()
        {
            const double Gap = 2.0;
            const string Name = "loads-1-10-25-50-100-200";
            int n = LoadsShown.Length;
            List<TourPlaces.Spot> rows = TourPlaces.Rows(World, n, Gap, HumanInputState.ScreenRightX, HumanInputState.ScreenRightZ);
            if (rows.Count == 0) { Miss(Name, "no open floor for a row of six"); yield break; }

            // The player's own team first, so that all but one wear one colour; a red one holds the smallest load.
            var row = new List<int>();
            bool fits(int id) => !DemoHooks.Benched(World, id) && !DemoHooks.IsSpare(World, id);
            for (int id = 0; id < World.ActorCount && row.Count < n; id++) if (World.Actors[id].Team == Me.Team && fits(id)) row.Add(id);
            for (int id = 0; id < World.ActorCount && row.Count < n; id++) if (World.Actors[id].Team != Me.Team && fits(id)) row.Insert(0, id);
            if (row.Count < n) { Miss(Name, $"only {row.Count} fighters are in this match"); yield break; }
            foreach (int id in row) DemoHooks.Queue(World, new DemoCommand(DemoCommandKind.SwitchClass, 0, ClassId.Miner, id));
            yield return Until(() => row.TrueForAll(id => World.Actors[id].Alive && World.Actors[id].Cls == ClassId.Miner), 20);
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);

            yield return LookClear(rows, Gap * n * 0.5, 2.5);
            double x = _spot.X, z = _spot.Z;
            for (int k = 0; k < n; k++)
            {
                PointXZ p = TourPlaces.InRow(x, z, k, n, Gap, HumanInputState.ScreenRightX, HumanInputState.ScreenRightZ);
                StandAt(row[k], p.X, p.Z);
                World.Actors[row[k]].Facing = Math.Atan2(-UpZ, -UpX);   // toward the camera
                DemoHooks.Queue(World, new DemoCommand(DemoCommandKind.SetBiomass, LoadsShown[k], ClassId.Miner, row[k]));
            }
            int me = row.IndexOf(0);
            PointXZ mine = TourPlaces.InRow(x, z, me, n, Gap, HumanInputState.ScreenRightX, HumanInputState.ScreenRightZ);
            for (int i = 0; i < 12; i++) { MouseAt(mine.X - UpX * 4, mine.Z - UpZ * 4); yield return Frames(3); }
            bool there()
            {
                for (int k = 0; k < n; k++) if (DemoHooks.CarryLoad(World, row[k]) != LoadsShown[k] || !World.Actors[row[k]].Alive) return false;
                return true;
            }
            string held() => "they hold " + string.Join(", ", row.ConvertAll(id => DemoHooks.CarryLoad(World, id).ToString())) + $"; {_inWay} things before the lens";
            yield return Shoot(Name, there, held());
            LookNear(x, z, 1.1f, 32f, 11f);
            yield return Frames(20);
            yield return Shoot(Name + "-near", there, held());
            foreach (int id in row) DemoHooks.Queue(World, new DemoCommand(DemoCommandKind.SetBiomass, 0, ClassId.Miner, id));
            _lens.CutHome();
            yield return Tap(Key.F2);
        }

        // ---------------------------------------------------------------- holes

        IEnumerator DigStops()
        {
            yield return Press("roster.others", "CLEAR");
            yield return Up();
            yield return DigStop("dig-wooden-bridge", Cell.Bridge, (cx, cz) => !StoneBridge(cx, cz), null);
            yield return DigStop("dig-stone-bridge", Cell.Bridge, StoneBridge, "this build draws no stone bridge");
            yield return DigStop("dig-open-ground", Cell.Floor, null, null);
            yield return Crater();
            if (_lens != null) _lens.CutHome();
        }

        /// <summary>The deck drawn nearest this square is made of stone (the world's own plan, by the name of its piece).</summary>
        static bool StoneBridge(int cx, int cz)
        {
            if (_world == null) _world = FindAnyObjectByType<WorldView>();
            if (_world == null || _world.Plan == null) return false;
            double least = double.PositiveInfinity;
            string piece = "";
            foreach (WorldPlacement p in _world.Plan.Placements)
            {
                if (p.Piece == null || !p.Surface || p.Cat != "bridge") continue;
                double dx = p.SimX - cx - 0.5, dz = p.SimZ - cz - 0.5, d = dx * dx + dz * dz;
                if (d >= least) continue;
                least = d;
                piece = p.Piece;
            }
            return piece.IndexOf("stone", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static WorldView _world;

        /// <summary>F on up to three squares, a picture of the hole, then all of them put back. skip: why a build may have no such place.</summary>
        IEnumerator DigStop(string name, byte type, Func<int, int, bool> also, string skip)
        {
            yield return Become(ClassId.Miner);
            List<TourPlaces.Spot> places = TourPlaces.Digs(World, 0, type, UpX, UpZ, also);
            if (places.Count == 0)
            {
                if (skip != null) Skip(name, skip); else Miss(name, "no square of it may be dug");
                yield break;
            }
            yield return LookClear(places, 1.2, 0.3);
            StandAt(0, _spot.StandX, _spot.StandZ);
            yield return Until(() => false, 0.6);

            MapDef map = World.Map;
            (byte, int) now(int cx, int cz) => (map.Cells[cz * map.Width + cx], map.Lift != null ? map.Lift[cz * map.Width + cx] : 0);
            var dug = new List<(int X, int Z)>();
            var was = new List<(byte, int)>();
            _refused = 0;
            yield return BeginClip(name);
            yield return Until(() => false, 0.7);
            int x = _spot.Cx, z = _spot.Cz, most = Math.Min(3, Terraform.CarryMax(World.Config));
            for (bool more = true; more && dug.Count < most && Playing && Me.Alive;)
            {
                (byte, int) before = now(x, z);
                int sx = x, sz = z;
                yield return UseTool(sx, sz, () => now(sx, sz) != before);
                if (now(sx, sz) == before) break;
                dug.Add((sx, sz));
                was.Add(before);
                more = TourRoute.NextSquare(World, 0, dug, out x, out z, type);
            }
            yield return Until(() => false, 1.5);
            yield return Shoot(name + "-hole", () => dug.Count > 0 && _inWay == 0, $"{dug.Count} squares dug, last refusal {F(_refused)}, {_inWay} things before the lens");
            int back = 0;
            if (dug.Count > 0 && Playing && Me.Alive)
            {
                if (Terraform.ModeOf(World, 0) != TerraformMode.Place) yield return Tap(Key.R);   // a full load turns the tool by itself
                for (int i = dug.Count - 1; i >= 0 && Playing && Me.Alive; i--)
                {
                    (int cx, int cz) = dug[i];
                    (byte, int) hole = now(cx, cz);
                    yield return UseTool(cx, cz, () => now(cx, cz) != hole);
                    if (MapGrid.IsWalkable(map, cx, cz) && now(cx, cz).Item2 == was[i].Item2) back++;
                }
            }
            yield return Until(() => false, 1.5);
            EndClip();
            yield return Shoot(name + "-put-back", () => dug.Count > 0 && back == dug.Count, $"{back} of {dug.Count} squares were put back, last refusal {F(_refused)}");
        }

        IEnumerator Crater()
        {
            yield return Become(ClassId.Demolitions);
            List<TourPlaces.Spot> places = TourPlaces.Craters(World, UpX, UpZ);
            if (places.Count == 0) { Miss("crater", "no open ground for it"); yield break; }
            yield return LookClear(places, 2, 0.3);
            StandAt(0, _spot.StandX, _spot.StandZ);
            yield return Until(() => Demolitions.TntWaitTicks(World, 0) == 0, 10);
            int had = World.Demolitions.Stats.CellsCarved;
            yield return BeginClip("crater");
            for (int i = 0; i < 10; i++) { MouseAt(_spot.X, _spot.Z); yield return Frames(2); }
            yield return Tap(Key.F);
            yield return Until(() => World.Demolitions.Stats.CellsCarved > had, 5);
            yield return Until(() => false, 3);
            EndClip();
            yield return Shoot("crater-after", () => World.Demolitions.Stats.CellsCarved > had && _inWay == 0,
                $"{World.Demolitions.Stats.CellsCarved - had} squares blown out, {_inWay} things before the lens");
        }

        // ---------------------------------------------------------------- the kaiju

        /// <summary>The egg fed for this side (null = full of corruption: wild), the match's other fighters away.</summary>
        IEnumerator ReadyEgg(TeamId? side)
        {
            yield return Press("roster.others", "CLEAR");
            if (side.HasValue) Feed(World, side.Value);
            else yield return Corrupt(100);
            yield return Frames(3);
        }

        IEnumerator SlamStops()
        {
            yield return ReadyEgg(TeamId.Azure);
            if (DemoHooks.CorruptionOpen(World)) yield return Press("kaiju.hatch", "HATCH NOW");
            yield return Until(() => World.Match.Hatched, 5);
            var actors = FindAnyObjectByType<ActorViews>();
            Kaiju k = World.Kaiju;
            if (actors == null || k.State == KaijuState.Egg) { Miss("slam", "the egg did not hatch"); yield break; }
            yield return Until(() => false, 2);   // the hatch's own words and moves have begun
            yield return Until(() => actors.KaijuAnimator.Awake >= 1, 30);
            HatchShot.End();
            yield return Press("roster.enemies", "ADD ALL");
            foreach (TourPlaces.SlamGround where in new[] { TourPlaces.SlamGround.Ground, TourPlaces.SlamGround.Bridge, TourPlaces.SlamGround.Edge })
            {
                string name = "slam-" + where.ToString().ToLowerInvariant();
                List<TourPlaces.Spot> places = TourPlaces.Slams(World, where);
                if (places.Count == 0) { Miss(name, "no such place on the map"); continue; }
                yield return LookClear(places, World.Config.Kaiju.Radius, World.Config.Render.KaijuHeight);
                foreach (double speed in new[] { 1.0, 0.5 }) yield return Slam(speed < 1 ? name + "-half-speed" : name, speed);
            }
            if (_lens != null) _lens.CutHome();
            yield return Press("roster.enemies", "REMOVE ALL");
        }

        /// <summary>He is set down here with three of the other side round him: the rules make him slam at once.</summary>
        /// <param name="side">The kaiju's side.</param>
        /// <param name="still">One picture of the warning too, two thirds through it.</param>
        IEnumerator Slam(string name, double speed, TeamId side = TeamId.Azure, bool still = false)
        {
            Kaiju k = World.Kaiju;
            double x = _spot.X, z = _spot.Z;
            var foes = new List<int>();
            void find()
            {
                foes.Clear();
                for (int id = 1; id < World.ActorCount && foes.Count < 3; id++)
                    if (World.Actors[id].Alive && World.Actors[id].Team != side && !DemoHooks.Benched(World, id)) foes.Add(id);
            }
            yield return Until(() => { find(); return foes.Count == 3; }, 25);
            if (foes.Count < 2) { Miss(name, $"only {foes.Count} enemies stand"); yield break; }
            yield return Up();
            List<PointXZ> aside = TourRoute.Around(World, x, z, 6.5, 9, (px, pz) => SegmentClear.Clear(World.Map, px, pz, x, z));
            if (TourPlaces.Aside(aside, x, z, UpX, UpZ, out PointXZ at)) StandAt(0, at.X, at.Z);
            yield return BeginClip(name);
            _slow = speed;
            List<PointXZ> round = TourPlaces.Round(World, x, z, foes.Count);
            for (int i = 0; i < foes.Count && i < round.Count; i++)
            {
                StandAt(foes[i], round[i].X, round[i].Z);
                World.Actors[foes[i]].Hp = World.Actors[foes[i]].MaxHp;
                World.Actors[foes[i]].SpawnProtect = 0;
            }
            SetBack(World, x, z);
            k.Hp = k.MaxHp;
            k.KoIn = k.TelegraphIn = k.SlamCd = 0;
            k.MeleeWindupIn = 0;
            yield return Until(() => k.TelegraphIn > 0, 1);
            bool began = k.TelegraphIn > 0;
            if (still && began)
            {
                double whole = CriticalMass.Runtime.View.Effects.Telegraphs.SlamTotalSim(World);
                yield return Until(() => k.TelegraphIn <= whole * 0.35, 4);
                yield return Shoot(name + "-warning", () => k.TelegraphIn > 0, "the warning was over");
            }
            yield return Until(() => k.TelegraphIn <= 0, 4);
            bool struck = began && k.SlamCd > 0;
            yield return Until(() => false, 3);   // the dust, the cracks, and what stays of them
            EndClip();
            _slow = 1;
            yield return Shoot(name + "-after", () => struck && _inWay == 0, $"wind-up {began}, struck {struck}, {_inWay} things before the lens");
        }

        IEnumerator HatchStops()
        {
            bool first = true;
            foreach (TeamId? side in new TeamId?[] { TeamId.Azure, null })
                foreach (bool near in new[] { false, true })
                {
                    if (!first) yield return FreshMatch();
                    first = false;
                    if (!InSandbox()) { Miss("hatch", "no match to film it in"); yield break; }
                    yield return Hatch(side, near);
                }
        }

        IEnumerator Hatch(TeamId? side, bool near)
        {
            string name = "hatch-" + (side.HasValue ? "for-a-side" : "wild") + (near ? "-near" : "");
            var actors = FindAnyObjectByType<ActorViews>();
            if (actors == null || World.Match.Hatched) { Miss(name, "no egg to film"); yield break; }
            yield return ReadyEgg(side);
            HatchShot.Watch(true);
            HatchShot.Near(near ? () => actors.KaijuDrawnAt : (Func<Vector3>)null);
            yield return Until(() => false, 0.8);
            yield return BeginClip(name);
            yield return Until(() => false, HatchBefore - HatchShot.LeadSeconds);
            if (DemoHooks.CorruptionOpen(World)) yield return Press("kaiju.hatch", "HATCH NOW");
            yield return Until(() => World.Match.Hatched, 4);
            bool hatched = World.Match.Hatched;
            yield return Until(() => false, HatchAfter);
            EndClip();
            Kaiju k = World.Kaiju;
            KaijuState want = side.HasValue ? (side.Value == TeamId.Azure ? KaijuState.Azure : KaijuState.Crimson) : KaijuState.Berserk;
            yield return Shoot(name + "-after", () => hatched && k.State == want, $"hatched {hatched}, it is {k.State}");
            if (!side.HasValue && !near)
            {
                KaijuAnimator anim = actors.KaijuAnimator;
                yield return Until(() => anim.Awake >= 1, 25);
                HatchShot.Face(actors.GrownKaijuHead);
                yield return Until(() => false, 0.5);
                yield return Clip("kaiju-face", 4f);
                yield return Shoot("kaiju-face-still", () => HatchShot.On && actors.GrownKaijuHead != null && anim.Awake >= 1, "awake " + F(anim.Awake));
                HatchShot.Face(null);
            }
            HatchShot.Near(null);
            HatchShot.Watch(false);
        }

        // ---------------------------------------------------------------- 16 against 16

        /// <summary>A normal 16 v 16 match on a fixed seed: everybody is put on the hill, fights for two seconds, and the clock stops. The same
        /// moment is then drawn at each quality.</summary>
        IEnumerator CrowdStop()
        {
            const int Seed = 7, Each = 16;
            SimDriverBehaviour was = Driver;
            FogConfig.CaptureOverride = false;   // everybody is drawn
            MatchSetupChoice c = PlayNow.Prepare();
            c.TeamSize = Each;
            GameFlow.BeginMatchWithSeed(c, Seed, true);
            bool up() => Driver != null && Driver != was && World != null && GameFlow.State == FlowState.Match && !LoadingScreen.IsOpen && !WorldView.Building && World.Match.Time > 1;
            yield return WaitFor(up, 120f);
            if (!up() || World.ActorCount < 2 * Each) { Miss("crowd", $"no match of 16 against 16 ({(World != null ? World.ActorCount : 0)} fighters)"); yield break; }
            if (!_recorderOn) StartRecorder();
            Follow(Driver);
            foreach (int side in new[] { -1, 1 })
            {
                List<PointXZ> places = TourPlaces.Crowd(World, side, Each);
                int k = 0;
                for (int id = 0; id < World.ActorCount && k < places.Count; id++)
                {
                    if (!World.Actors[id].Alive || (World.Actors[id].Team == TeamId.Azure) != (side < 0)) continue;
                    StandAt(id, places[k].X, places[k].Z);
                    World.Actors[id].Hp = World.Actors[id].MaxHp;
                    k++;
                }
            }
            _lens = FindAnyObjectByType<CameraFollowTarget>();
            if (_lens == null) { Miss("crowd", "no match camera"); yield break; }
            _lens.SetOverride(World.Map.Hill.X, World.Map.Hill.Z);
            yield return Until(() => false, 2);
            _slow = 0;
            yield return Frames(5);
            int tick = World.Tick, alive = 0;
            for (int id = 0; id < World.ActorCount; id++) if (World.Actors[id].Alive) alive++;
            foreach (string level in new[] { "Low", "Medium", "High" })
            {
                FrameGovernor.ForceRunQuality(level);
                yield return Frames(5);
                WorldView view = FindAnyObjectByType<WorldView>();
                if (view != null) view.Rebuild();
                yield return Frames(2);
                yield return WaitFor(() => !WorldView.Building, 60f);
                yield return Seconds(1.5f);
                string now = QualitySettings.names[QualitySettings.GetQualityLevel()];
                yield return Shoot("crowd-" + level.ToLowerInvariant(), () => now == level && World.Tick == tick && alive >= 24,
                    $"quality {now}, {alive} fighters stand, {World.Tick - tick} ticks after the first picture");
            }
            _slow = 1;
        }
    }
}
