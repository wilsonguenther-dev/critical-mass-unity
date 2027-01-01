using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CriticalMass.Runtime.Game
{
    /// <summary>What is held, and for how long: one piece of a command list.</summary>
    public sealed class HandsPiece
    {
        public double Seconds;
        public readonly List<Key> Keys = new List<Key>();
        public readonly List<MouseButton> Buttons = new List<MouseButton>();
        public readonly List<GamepadButton> Pad = new List<GamepadButton>();
        /// <summary>Mouse travel over the whole piece, in window pixels; right and DOWN are positive, as on a picture.</summary>
        public Vector2 Look;
        /// <summary>Where the cursor glides to, in pixels of the picture, from its top left corner.</summary>
        public Vector2? Point;
        public int Wheel;
        public Vector2 LeftStick, RightStick;
        public float LeftTrigger, RightTrigger;
        public bool UsesPad;

        internal HandsPiece Copy(double seconds, double share)
        {
            var p = new HandsPiece { Seconds = seconds, Look = Look * (float)share, LeftStick = LeftStick, RightStick = RightStick,
                LeftTrigger = LeftTrigger, RightTrigger = RightTrigger, UsesPad = UsesPad };
            p.Keys.AddRange(Keys);
            p.Buttons.AddRange(Buttons);
            p.Pad.AddRange(Pad);
            return p;
        }
    }

    /// <summary>Where the free camera stands and what it looks at.</summary>
    public sealed class HandsView
    {
        /// <summary>me, hill, kaiju, fighter or point.</summary>
        public string Target = "me";
        public int Fighter;
        /// <summary>at:x,h,z (map x, height above the ground there, map z).</summary>
        public Vector3 At;
        /// <summary>Camera place from the target (x, height, z), or on its own when Eye is set.</summary>
        public Vector3 From = new Vector3(3f, 2.5f, 3f);
        public Vector3? Eye;
        public float Fov = 40f;
        /// <summary>More than one: pictures all the way round the target.</summary>
        public int Turn = 1;
        public float Radius = 4f, Height = 2f;
    }

    /// <summary>
    /// A command file of a -hands run (PlayerHands), read into pieces. Pure; HandsCommandTests; the words are in tools/hands/README.md.
    /// <code>
    /// step                                   what: step, live, look, camera or end
    /// shots 4                                pictures a second (step and live)
    /// do w+lmb look:200,0 1.5; tap:e; 0.5    pieces, divided by ; each ends with its seconds
    /// view at:kaiju turn:8 radius:9          the free camera
    /// </code>
    /// </summary>
    public sealed class HandsCommand
    {
        public enum Kind { Step, Live, Look, Camera, End }

        public const double TapSeconds = 0.08, GapSeconds = 0.05, GlideSeconds = 0.15, LongestList = 120, DefaultTap = 0.3, DefaultClick = 0.5;
        public const int MostPieces = 400, MostPictures = 480;

        public Kind What;
        public double Shots = 4;
        public int Wide = 960;
        public readonly List<HandsPiece> Pieces = new List<HandsPiece>();
        public HandsView View = new HandsView();
        /// <summary>Why this command cannot be played, in plain words; null when it can.</summary>
        public string Problem;
        /// <summary>The list as it was written (for the truth file).</summary>
        public string Words = "";

        public double Seconds
        {
            get { double s = 0; foreach (HandsPiece p in Pieces) s += p.Seconds; return s; }
        }

        /// <summary>Plays nothing for a while: what a run begins with.</summary>
        public static HandsCommand Wait(double seconds)
        {
            var c = new HandsCommand { What = Kind.Step, Shots = 0, Words = "start" };
            c.Pieces.Add(new HandsPiece { Seconds = seconds });
            return c;
        }

        public static HandsCommand Parse(string text)
        {
            var c = new HandsCommand();
            try { c.Read(text ?? ""); }
            catch (FormatException e) { c.Problem = e.Message; }
            return c;
        }

        static FormatException No(string why) => new FormatException(why);

        void Read(string text)
        {
            bool first = true, listed = false;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int cut = line.IndexOf(' ');
                string word = (cut < 0 ? line : line.Substring(0, cut)).ToLowerInvariant(), rest = cut < 0 ? "" : line.Substring(cut + 1).Trim();
                if (first)
                {
                    first = false;
                    switch (word)
                    {
                        case "step": What = Kind.Step; break;
                        case "live": What = Kind.Live; break;
                        case "look": What = Kind.Look; break;
                        case "camera": What = Kind.Camera; break;
                        case "end": What = Kind.End; break;
                        default: throw No($"the first line must be step, live, look, camera or end, not '{word}'");
                    }
                    continue;
                }
                switch (word)
                {
                    case "shots": Shots = Number(rest, 0, 30, "shots"); break;
                    case "wide": Wide = (int)Number(rest, 320, 1920, "wide") / 2 * 2; break;
                    case "do": Words = rest; ReadList(rest); listed = true; break;
                    case "view": Words = rest; ReadView(rest); break;
                    default: throw No($"unknown line '{word}'");
                }
            }
            if (first) throw No("the command is empty");
            if ((What == Kind.Step || What == Kind.Live) && !listed) throw No("there is no 'do' line");
            if (Seconds > LongestList) throw No($"the list lasts {Seconds.ToString("0.#", CultureInfo.InvariantCulture)} s; the longest is {LongestList} s");
            if (Seconds * Shots > MostPictures) throw No($"that is more than {MostPictures} pictures; ask for fewer a second");
        }

        // ---------------------------------------------------------------- pieces

        static readonly char[] Space = { ' ', '\t', '+' };

        void ReadList(string list)
        {
            foreach (string part in list.Split(';'))
            {
                string s = part.Trim();
                if (s.Length == 0) continue;
                ReadPiece(s);
                if (Pieces.Count > MostPieces) throw No($"more than {MostPieces} pieces");
            }
            if (Pieces.Count == 0) throw No("the 'do' line is empty");
        }

        void ReadPiece(string s)
        {
            string[] words = s.Split(Space, StringSplitOptions.RemoveEmptyEntries);
            var p = new HandsPiece();
            double seconds = -1;
            if (TrySeconds(words[words.Length - 1], out double given))
            {
                if (given < 0.02 || given > LongestList) throw No($"'{s}': the seconds must be from 0.02 to {LongestList}");
                seconds = given;
            }
            var tapKeys = new List<Key>();
            var tapButtons = new List<MouseButton>();
            var tapPad = new List<GamepadButton>();
            bool click = false;
            for (int i = 0; i < words.Length - (seconds > 0 ? 1 : 0); i++)
            {
                string w = words[i].ToLowerInvariant();
                int colon = w.IndexOf(':');
                string name = colon < 0 ? w : w.Substring(0, colon), value = colon < 0 ? null : w.Substring(colon + 1);
                switch (name)
                {
                    case "look": p.Look += Pair(value, w, 20000); break;
                    case "point": p.Point = Pair(value, w, 4000); break;
                    case "wheel": p.Wheel += (int)Number(value, -50, 50, w); break;
                    case "click":
                    case "rclick":
                        click = true;
                        if (value != null) p.Point = Pair(value, w, 4000);
                        tapButtons.Add(name == "click" ? MouseButton.Left : MouseButton.Right);
                        break;
                    case "tap":
                        foreach (string t in (value ?? "").Split(','))
                            if (ButtonOf(t, out MouseButton tb)) tapButtons.Add(tb); else tapKeys.Add(KeyOf(t));
                        break;
                    case "padtap": p.UsesPad = true; foreach (string t in (value ?? "").Split(',')) tapPad.Add(PadOf(t)); break;
                    case "pad":
                        p.UsesPad = true;
                        foreach (string t in (value ?? "").Split(',')) p.Pad.Add(PadOf(t));
                        break;
                    case "ls": p.UsesPad = true; p.LeftStick = Vector2.ClampMagnitude(Pair(value, w, 1), 1f); break;
                    case "rs": p.UsesPad = true; p.RightStick = Vector2.ClampMagnitude(Pair(value, w, 1), 1f); break;
                    case "lt": p.UsesPad = true; p.LeftTrigger = (float)Number(value, 0, 1, w); break;
                    case "rt": p.UsesPad = true; p.RightTrigger = (float)Number(value, 0, 1, w); break;
                    default:
                        if (value != null) throw No($"unknown word '{w}'");
                        if (ButtonOf(w, out MouseButton b)) p.Buttons.Add(b); else p.Keys.Add(KeyOf(w));
                        break;
                }
            }
            bool tap = tapKeys.Count + tapButtons.Count + tapPad.Count > 0;
            if (seconds < 0)
            {
                if (!tap) throw No($"'{s}' does not end with its seconds");
                seconds = click ? DefaultClick : DefaultTap;
            }
            if (!tap) { p.Seconds = seconds; Pieces.Add(p); return; }
            Tap(p, seconds, tapKeys, tapButtons, tapPad);
        }

        /// <summary>A tap: let go if it was down, glide to the place, press for a moment, and the rest of the time without it.</summary>
        void Tap(HandsPiece p, double seconds, List<Key> keys, List<MouseButton> buttons, List<GamepadButton> pad)
        {
            p.Keys.RemoveAll(keys.Contains);
            p.Buttons.RemoveAll(buttons.Contains);
            p.Pad.RemoveAll(pad.Contains);
            HandsPiece before = Pieces.Count > 0 ? Pieces[Pieces.Count - 1] : null;
            bool gap = before == null || before.Keys.Exists(keys.Contains) || before.Buttons.Exists(buttons.Contains) || before.Pad.Exists(pad.Contains);
            double lead = p.Point.HasValue ? GlideSeconds + GapSeconds : gap ? GapSeconds : 0;
            double rest = Math.Max(GapSeconds, seconds - lead - TapSeconds), all = lead + TapSeconds + rest;
            if (lead > 0)
            {
                HandsPiece l = p.Copy(lead, lead / all);
                l.Point = p.Point;
                Pieces.Add(l);
            }
            HandsPiece press = p.Copy(TapSeconds, TapSeconds / all);
            press.Keys.AddRange(keys);
            press.Buttons.AddRange(buttons);
            press.Pad.AddRange(pad);
            press.Wheel = p.Wheel;
            Pieces.Add(press);
            Pieces.Add(p.Copy(rest, rest / all));
        }

        // ---------------------------------------------------------------- the free camera

        void ReadView(string s)
        {
            foreach (string word in s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string w = word.ToLowerInvariant();
                int colon = w.IndexOf(':');
                if (colon < 0) throw No($"unknown camera word '{w}'");
                string name = w.Substring(0, colon), value = w.Substring(colon + 1);
                switch (name)
                {
                    case "at":
                        if (value == "me" || value == "hill" || value == "kaiju") View.Target = value;
                        else if (value == "egg") View.Target = "kaiju";
                        else if (value.StartsWith("fighter:", StringComparison.Ordinal))
                        {
                            View.Target = "fighter";
                            View.Fighter = (int)Number(value.Substring(8), 0, 999, w);
                        }
                        else { View.Target = "point"; View.At = Triple(value, w); }
                        break;
                    case "from": View.From = Triple(value, w); break;
                    case "eye": View.Eye = Triple(value, w); break;
                    case "fov": View.Fov = (float)Number(value, 5, 120, w); break;
                    case "turn": View.Turn = (int)Number(value, 1, 36, w); break;
                    case "radius": View.Radius = (float)Number(value, 0.3, 200, w); break;
                    case "height": View.Height = (float)Number(value, -50, 200, w); break;
                    default: throw No($"unknown camera word '{w}'");
                }
            }
        }

        // ---------------------------------------------------------------- words

        static bool TryNumber(string s, out double v) =>
            double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v);

        static bool TrySeconds(string s, out double v)
        {
            if (s.Length > 1 && (s[s.Length - 1] == 's' || s[s.Length - 1] == 'S')) s = s.Substring(0, s.Length - 1);
            return TryNumber(s, out v);
        }

        static double Number(string s, double low, double high, string what)
        {
            if (!TryNumber(s, out double v)) throw No($"'{what}' needs a number");
            if (v < low || v > high)
                throw No(string.Format(CultureInfo.InvariantCulture, "'{0}' must be from {1} to {2}", what, low, high));
            return v;
        }

        static Vector2 Pair(string s, string what, double most)
        {
            string[] p = (s ?? "").Split(',');
            if (p.Length != 2) throw No($"'{what}' needs two numbers, like 120,-40");
            return new Vector2((float)Number(p[0], -most, most, what), (float)Number(p[1], -most, most, what));
        }

        static Vector3 Triple(string s, string what)
        {
            string[] p = (s ?? "").Split(',');
            if (p.Length != 3) throw No($"'{what}' needs three numbers: x,height,z");
            return new Vector3((float)Number(p[0], -2000, 2000, what), (float)Number(p[1], -2000, 2000, what), (float)Number(p[2], -2000, 2000, what));
        }

        static bool ButtonOf(string w, out MouseButton b)
        {
            b = MouseButton.Left;
            switch (w)
            {
                case "lmb": return true;
                case "rmb": b = MouseButton.Right; return true;
                case "mmb": b = MouseButton.Middle; return true;
                case "mback": b = MouseButton.Back; return true;
                case "mforward": b = MouseButton.Forward; return true;
                default: return false;
            }
        }

        static readonly Dictionary<string, Key> KeyWords = new Dictionary<string, Key>
        {
            { "space", Key.Space }, { "enter", Key.Enter }, { "return", Key.Enter }, { "esc", Key.Escape }, { "escape", Key.Escape }, { "tab", Key.Tab },
            { "shift", Key.LeftShift }, { "lshift", Key.LeftShift }, { "rshift", Key.RightShift }, { "ctrl", Key.LeftCtrl }, { "lctrl", Key.LeftCtrl },
            { "rctrl", Key.RightCtrl }, { "alt", Key.LeftAlt }, { "ralt", Key.RightAlt }, { "backspace", Key.Backspace }, { "delete", Key.Delete },
            { "up", Key.UpArrow }, { "down", Key.DownArrow }, { "left", Key.LeftArrow }, { "right", Key.RightArrow },
            { "home", Key.Home }, { "end", Key.End }, { "pageup", Key.PageUp }, { "pagedown", Key.PageDown },
            { "comma", Key.Comma }, { "dot", Key.Period }, { "slash", Key.Slash }, { "backslash", Key.Backslash }, { "semicolon", Key.Semicolon },
            { "quote", Key.Quote }, { "minus", Key.Minus }, { "equals", Key.Equals }, { "backquote", Key.Backquote },
            { "lbracket", Key.LeftBracket }, { "rbracket", Key.RightBracket },
        };

        public static Key KeyOf(string w)
        {
            if (w.Length == 1)
            {
                char ch = w[0];
                if (ch >= 'a' && ch <= 'z') return Key.A + (ch - 'a');
                if (ch == '0') return Key.Digit0;
                if (ch >= '1' && ch <= '9') return Key.Digit1 + (ch - '1');
            }
            if (KeyWords.TryGetValue(w, out Key k)) return k;
            if (w.Length > 1 && w[0] == 'f' && int.TryParse(w.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= 1 && n <= 12)
                return Key.F1 + (n - 1);
            throw No($"unknown key '{w}'");
        }

        static GamepadButton PadOf(string w)
        {
            switch (w)
            {
                case "a": return GamepadButton.South;
                case "b": return GamepadButton.East;
                case "x": return GamepadButton.West;
                case "y": return GamepadButton.North;
                case "lb": return GamepadButton.LeftShoulder;
                case "rb": return GamepadButton.RightShoulder;
                case "l3": return GamepadButton.LeftStick;
                case "r3": return GamepadButton.RightStick;
                case "start": return GamepadButton.Start;
                case "select": return GamepadButton.Select;
                case "up": return GamepadButton.DpadUp;
                case "down": return GamepadButton.DpadDown;
                case "left": return GamepadButton.DpadLeft;
                case "right": return GamepadButton.DpadRight;
                default: throw No($"unknown controller button '{w}'");
            }
        }
    }
}
