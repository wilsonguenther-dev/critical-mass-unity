using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// A stomp of the kaiju throws a fighter off the island, and a player can leap off it (the rule and its numbers: EdgeDemoConfig). A rule of the match, so the
    /// owners decide: <see cref="Default"/> = false. A game started with -edgeFall has it, one with -noEdgeFall has not, whatever the default is. The demo match
    /// reads it once, when it is made; words and picture ask the match (DemoHooks.EdgeOn), so they never differ.
    /// </summary>
    public static class EdgeFall
    {
        public const bool Default = false;
        public const string Flag = "-edgeFall", OffFlag = "-noEdgeFall";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        /// <summary>He jumped toward the open sky: what stopped him, and how he does it if he means it. One line: the place for messages is one line high.</summary>
        public const string JumpAgain = "Jump again and you are knocked out";   // hunt 4 (H3, the integrator's words): one line, and true about the leap

        /// <summary>What a start line asks for; the off flag wins. Pure.</summary>
        public static bool Asked(string[] args) => !Has(args, OffFlag) && (Default || Has(args, Flag));

        static bool Has(string[] args, string flag) => Array.Exists(args, a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));

        /// <summary>Into a sandbox match's own config, after its rules.</summary>
        public static void ApplyTo(GameConfig cfg) => cfg.Depth.Demo.Edge.On = On;

        /// <summary>A refused jump (code: SimEventType.JumpRefused) in the words for it. The next press is named only when it would do that.</summary>
        public static string Refused(World w, int me, int code) => code == 1 && DemoHooks.NextPressLeaps(w, me) ? JumpAgain : Player.ActionTags.JumpRefusal(code);

        static bool _leaps;

        /// <summary>Every frame, after the match's events: the warning is on the screen only while the next press would knock him out. It comes when that turns true, in
        /// place of the plain refusal, and goes the moment it does not hold any more: he let go, turned, walked along the rim, or waited too long.</summary>
        public static void Watch(World w, int me)
        {
            bool leaps = DemoHooks.NextPressLeaps(w, me);
            if (leaps == _leaps) return;
            _leaps = leaps;
            if (!leaps) { DemoMessages.Drop(JumpAgain); return; }
            DemoMessages.Drop(Player.ActionTags.JumpRefusal(1));
            DemoMessages.Say(JumpAgain, Urgency.Answer, 1.8f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _leaps = false;
            _asked = Asked(Environment.GetCommandLineArgs());
        }
    }
}
