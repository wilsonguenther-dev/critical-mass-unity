using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Fog;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Diagnostics;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// The part of the match check list that needs the drawn game (the other part: Sim/Diagnostics/MatchChecks). It raises a flag in the
    /// match record by itself, each with its time and place: a fighter in view without a visible body, an empty mesh, a missing or pink
    /// material, a fighter or the kaiju below the ground or floating, a goal line that cannot be done now, a text that does not fit.
    /// Read only. It runs only while a record is written.
    /// </summary>
    public sealed class MatchWatch
    {
        public const string NoBody = "no-body", EmptyMesh = "empty-mesh", BadMaterial = "material", Height = "height", Goal = "goal", TextFit = "text";
        /// <summary>Looks a second at the fighters; seconds between two looks at the texts, and at everything in the scene.</summary>
        const float LooksPerSecond = 10f, TextEvery = 1f, SceneEvery = 15f;
        /// <summary>How far feet may be from the ground: a step, a slope and a walk's bounce are less.</summary>
        public const double FeetMetres = 0.6, KaijuMetres = 1.5;

        sealed class Seen
        {
            public string Check, Words;
            public int Who;
            public double From, X, Z;
            public bool Told, Now;
        }

        readonly SimDriverBehaviour _driver;
        readonly ActorViews _views;
        readonly Dictionary<string, Seen> _open = new Dictionary<string, Seen>();
        readonly HashSet<string> _once = new HashSet<string>();
        readonly List<string> _gone = new List<string>();
        DemoHudView _hud;
        List<string> _texts = new List<string>();
        float _nextLook, _nextText, _nextScene;

        public MatchWatch(SimDriverBehaviour driver)
        {
            _driver = driver;
            _views = driver.GetComponent<ActorViews>();
            _nextScene = Time.unscaledTime + 3f;
        }

        /// <summary>Once a frame. True when this look took longer than a frame may: the whole scene was looked through.</summary>
        public bool Look(MatchRecord to)
        {
            float now = Time.unscaledTime;
            if (now < _nextLook) return false;
            _nextLook = now + 1f / LooksPerSecond;
            World w = _driver.World;
            foreach (Seen s in _open.Values) s.Now = false;
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            for (int i = 0; i < w.ActorCount && _views != null; i++) Fighter(to, w, cam, i);
            Kaiju(to, w);
            GoalLine(to, w);
            bool slow = now >= _nextText;
            if (slow)
            {
                _nextText = now + TextEvery;
                _texts = HudAudit.TextIssues();
            }
            foreach (string t in _texts) See(to, TextFit, WithoutWords(t), LocalSeat.Actor, 0.9, "a text that does not fit: " + WithoutWords(t));
            Over(to);
            if (now < _nextScene) return slow;
            _nextScene = now + SceneEvery;
            Scene(to, w);
            return true;
        }

        public void Finish(MatchRecord to)
        {
            foreach (Seen s in _open.Values) s.Now = false;
            if (to != null) Over(to);
        }

        // ---------------------------------------------------------------- what lasts

        void See(MatchRecord to, string check, string key, int who, double seconds, string words)
        {
            World w = _driver.World;
            bool fighter = who >= 0 && who < w.ActorCount;
            See(to, check, key, who, seconds, words, fighter ? w.X[who] : w.Map.Hill.X, fighter ? w.Z[who] : w.Map.Hill.Z);
        }

        void See(MatchRecord to, string check, string key, int who, double seconds, string words, double x, double z)
        {
            string k = check + "|" + who + "|" + key;
            if (!_open.TryGetValue(k, out Seen s)) _open[k] = s = new Seen { Check = check, Who = who, From = to.Now };
            s.Now = true;
            s.Words = words;
            s.X = x;
            s.Z = z;
            if (s.Told || to.Now - s.From < seconds) return;
            s.Told = true;
            to.Flag(check, who, -1, x, z, words);
            Debug.Log($"{MatchRecorder.LogTag} {to.Now:0.0} s, {check}: {words}");
        }

        void Over(MatchRecord to)
        {
            _gone.Clear();
            foreach (KeyValuePair<string, Seen> s in _open) if (!s.Value.Now) _gone.Add(s.Key);
            foreach (string k in _gone)
            {
                Seen s = _open[k];
                if (s.Told) to.FlagOver(s.Check, s.Who, -1, to.Now - s.From);
                _open.Remove(k);
            }
        }

        // ---------------------------------------------------------------- fighters and the kaiju

        void Fighter(MatchRecord to, World w, UnityEngine.Camera cam, int i)
        {
            Actor a = w.Actors[i];
            if (!a.Alive || DemoHooks.Benched(w, i) || FogOfWar.Hides(i)) return;
            double k = _driver.Alpha, x = w.PrevX[i] + (w.X[i] - w.PrevX[i]) * k, z = w.PrevZ[i] + (w.Z[i] - w.PrevZ[i]) * k, ground = GroundHeight.Body(w.Map, x, z);
            Vector3 chest = SimSpace.ToWorld(x, ground + 0.9, z);
            ModelView m = _views.ModelOf(i);
            bool mine = i == LocalSeat.Actor && GroundView.HideSelf;   // first person: the lens is in his head
            if (cam != null && !mine && DrawnBody.InView(cam.WorldToViewportPoint(chest), cam.nearClipPlane, cam.farClipPlane))
            {
                string why = DrawnBody.Missing(m, chest, out _);
                if (why != null) See(to, NoBody, "", i, 0.3, a.Cls + " in view without a visible body: " + why);
            }
            if (mine || m == null || m.Root == null || !m.Root.activeInHierarchy || a.AirLen > 0 || a.StandUp > 0 || a.HitStunTicks > 0) return;
            string off = OffTheGround(m.Root.transform.position.y - ground, FeetMetres);
            if (off != null) See(to, Height, off.Substring(0, 3), i, 0.5, a.Cls + " " + off);
        }

        /// <summary>Words for a body that is not on the ground, or null. Pure (tests).</summary>
        public static string OffTheGround(double above, double most) =>
            above > most ? "floats " + above.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m above the ground"
            : above < -most ? "is " + (-above).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m below the ground" : null;

        void Kaiju(MatchRecord to, World w)
        {
            if (w.Kaiju == null || !w.Match.Hatched || w.Kaiju.KoIn > 0 || _views == null) return;
            Vector3 at = _views.KaijuDrawnAt;
            if (at == Vector3.zero) return;
            string off = OffTheGround(at.y - GroundHeight.At(w.Map, w.Kaiju.X, w.Kaiju.Z), KaijuMetres);
            if (off != null) See(to, Height, "kaiju", -2, 1, "the kaiju " + off, w.Kaiju.X, w.Kaiju.Z);
        }

        // ---------------------------------------------------------------- words

        void GoalLine(MatchRecord to, World w)
        {
            if (w.Demo == null) return;
            if (_hud == null) _hud = UnityEngine.Object.FindAnyObjectByType<DemoHudView>();
            if (_hud == null || string.IsNullOrEmpty(_hud.LineWords) || _hud.LineWords == DemoMessages.Text) return;   // a message is news, not a goal
            string why = GoalCheck.Impossible(_hud.LineWords, GoalFacts.Of(w, LocalSeat.Actor));
            if (why != null) See(to, Goal, _hud.LineWords, LocalSeat.Actor, 1, "the goal line says \"" + _hud.LineWords + "\" but " + why);
        }

        /// <summary>HudAudit names a text with its first letters, and those may be a name somebody chose: only the place of the text stays. Pure (tests).</summary>
        public static string WithoutWords(string issue) => Regex.Replace(issue ?? "", "'.*' ?", "");

        // ---------------------------------------------------------------- everything in the scene

        void Scene(MatchRecord to, World w)
        {
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.forceRenderingOff) continue;
                Mesh mesh;
                if (r is SkinnedMeshRenderer s) mesh = s.sharedMesh;
                else if (r is MeshRenderer && r.TryGetComponent(out MeshFilter f)) mesh = f.sharedMesh;
                else continue;   // words, trails and sparks make their own
                if (mesh == null || mesh.vertexCount == 0) { Once(to, w, EmptyMesh, r, mesh == null ? "has no mesh" : "has an empty mesh"); continue; }
                foreach (Material m in r.sharedMaterials)
                {
                    string why = Broken(m);
                    if (why != null) { Once(to, w, BadMaterial, r, why); break; }
                }
            }
        }

        /// <summary>Why a material draws pink or nothing, or null.</summary>
        public static string Broken(Material m) =>
            m == null ? "has no material" : m.shader == null || m.shader.name == "Hidden/InternalErrorShader" ? "has a pink material" : !m.shader.isSupported ? "has a shader that does not run here" : null;

        /// <summary>One flag a match for all things of one name ("Crate (3)" and "Crate (4)" are one).</summary>
        void Once(MatchRecord to, World w, string check, Renderer r, string why)
        {
            string name = Regex.Replace(r.name, @"[\s_(]*\d+\)?$|\(Clone\)", "");
            if (!_once.Add(check + name + why)) return;
            SimSpace.ToSim(r.transform.position, out double x, out double z);
            to.Flag(check, -1, -1, x, z, name + " " + why);
            Debug.Log($"{MatchRecorder.LogTag} {to.Now:0.0} s, {check}: {name} {why}");
        }
    }
}
