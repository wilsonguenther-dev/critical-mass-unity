using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Demo.Rows;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Effects;
using NUnit.Framework;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>What the player sees and presses where the demo lanes meet. The rules are in Sim.Tests/Demo/TogetherTests.</summary>
    public sealed class TogetherViewTests
    {
        [Test]
        public void TheNumberKeysDoOneThingAtATime()
        {
            Assert.IsTrue(RosterKeys.NumbersAreFree(InputContextKind.Play, false), "they change class");
            Assert.IsFalse(RosterKeys.NumbersAreFree(InputContextKind.Play, true), "the open base station buys with them");
            Assert.IsFalse(RosterKeys.NumbersAreFree(InputContextKind.Spectating, false), "watching, they move the camera");
        }

        [Test]
        public void TheControlsCardShowsTheThrowInASandboxMatchOnly()
        {
            if (InputSystem.actions == null) Assert.Ignore("no project-wide actions in this editor");
            bool? keep = ControlsCard.SandboxOverride;
            string saved = InputSystem.actions.SaveBindingOverridesAsJson();   // the keys as shipped, not as somebody set them
            try
            {
                InputSystem.actions.RemoveAllBindingOverrides();
                ControlsCard.SandboxOverride = true;
                List<string> pad = ControlsCard.Describe(ControlDevice.Gamepad), keys = ControlsCard.Describe(ControlDevice.KeyboardMouse), arrows = ControlsCard.Describe(ControlsCard.Col.Arrows);
                CollectionAssert.Contains(pad, "Throw biomass: " + ControlBindings.DisplayPath(BiomassThrow.PadPath));
                CollectionAssert.Contains(keys, "Throw biomass: X");
                CollectionAssert.DoesNotContain(arrows, "Class ability: X", "X throws, so no other line may claim it");
                CollectionAssert.Contains(arrows, "Class ability: K", "K does it whichever hand moves");
                CollectionAssert.Contains(ControlsCard.Describe(ControlsCard.Col.Wasd), "Class ability: K");
                foreach (ControlsCard.Col c in new[] { ControlsCard.Col.Wasd, ControlsCard.Col.Arrows, ControlsCard.Col.Mouse, ControlsCard.Col.Pad })
                    foreach (string l in ControlsCard.Describe(c))
                        if ((c != ControlsCard.Col.Mouse && c != ControlsCard.Col.Pad) || !l.StartsWith("Lock facing", StringComparison.Ordinal)) Assert.IsFalse(l.EndsWith(": ", StringComparison.Ordinal), c + ": '" + l + "' shows no key");
                foreach (string l in pad) StringAssert.DoesNotStartWith("Guard", l);
                ControlsCard.SandboxOverride = false;
                CollectionAssert.Contains(ControlsCard.Describe(ControlDevice.Gamepad), "Guard / parry: " + ControlBindings.DisplayPath(BiomassThrow.PadPath));
            }
            finally
            {
                ControlsCard.SandboxOverride = keep;
                if (!string.IsNullOrEmpty(saved)) InputSystem.actions.LoadBindingOverridesFromJson(saved);
            }
        }

        [Test]
        public void TheCarryLineCountsPastSixtyThreeAndShowsNoLimitWhenThereIsNone()
        {
            Assert.AreEqual("CARRYING 2/3", TerrainPrompt.CarryLine(2, 3));
            Assert.AreEqual("CARRYING 64", TerrainPrompt.CarryLine(64, int.MaxValue));
            Assert.AreEqual("CARRYING 1200", TerrainPrompt.CarryLine(1200, int.MaxValue));
        }

        [Test]
        public void TheFainterFanKeepsItsOutlineEasierToSeeThanItsFilling()
        {
            SwingTelegraph full = SwingTelegraph.For(false, false), faint = full.Fainter((float)CriticalMass.Sim.Core.FeelLook.FanFillShare, (float)CriticalMass.Sim.Core.FeelLook.FanEdgeShare);
            Assert.Less(faint.GrowOut, full.GrowOut);
            Assert.Greater(faint.EdgeA, faint.GrowOut);
            Assert.Greater(faint.LeadA, 0.6f);
            Assert.AreEqual(full.EdgeA, full.Fainter(0.45f, 1f).EdgeA, "one that is about to hit the player keeps its outline");
        }
    }
}
