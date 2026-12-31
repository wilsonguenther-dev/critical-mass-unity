using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -poseDoctor (player build, automation only): the tour's menus, class switches and attacks, and with them the facts about the
    /// body that is drawn: which one it is, whether its graph writes bones, whether the clip's time runs, and what the clips do to the
    /// bones. Every class swings twice in the one match, so each swing but the first follows another. Lines to read:
    /// "[CM.PoseDoctor] VERDICT" (moves, or FROZEN and why); the rest is the evidence behind them.
    /// </summary>
    public sealed partial class DemoTour
    {
        public const string DoctorFlag = "-posedoctor";
        const string Doc = PoseDoctor.LogTag;
        bool _doctor;

        static ActorViews Views => Driver != null ? Driver.GetComponent<ActorViews>() : null;
        static ModelView Shown() { ActorViews v = Views; return v != null ? v.ModelOf(0) : null; }

        static void Say(string s) => Debug.Log(Doc + " " + s);

        IEnumerator Doctor()
        {
            _doctor = true;
            yield return Shoot("match-start", InSandbox, "PLAY did not lead to a sandbox match");
            if (!InSandbox()) yield break;
            yield return KeepPlaying();
            yield return Press("roster.others", "CLEAR");
            yield return DoctorLook("start");
            foreach (ClassId c in new[] { ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer, ClassId.Warrior }) yield return DoctorSwitch(c);
            for (int round = 0; round < 2; round++)
                foreach (ClassId c in ClassIds.All) yield return Attack(c);
        }

        /// <summary>The number key, then a second of standing and a second of walking, with pictures.</summary>
        IEnumerator DoctorSwitch(ClassId c)
        {
            yield return Alive();
            ModelView was = Shown();
            Hold(Key.Digit1 + (int)c, true);
            for (int f = 0; f < 60; f++)
            {
                yield return null;
                if (f == 2) Hold(Key.Digit1 + (int)c, false);
                if (f >= 2 && Me.Cls == c && Shown() != null && (Shown() != was || f > 20)) break;
            }
            Hold(Key.Digit1 + (int)c, false);
            Say($"switch to {c}: drawn body before {Id(was)}, now {Id(Shown())}");
            yield return DoctorLook("switch-" + Name(c));
        }

        IEnumerator DoctorLook(string name)
        {
            ModelView m = Shown();
            if (m == null) { Say("VERDICT " + name + ": NO MODEL is drawn for the player"); yield break; }
            State(name, m);
            PoseDoctor.Begin(m, name + " standing", 10);
            yield return Film(name, 1f, 3);
            Verdict(m);
            PoseDoctor.Begin(m, name + " walking", 5);
            Hold(Key.D, true);
            yield return Film(name + "-walk", 0.8f, 2);
            Hold(Key.D, false);
            Verdict(m);
            State(name + " after", m);
            Hold(Key.A, true);
            yield return Seconds(0.8f);
            Hold(Key.A, false);
            yield return Seconds(0.3f);
        }

        /// <summary>Attack calls these around the swing itself.</summary>
        void SwingBegins(ClassId cls) => PoseDoctor.Begin(Shown(), "swing-" + Name(cls), _doctor ? 1 : 0, true);
        void SwingEnds() => Verdict(PoseDoctor.Watched);

        static void Verdict(ModelView m)
        {
            string s = "VERDICT " + PoseDoctor.Summary();
            if (Shown() != m) s += $" (ANOTHER BODY IS DRAWN NOW: {Id(Shown())}, watched {Id(m)})";
            else if (m != null) s += $" [{m.Entry.Key} {Id(m)}]";
            Say(s);
        }

        static string Id(ModelView m) => m == null ? "none" : m.Root == null ? "destroyed" : m.Entry.Key + "#" + m.Root.GetInstanceID();

        static void State(string name, ModelView m)
        {
            Say(name + " " + m.DoctorState());
            Say(name + " " + m.DoctorSkin());
            Say(name + " clips: " + m.DoctorClips());
            Say(name + " " + Bodies());
        }

        /// <summary>Every body at the player's spot or named as his, and whether it was posed on this frame or the last.</summary>
        static string Bodies()
        {
            var sb = new StringBuilder("bodies of the player:");
            Transform parent = Views.transform;
            Vector3 at = SimSpace.ToWorld(World.X[0], 0, World.Z[0]);
            int here = 0;
            foreach (ModelGraphReleaser r in parent.GetComponentsInChildren<ModelGraphReleaser>(true))
            {
                Transform t = r.transform;
                if (t.parent != parent) continue;
                Vector3 d = t.position - at;
                bool near = r.gameObject.activeInHierarchy && d.x * d.x + d.z * d.z < 1f;
                if (!near && !t.name.StartsWith("Actor 0 ", StringComparison.Ordinal)) continue;
                if (near) here++;
                ModelView m = r.Owner;
                sb.Append(" [").Append(t.name).Append(' ').Append(r.gameObject.GetInstanceID()).Append(near ? " SHOWN here" : " hidden")
                  .Append(m == Shown() ? ", the drawn one" : "").Append(m != null && Time.frameCount - m.DoctorFrame <= 1 ? ", posed]" : ", not posed]");
            }
            return sb.Append(" ; shown here ").Append(here).ToString();
        }
    }
}
