using System;
using System.Collections;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>-tourPart heal-spot, class-first: the two questions about the first start, seen from above and from behind, each under the same names with and without its
    /// switch (-healSpot, -classFirst), so that two runs lie side by side.</summary>
    public sealed partial class DemoTour
    {
        IEnumerator HealSpotStops()
        {
            foreach (bool third in new[] { false, true })
            {
                string name = third ? "heal-spot-third" : "heal-spot-above";
                yield return FreshMatch();
                if (!InSandbox()) { Miss(name, "no match to film it in"); yield break; }
                CameraView? was = GroundView.ViewOverride;
                try
                {
                    if (third)
                    {
                        GroundView.ViewOverride = CameraView.ThirdPerson;
                        yield return Until(() => GroundView.ActiveView == CameraView.ThirdPerson, 3);
                    }
                    var crosses = FindAnyObjectByType<HealSpotView>();
                    bool drawn(bool some) => !HealSpot.On || (crosses != null && crosses.Shown > 0 == some);
                    PadDef mine = World.Map.Pads[(int)Me.Team], theirs = World.Map.Pads[1 - (int)Me.Team];
                    yield return BeginClip(name);
                    yield return Until(() => World.Match.Time >= 2.5, 3);
                    yield return Shoot(name + "-well", () => HillLead.OnPad(World, 0) && Me.Hp >= Me.MaxHp && drawn(false), "he is not well on his healing spot");
                    Me.Hp = Me.MaxHp * 0.25;
                    double hp = Me.Hp;
                    yield return Until(() => false, 0.9);
                    yield return Shoot(name + "-heals", () => Me.Hp > hp && drawn(true), "it does not heal him");
                    yield return Until(() => Me.Hp >= Me.MaxHp, 12);
                    yield return Until(() => false, 0.6);
                    yield return Shoot(name + "-well-again", () => Me.Hp >= Me.MaxHp && drawn(false), "he is not well again");
                    StandAt(0, mine.X + (World.Map.Hill.X - mine.X) * 0.12, mine.Z + (World.Map.Hill.Z - mine.Z) * 0.12);
                    yield return Until(() => false, 1.2);
                    yield return Shoot(name + "-from-beside", () => Me.Alive, "he was knocked out");
                    StandAt(0, theirs.X + (World.Map.Hill.X - theirs.X) * 0.12, theirs.Z + (World.Map.Hill.Z - theirs.Z) * 0.12);
                    yield return Until(() => false, 1.2);
                    yield return Shoot(name + "-theirs", () => Me.Alive, "he was knocked out");
                    EndClip();
                }
                finally { GroundView.ViewOverride = was; }
            }
        }

        /// <summary>A player's very first PLAY, then his second. It starts and ends on the main menu.</summary>
        IEnumerator ClassFirstStops()
        {
            foreach (bool third in new[] { false, true })
            {
                string name = third ? "class-first-third" : "class-first-above";
                CameraView? was = GroundView.ViewOverride;
                if (third) GroundView.ViewOverride = CameraView.ThirdPerson;
                try
                {
                    ClassFirst.First = true;
                    yield return Shoot(name + "-menu", MenuUp, "the main menu is not there");
                    if (!MenuUp()) yield break;
                    D.MainMenu.PlayItem.Submitted?.Invoke();
                    yield return WaitFor(() => ClassSelect.SetupOpen || LoadingScreen.IsOpen, 10f);
                    bool page = ClassSelect.SetupOpen;
                    yield return Film(name + "-play", 2f, 2);
                    yield return Shoot(name + "-page", () => page == ClassFirst.On && (!page || ClassSelect.SelectedClass == ClassId.Warrior), page ? "the page came without its switch, or without the Warrior" : "PLAY went past the page");
                    if (page) yield return Tap(Key.Enter);
                    yield return WaitFor(() => InSandbox() && World.Match.Time > 1, 90f);
                    yield return Shoot(name + "-match", () => InSandbox() && Me.Cls == ClassId.Warrior, "one press did not lead to the match");
                    yield return ToTheMenu();
                    if (!MenuUp()) { Miss(name + "-second", "no way back to the menu"); yield break; }
                    D.MainMenu.PlayItem.Submitted?.Invoke();
                    yield return WaitFor(() => ClassSelect.SetupOpen || LoadingScreen.IsOpen, 10f);
                    page = ClassSelect.SetupOpen;
                    yield return WaitFor(() => InSandbox() && World.Match.Time > 1, page ? 1f : 90f);
                    yield return Shoot(name + "-second", () => !page && InSandbox(), "the second PLAY does not go straight in");
                    yield return ToTheMenu();
                }
                finally
                {
                    ClassFirst.First = false;
                    GroundView.ViewOverride = was;
                }
            }
        }

        IEnumerator ToTheMenu()
        {
            if (Pause != null && InSandbox()) Pause.QuitToTitle();
            yield return Seconds(1f);
            yield return WaitFor(() => D != null && !D.Loading && (MenuUp() || Title() != null), 90f);
            yield return Seconds(1f);
            if (!MenuUp() && D != null) D.ShowMenu();
            yield return WaitFor(MenuUp, 10f);
        }
    }
}
