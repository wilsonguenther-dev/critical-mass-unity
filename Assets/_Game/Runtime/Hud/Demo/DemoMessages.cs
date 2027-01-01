using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Menu;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>How badly the player needs a line. A higher one always takes the place at once.</summary>
    public enum Urgency
    {
        /// <summary>What a sound or a voice says: only when nothing else wants the line.</summary>
        Note,
        /// <summary>How to do something.</summary>
        Tip,
        /// <summary>Something happened in the match.</summary>
        News,
        /// <summary>Why the button just pressed did nothing.</summary>
        Answer,
        /// <summary>The kaiju, the egg, the end: it changes what everybody does.</summary>
        Alarm,
    }

    /// <summary>
    /// The one place for words about the match: one message at a time, most urgent first, the goal line when there is none.
    /// A message that is pushed aside comes back if it still had time left, a note is dropped rather than kept waiting, and
    /// nothing waits longer than KeepSeconds (old news is no news). News and alarms are the yellow banners: at most one in
    /// BannerGap seconds, and the same words are not news twice. Fixed arrays, no allocation; the clock is handed in.
    /// </summary>
    public static class DemoMessages
    {
        public const int Waiting = 4;
        /// <summary>A line of the same urgency waits until the one on screen has been up this long.</summary>
        public const float MinSeconds = 1.4f;
        public const float KeepSeconds = 5f, LongestSeconds = 6f;
        /// <summary>From one banner to the next; and how long the same words count as the same news.</summary>
        public const float BannerGap = 8f, RepeatSeconds = 20f;
        /// <summary>A banner that must come on the second is close: no other one starts now.</summary>
        public static bool KeepFree;

        struct Item
        {
            public string Text, Icon;
            public Urgency Level;
            public Shout About;
            public float Seconds, At;
            public bool Back;   // it was on the screen before: its place is paid for
        }

        static float _bannerAt = float.NegativeInfinity;
        static string _bannerText;
        static bool IsBanner(Urgency l) => l == Urgency.News || l == Urgency.Alarm;
        static bool Free(in Item it) => it.Back || !IsBanner(it.Level) || (!KeepFree && _clock - _bannerAt >= BannerGap && LoudOrder.Free(it.About, _clock));

        static readonly Item[] Queue = new Item[Waiting];
        static int _n;
        static Item _now;
        static bool _up;
        static float _shownAt, _clock;

        /// <summary>The message on screen, or null (the goal line shows then).</summary>
        public static string Text => _up ? _now.Text : null;
        /// <summary>Its picture (a UiIcons name) or null.</summary>
        public static string Icon => _up ? _now.Icon : null;
        public static Urgency Level => _up ? _now.Level : Urgency.Note;
        /// <summary>Changes whenever a different message (or none) is on screen.</summary>
        public static int Version { get; private set; }
        public static int WaitingCount => _n;

        /// <summary>May a message of this urgency take the line now? guide: the guide's own quiet seconds; quiet: the first seconds of a match, or his first job.
        /// An answer always may: somebody pressed a button at 2 and at 5.7 seconds, the first ten were quiet, and it seemed to do nothing.</summary>
        public static bool MayShow(Urgency level, bool guide, bool quiet) => level == Urgency.Answer || (!guide && (!quiet || level > Urgency.Answer));

        /// <summary>A banner's place in the order: the kaiju and its egg first, then news, then what a new player should know.</summary>
        public static Urgency UrgencyOf(in BannerSpec b) =>
            b.Style == BannerStyle.Corruption || b.Priority >= 5 || (b.Icon != null && b.Icon.StartsWith("kaiju", System.StringComparison.Ordinal)) ? Urgency.Alarm
            : b.Priority >= 3 ? Urgency.News : Urgency.Tip;

        /// <summary>Asks for the line. Capital words become a sentence. about: what a banner is news of (LoudOrder): it waits while something louder is said.</summary>
        public static void Say(string text, Urgency level, float seconds, string icon = null, Shout about = Shout.None)
        {
            if (string.IsNullOrEmpty(text)) return;
            var it = new Item { Text = MenuWords.Sentence(text), Icon = icon, Level = level, About = about, Seconds = Mathf.Clamp(seconds, MinSeconds, LongestSeconds), At = _clock };
            if (_up && it.Text == _now.Text)   // said again: it stays, it does not blink
            {
                _now.Seconds = Mathf.Min(LongestSeconds, _clock - _shownAt + it.Seconds);
                if (it.Level > _now.Level) _now.Level = it.Level;
                return;
            }
            for (int i = 0; i < _n; i++)
                if (Queue[i].Text == it.Text)
                {
                    if (it.Level < Queue[i].Level) it.Level = Queue[i].Level;
                    RemoveAt(i);
                    break;
                }
            if (IsBanner(level) && it.Text == _bannerText && _clock - _bannerAt < RepeatSeconds) return;
            if (!Free(it)) { Wait(it); return; }
            if (!_up) { Show(it); return; }
            if (it.Level > _now.Level)
            {
                Item old = _now;
                old.Seconds -= _clock - _shownAt;
                old.At = _clock;
                old.Back = true;
                Show(it);
                if (old.Level > Urgency.Note && old.Seconds >= MinSeconds) Wait(old);
                return;
            }
            if (it.Level == Urgency.Note) return;
            Wait(it);
        }

        /// <summary>Moves the clock on (unscaled seconds). held = a full-screen moment covers the match: nothing is used up.</summary>
        public static void Tick(float now, bool held)
        {
            float dt = Mathf.Max(0f, now - _clock);
            _clock = now;
            if (held)
            {
                _shownAt += dt;
                _bannerAt += dt;
                for (int i = 0; i < _n; i++) Queue[i].At += dt;
                return;
            }
            for (int i = _n - 1; i >= 0; i--) if (now - Queue[i].At > (IsBanner(Queue[i].Level) ? BannerGap + 1f : KeepSeconds)) RemoveAt(i);
            float age = now - _shownAt;
            int next = Best();
            if (_up)
            {
                bool over = age >= _now.Seconds;
                bool turn = next >= 0 && age >= MinSeconds && Queue[next].Level >= _now.Level;
                if (!over && !turn) return;
                if (next < 0) { _up = false; Version++; return; }
            }
            if (next < 0) return;
            Item it = Queue[next];
            RemoveAt(next);
            Show(it);
        }

        /// <summary>The class changed: how-to lines about the old one go. A line said in the last moment is about the new one.</summary>
        public static void DropTips()
        {
            const float JustNow = 0.3f;
            for (int i = _n - 1; i >= 0; i--) if (Queue[i].Level == Urgency.Tip && _clock - Queue[i].At > JustNow) RemoveAt(i);
            if (!_up || _now.Level != Urgency.Tip || _clock - _shownAt <= JustNow) return;
            _up = false;
            Version++;
        }

        /// <summary>These words are no longer true: off the screen and out of the queue.</summary>
        public static void Drop(string text)
        {
            for (int i = _n - 1; i >= 0; i--) if (Queue[i].Text == text) RemoveAt(i);
            if (!_up || _now.Text != text) return;
            _up = false;
            Version++;
        }

        public static void Clear()
        {
            _n = 0;
            KeepFree = false;
            _bannerAt = float.NegativeInfinity;
            _bannerText = null;
            if (_up) Version++;
            _up = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Clear(); _clock = 0f; }

        static void Show(in Item it)
        {
            _now = it;
            _up = true;
            _shownAt = _clock;
            Version++;
            if (!IsBanner(it.Level) || it.Back) return;
            _bannerAt = _clock;
            _bannerText = it.Text;
            LoudOrder.Start(it.About, _clock);
        }

        /// <summary>The most urgent that may come now, and among equals the one that has waited longest.</summary>
        static int Best()
        {
            int b = -1;
            for (int i = 0; i < _n; i++) if (Free(Queue[i]) && (b < 0 || Queue[i].Level > Queue[b].Level)) b = i;
            return b;
        }

        static void Wait(in Item it)
        {
            if (_n == Waiting)
            {
                int low = 0;   // the least urgent makes room, the oldest of them first
                for (int i = 1; i < _n; i++) if (Queue[i].Level < Queue[low].Level) low = i;
                if (Queue[low].Level > it.Level) return;
                RemoveAt(low);
            }
            Queue[_n++] = it;
        }

        static void RemoveAt(int k)
        {
            for (int i = k + 1; i < _n; i++) Queue[i - 1] = Queue[i];
            Queue[--_n] = default;
        }
    }
}
