using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Hud.Player
{
    /// <summary>
    /// The few big letters of the class signs (ClassFun): "x2" beside the Warrior who counts double, "Saved" over a friend, "+12" at
    /// the egg. The letters of the sandbox's damage numbers, no plate. Pooled; one word per key, a repeat starts it again.
    /// </summary>
    public sealed class ClassWords
    {
        public enum Place { Beside, Over, Point }

        const int Pool = 8;
        const float Climb = 36f, Out = 0.2f;

        sealed class Word
        {
            public Text Text;
            public CanvasGroup Group;
            public int Key, Actor;
            public Place Place;
            public Vector3 Point;
            public float Age, Life;
            public bool On;
        }

        public static ClassWords Current { get; private set; }

        readonly Word[] _words = new Word[Pool];

        public ClassWords(RectTransform world)
        {
            for (int i = 0; i < Pool; i++)
            {
                var n = new Word { Text = HudText.Make(world, "Class Word " + i, DemoHudLook.Letters, 40, DemoHudLook.Cream, TextAnchor.MiddleCenter, 3.6f) };
                RectTransform rt = n.Text.rectTransform;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(260f, 76f);
                TextOutline o = n.Text.GetComponent<TextOutline>();
                if (o != null) o.OutlineColor = DemoHudLook.Ink;
                n.Group = n.Text.gameObject.AddComponent<CanvasGroup>();
                n.Group.interactable = n.Group.blocksRaycasts = false;
                n.Text.gameObject.SetActive(false);
                _words[i] = n;
            }
            Current = this;
        }

        public int Showing { get { int n = 0; foreach (Word x in _words) if (x.On) n++; return n; } }

        public void Show(string text, int key, int actor, Vector3 point, Place place, int size, Color colour, float seconds)
        {
            Word best = null;
            foreach (Word x in _words) if (x.On && x.Key == key) best = x;
            if (best == null) foreach (Word x in _words) if (!x.On) { best = x; break; }
            if (best == null) { best = _words[0]; foreach (Word x in _words) if (x.Age / x.Life > best.Age / best.Life) best = x; }
            best.Key = key;
            best.Actor = actor;
            best.Point = point;
            best.Place = place;
            best.Age = 0f;
            best.Life = seconds;
            best.On = true;
            best.Text.fontSize = size;
            ContainedText.Of(best.Text)?.Configure(size, Mathf.Min(size, 20), 1);
            best.Text.color = colour;
            HudText.Set(best.Text, text);
            best.Group.alpha = 0f;   // it is put in its place first
            if (!best.Text.gameObject.activeSelf) best.Text.gameObject.SetActive(true);
        }

        public void Clear() { foreach (Word x in _words) Hide(x); }

        static void Hide(Word x)
        {
            x.On = false;
            if (x.Text.gameObject.activeSelf) x.Text.gameObject.SetActive(false);
        }

        public void Tick(World w, int me, double alpha, UnityEngine.Camera cam, float scale, float dt)
        {
            foreach (Word x in _words)
            {
                if (!x.On) continue;
                x.Age += dt;
                if (x.Age >= x.Life || x.Actor >= w.ActorCount) { Hide(x); continue; }
                float t = x.Age / x.Life, up = GameSettings.ReduceMotion ? 0f : Climb * (1f - (1f - t) * (1f - t));
                Vector3 at = x.Place == Place.Point ? x.Point : PxProject.Actor(w, x.Actor, alpha, x.Place == Place.Beside ? 0.1f : HealthBars.Lift);
                if (!PxProject.Screen(cam, at, 0f, out Vector2 p)) { x.Group.alpha = 0f; continue; }
                p /= scale;
                float size = x.Text.fontSize;
                if (x.Place == Place.Beside) p += new Vector2(58f + 0.5f * size, up);
                else if (x.Place == Place.Point) p.y += up;
                else
                {
                    // over his name and over the "+10" of the same heal
                    float top = x.Actor == me ? DemoHudView.YouRect.yMax : HealthBars.DemoTop(x.Actor);
                    if (top <= 0f) top = p.y;
                    p.y = top + DamageNumbers.DemoNameRoom + DamageNumbers.DemoClimb + 32f + 0.5f * size + 0.3f * up;
                }
                x.Text.rectTransform.anchoredPosition = p;
                x.Group.alpha = Mathf.Clamp01((x.Life - x.Age) / Out);
            }
        }
    }
}
