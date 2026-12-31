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
    /// body that is drawn: which one it is, whether its graph writes bones, and what the clips do to them. Then the candidate remedies
    /// on a Miner who stands still: one after another on the drawn body, one each on pooled bodies, and on new bodies made in several
    /// ways. Lines to read: "[CM.PoseDoctor] VERDICT", "REMEDY" and "LAB"; the rest is the evidence behind them.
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
            foreach (ClassId c in ClassIds.All) yield return Attack(c);

            yield return Press("roster.enemies", "REMOVE ALL");
            if (DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            yield return DoctorSwitch(ClassId.Miner);
            yield return RemediesOnTheDrawnBody();
            yield return RemediesOnPooledBodies();
            yield return Lab();

            // The real thing again, from a fresh match, with a remedy given to every body as it is shown.
            foreach (string remedy in new[] { null, "rebind", "graph-rebuilt" })
            {
                yield return Alive();
                yield return Tap(Key.Digit1);
                yield return Seconds(0.5f);
                PoseDoctor.OnShow = remedy;
                yield return Restart();
                Say("---- a fresh match, remedy as a body is shown: " + (remedy ?? "none"));
                yield return KeepPlaying();
                yield return Press("roster.others", "CLEAR");
                yield return DoctorSwitch(ClassId.Miner);
                yield return DoctorSwitch(ClassId.Farmer);
                yield return DoctorSwitch(ClassId.Miner);
                yield return Attack(ClassId.Miner);
                yield return Press("roster.enemies", "REMOVE ALL");
                if (DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            }
            PoseDoctor.OnShow = null;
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
        void SwingBegins(ClassId cls) => PoseDoctor.Begin(Shown(), "swing-" + Name(cls), _doctor ? 1 : 0);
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

        // ---------------------------------------------------------------- the remedies

        IEnumerator RemediesOnTheDrawnBody()
        {
            ModelView m = Shown();
            if (m == null) yield break;
            string first = null;
            foreach (string cure in ModelView.DoctorCures)
            {
                if (Shown() != m) { Say("REMEDY drawn: the body was changed, stopped"); yield break; }
                m.DoctorCure(cure);
                string now = m.DoctorSample(ArtMapping.Run, out bool a);
                yield return Frames(3);
                PoseDoctor.Begin(m, "after " + cure, 0);
                Hold(Key.D, true);
                yield return Seconds(0.5f);
                Hold(Key.D, false);
                string own = PoseDoctor.Summary();
                string later = m.DoctorSample(ArtMapping.Run, out bool b);
                Hold(Key.A, true);
                yield return Seconds(0.5f);
                Hold(Key.A, false);
                if ((a || b) && first == null) first = cure;
                Say($"REMEDY drawn body, {cure}: at once {now}; later {later}; walking {own}");
            }
            Say("REMEDY drawn body: the bones first moved after: " + (first ?? "NONE OF THEM"));
            State("after all remedies", m);
        }

        IEnumerator RemediesOnPooledBodies()
        {
            string[] cures = { "rebind", "child", "graph-rebuilt" };
            foreach (string key in new[] { ArtMapping.ClassModel(ClassId.Miner), ArtMapping.ClassModel(ClassId.Warrior) })
            {
                int have = Views.PooledForDoctor(key);
                Say($"REMEDY pool: {have} bodies of {key} wait");
                for (int i = 0; i < have && i < cures.Length; i++)
                {
                    ModelView b = Views.TakeForDoctor(key, "Doctor pooled " + i);
                    Place(b, i);
                    b.SetActive(true);
                    yield return Frames(2);
                    string before = b.DoctorSample(ArtMapping.Run, out _);
                    b.DoctorCure(cures[i]);
                    string now = b.DoctorSample(ArtMapping.Run, out _);
                    yield return Frames(3);
                    Say($"REMEDY pooled {Id(b)}: before {before}; {cures[i]}: at once {now}; later {b.DoctorSample(ArtMapping.Run, out _)}");
                    b.Dispose();
                    yield return null;
                }
            }
        }

        static readonly string[] LabWays = { "made", "hidden-shown", "hidden-waited-shown", "hidden-waited-renamed-shown", "posed-hidden-waited-shown", "hidden-unloaded-shown" };

        /// <summary>New bodies, made in the ways the game makes and shows them: which way freezes one, and what frees it.</summary>
        IEnumerator Lab()
        {
            string frozenWay = null;
            ModelView made = null;
            foreach (string key in new[] { ArtMapping.MinerNew, ArtMapping.Miner, ArtMapping.ClassModel(ClassId.Warrior) })
                foreach (string way in LabWays)
                {
                    yield return MakeBody(key, way, b => made = b);
                    if (made == null) { Say($"LAB {key}: not in the catalog"); break; }
                    string now = made.DoctorSample(ArtMapping.Run, out bool plays);
                    yield return Frames(3);
                    string later = made.DoctorSample(ArtMapping.Run, out bool playsLater);
                    if (!plays && !playsLater && key == ArtMapping.MinerNew && frozenWay == null) frozenWay = way;
                    Say($"LAB {key} {way}: at once {now}; later {later}");
                    if (!plays) Say($"LAB {key} {way} {made.DoctorState()}");
                    made.Dispose();
                    yield return null;
                }
            Say("LAB the first way that freezes the new Miner: " + (frozenWay ?? "NONE OF THEM"));
            if (frozenWay == null) yield break;
            foreach (string cure in ModelView.DoctorCures)
            {
                yield return MakeBody(ArtMapping.MinerNew, frozenWay, b => made = b);
                string before = made.DoctorSample(ArtMapping.Run, out _);
                made.DoctorCure(cure);
                string now = made.DoctorSample(ArtMapping.Run, out _);
                yield return Frames(3);
                Say($"LAB remedy {cure}: before {before}; at once {now}; later {made.DoctorSample(ArtMapping.Run, out _)}");
                made.Dispose();
                yield return null;
            }
        }

        static IEnumerator MakeBody(string key, string way, Action<ModelView> done)
        {
            ArtCatalog cat = ArtCatalog.Load();
            ArtEntry e = cat != null ? cat.Find(key) : null;
            if (e == null) { done(null); yield break; }
            var m = new ModelView(e, Views.transform, "Doctor " + way);
            Place(m, 1);
            if (way == "posed-hidden-waited-shown")
            {
                m.DoctorSample(ArtMapping.Idle, out _);
                yield return null;
            }
            if (way != "made")
            {
                m.SetActive(false);
                if (way == "hidden-unloaded-shown") yield return Resources.UnloadUnusedAssets();
                if (way != "hidden-shown") yield return Frames(30);
                if (way == "hidden-waited-renamed-shown") m.Root.name = "Doctor renamed";
                m.SetActive(true);
            }
            done(m);
        }

        /// <summary>Beside the player, in his team's colours.</summary>
        static void Place(ModelView m, int slot)
        {
            m.Transform.localPosition = SimSpace.ToWorld(World.X[0] + 1.6 * (slot + 1), GroundHeight.At(World.Map, World.X[0], World.Z[0]), World.Z[0]);
            m.SetMaterial(ArtMaterials.ForTeam(m.Spec, Me.Team));
        }
    }
}
