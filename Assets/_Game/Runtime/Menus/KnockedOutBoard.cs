using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>What the knocked-out board says (pure).</summary>
    public static class KnockedOutWords
    {
        /// <summary>Over the faces once he is back (KnockedOutBoard.Stay): a class counts from the next time.</summary>
        public const string ForNext = "For next time: pick a class, or just move";
        /// <summary>The same in a sandbox match, where he changes on the spot (ClassSelect.AtOnce).</summary>
        public const string ForNow = "Pick a class, or just move";

        /// <summary>He wants to play: he walks, hits, jumps or does anything else. onBoard: the mouse is on the board, and its click is a choice. Pure.</summary>
        public static bool Plays(InputFrame f, bool onBoard) =>
            f.MoveX * f.MoveX + f.MoveZ * f.MoveZ > 0.01 || (f.Attack && !onBoard) || f.Ability || f.Interact || f.Terraform || f.Jump || f.Dodge || f.Guard || f.Cancel;

        /// <summary>An enemy this near (u) takes the row away: he needs his health card, and his click belongs to the fight, not to a face under it.</summary>
        public const double EnemyNear = 9;

        /// <summary>He cannot read in peace any more: somebody hurt him (hp: his health when the row began to stay), or an enemy is near. Pure.</summary>
        public static bool Trouble(World w, int me, double hp)
        {
            Actor a = w.Actors[me];
            if (!a.Alive || a.Hp < hp - 1e-6 || a.HitStunTicks > 0) return true;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor o = w.Actors[i];
                if (i == me || !o.Alive || o.Team == a.Team) continue;
                double x = w.X[i] - w.X[me], z = w.Z[i] - w.Z[me];
                if (x * x + z * z < EnemyNear * EnemyNear) return true;
            }
            return false;
        }

        public const string Title = "Knocked out", By = "Knocked out by", Happened = "What happened", BackIn = "You are back in", Pick = "Come back as a different class", Keys = "Press 1 to 6", BackAs = "Back as: ", Now = "Now", Then = "then";

        static readonly string[] Hits =
        {
            "Hit you with a sword", "Hit you with a staff", "Hit you with a pickaxe", "Hit you with a pry bar", "Hit you with a mallet", "Hit you with a lantern",
        };

        public static bool ByFighter(int killer, DamageCause cause) => killer >= 0 && cause != DamageCause.Fall && cause != DamageCause.Crush;
        /// <summary>A fall that an enemy's hit began: that enemy's knock-out (DemoHooks.Edge.cs).</summary>
        public static bool HitThenFell(int killer, DamageCause cause) => cause == DamageCause.Fall && (killer >= 0 || killer == Damage.KaijuSource);
        public static bool ByKaiju(DamageCause cause) => cause == DamageCause.KaijuMelee || cause == DamageCause.KaijuSlam;

        /// <summary>The big line: "Crimson Miner", "The kaiju", or what happened when nobody did it.</summary>
        public static string Who(int killer, DamageCause cause, TeamId team, ClassId cls)
        {
            if (ByFighter(killer, cause) || (HitThenFell(killer, cause) && killer >= 0)) return DemoHudWords.TeamName(team) + " " + KillWords.ClassName(cls);
            if (ByKaiju(cause) || HitThenFell(killer, cause)) return "The kaiju";
            return cause == DamageCause.Fall ? "You jumped off" : cause == DamageCause.Crush ? "Falling stone" : "An accident";
        }

        /// <summary>The small line over it. His own leap is nobody's doing: "Knocked out by" over "You jumped off" was no sentence.</summary>
        public static string Lead(int killer, DamageCause cause) => cause == DamageCause.Fall && !HitThenFell(killer, cause) ? Happened : By;

        /// <summary>The line under it: how.</summary>
        /// <param name="near">hunt 4 (H2): after a leap he comes back beside the spot (DemoHooks.BackBeside); at base when there was no ground for it.</param>
        public static string How(int killer, DamageCause cause, ClassId cls, bool near = true)
        {
            if (cause == DamageCause.KaijuSlam) return "Slammed the ground next to you";
            if (cause == DamageCause.KaijuMelee) return "Hit you with its claws";
            if (HitThenFell(killer, cause)) return "Hit you, then you fell";
            if (cause == DamageCause.Fall) return near ? "You come back near here" : string.Empty;   // hunt 4 (H2): his own leap
            if (cause == DamageCause.Crush) return "A pillar came down on you";
            if (killer < 0) return string.Empty;
            return cause == DamageCause.Explosion ? "Blew you up" : Hits[Mathf.Clamp((int)cls, 0, Hits.Length - 1)];
        }

        /// <summary>The face under the mouse, or the one the keys or a controller are on, by its name and what it does: "Healer: keeps everyone standing".</summary>
        public static string Says(ClassId cls) => Says(cls, KillWords.ClassName(cls));
        public static string Says(ClassId cls, string name)
        {
            return name + ": " + Jobs[(int)cls];
        }

        /// <summary>One word for what each class does, under its face, in class order.</summary>
        /// <summary>The line over the faces: what each class does, in the match's own words (the rack's lines are the loading card's).</summary>
        public static readonly string[] Jobs = { "holds the hill", "feeds the egg", "digs ground away and puts it back", "throws TNT into crowds", "builds bridges and walls", "heals the team" };
        public static readonly string[] Does = { "Holds", "Carries", "Digs", "Blasts", "Builds", "Heals" };

        /// <summary>The word under the number.</summary>
        public static string Unit(int seconds) => seconds == 1 ? "second" : "seconds";
    }

    /// <summary>
    /// The demo build's knocked-out screen, in the lower part so the fight stays in view above it: who did it and how, the
    /// seconds left, whom you are watching, and the six classes to come back as.
    /// </summary>
    public sealed class KnockedOutBoard
    {
        public const float X = 420f, W = 1080f, Y = 560f, ClassY = 826f, RowH = 236f;
        /// <summary>The line over the faces is as long as the keys beside it leave it.</summary>
        public const float PickW = 750f, KeysW = 240f;
        /// <summary>How far it moves left while the demo controls are open on the right.</summary>
        public const float PanelShift = 278f;
        /// <summary>TV size: the board without its title plank, and the class row, stand in the lower third.</summary>
        public const float TvY = 602f, TvClassY = 826f, TvUp = 36f, TvPickUp = 12f, TvFaceUp = 2f, TvNameDown = 2f, TvJobDown = 6f;

        /// <summary>The board is on screen now: the player's own card, under it, rests.</summary>
        public static bool Shown { get; private set; }

        /// <summary>This build says it all on the board, so the old countdown and recap card stay away.</summary>
        public static bool Replaces(bool autopilot) => MenuLook.On && !autopilot;

        readonly RectTransform _root;
        readonly Vector2 _home;
        readonly PictureSlot _face;
        readonly Text _by, _who, _how, _seconds, _unit, _watching;
        readonly List<ClassTile> _tiles = new List<ClassTile>();
        readonly List<Image> _heads = new List<Image>();
        readonly List<string> _headParts = new List<string>();
        readonly List<ButtonSkin> _skins = new List<ButtonSkin>();
        readonly Text _keys;
        readonly RectTransform _pad;
        bool _padShown;
        int _secondsShown = -1, _chosen = -1;
        Text _hillLine;   // hill-watch (KnockedOutBoard.Hill.cs): made the first time the hill has words

        public IReadOnlyList<ClassTile> Tiles => _tiles;
        public string WhoText => _who.text;
        public string HowText => _how.text;
        public string WatchingText => _watching.text;
        public string SecondsText => _seconds.text;
        public ClassId Chosen => (ClassId)_chosen;

        public KnockedOutBoard(RectTransform page, Action<ClassId> pick)
        {
            _bold = MenuLook.Bold;
            _root = MenuUi.Rt(page, "Knocked Out");
            MenuUi.Place(_root, 0f, 0f, HudLayout.RefW, HudLayout.RefH);
            _home = _root.anchoredPosition;

            RectTransform top = Box("Board", X, Y, W, 250f, "board-a");
            bool bold = MenuLook.Bold;
            if (bold) _plank = BoldLook.Flat(_root, "Title Plank", BoldLook.Navy, X + 198f, Y - 82f, 684f, 112f, 30f, 6f, 5f, BoldShape.Lean);
            else
            {
                WoodSprites.Put(_root, "Title Plank", "wood-l", X + 190f, Y - 88f, 700f, 116f);
                MenuLook.Nails(_root, X + 190f, Y - 88f, 700f, 116f);
            }
            _title = DemoHudUi.Words(_root, "Title", MenuLook.Letters, bold ? 100 : 84, MenuLook.Cream, TextAnchor.MiddleCenter, X + W * 0.5f, Y + (bold ? 3f : -4f), 600f, KnockedOutWords.Title, bold ? 0f : -1f);

            _face = new PictureSlot(top, "Face", 36f, 52f, 170f);
            _by = Body(top, "By", 30, TextAnchor.MiddleLeft, 240f, 84f, 560f, KnockedOutWords.By);
            _who = DemoHudUi.Words(top, "Who", MenuLook.Letters, bold ? 72 : 62, MenuLook.Cream, TextAnchor.MiddleLeft, 240f, bold ? 143f : 142f, 562f, "", bold ? 0f : -1f);
            _how = Body(top, "How", 34, TextAnchor.MiddleLeft, 240f, 190f, 562f);
            _watching = Body(top, "Watching", 26, TextAnchor.MiddleLeft, 240f, 228f, 562f);
            _watching.color = bold ? BoldLook.Soft : MenuLook.Heading;

            if (bold)
            {
                BoldLook.Flat(top, "Paper", BoldLook.Gold, W - 250f, 46f, 200f, 182f, 26f, 5f, 5f);
                Paper(top, "Back In", 24, W - 149f, 86f, KnockedOutWords.BackIn);
                _seconds = DemoHudUi.Words(top, "Seconds", CMTokens.Lean, 122, MenuLook.Dark, TextAnchor.MiddleCenter, W - 153f, 182f, 176f, "", 0f);
                _unit = Paper(top, "Unit", 24, W - 153f, 215f, KnockedOutWords.Unit(2));
            }
            else
            {
                WoodSprites.Put(top, "Paper", "paper", W - 262f, 44f, 220f, 186f);
                Paper(top, "Back In", 28, W - 152f, 82f, KnockedOutWords.BackIn);
                _seconds = DemoHudUi.Words(top, "Seconds", CMTokens.Chunky, 112, MenuLook.Dark, TextAnchor.MiddleCenter, W - 152f, 178f, 190f);
                MenuLook.Carve(_seconds, true);
                _unit = Paper(top, "Unit", 28, W - 152f, 214f, KnockedOutWords.Unit(2));
            }

            RectTransform row = Box("Classes", X, ClassY, W, RowH, "board-b");
            _pick = Body(row, "Pick", 30, TextAnchor.MiddleLeft, 36f, 42f, PickW, KnockedOutWords.Pick);
            _keys = Body(row, "Keys", 30, TextAnchor.MiddleRight, W - 36f, 42f, KeysW, KnockedOutWords.Keys);
            // a controller: the cross chooses, A takes it
            _pad = MenuUi.Rt(row, "Pad Keys");
            MenuUi.Place(_pad, W - 236f, 25f, 200f, 34f);
            Glyph(_pad, "Choose", "<Gamepad>/dpad", 0f);
            Body(_pad, "Then", 30, TextAnchor.MiddleCenter, 100f, 17f, 110f, KnockedOutWords.Then);
            Glyph(_pad, "Take", "<Gamepad>/buttonSouth", 166f);
            Device();
            float each = (W - 60f) / ClassIds.All.Count;
            for (int i = 0; i < ClassIds.All.Count; i++) Tile(row, i, 30f + i * each + 5f, 55f, each - 10f, 112f, pick);
            _top = top;
            _row = row;
            TvSpace tv = page.GetComponentInParent<TvSpace>(true);
            if (tv != null && bold) tv.OnLaid(Lay);
        }

        readonly bool _bold;
        readonly BoldShape _plank;
        readonly Text _title, _pick;
        readonly RectTransform _top, _row;
        readonly List<Text> _now = new List<Text>();
        bool _tv;
        int _was = -1;
        /// <summary>The face a controller's ring is on, the one under the mouse (-1: none), and whether the ring or the gold has moved since the board
        /// opened: until then the invitation stands over the faces.</summary>
        int _at = -1, _under = -1;
        bool _ringMoved, _goldMoved, _fresh;

        void At(int i)
        {
            if (_at >= 0 && _at != i) _ringMoved = true;
            _at = i;
            Line();
        }

        void Under(int i)
        {
            _under = i;
            Line();
        }

        /// <summary>The mouse is off a face again. The focus it brought goes back to the gold one, or ENTER would take a class nobody points at.</summary>
        void Left(int i)
        {
            if (_under != i) return;
            Under(-1);
            EventSystem es = EventSystem.current;
            if (!Pad && _chosen >= 0 && i != _chosen && es != null && es.currentSelectedGameObject == _tiles[i].gameObject) _tiles[_chosen].Select();
        }

        /// <summary>Whom the line is about: the face under the mouse, or the one a controller's ring is on; with neither it is the gold one, and never
        /// another (the keys he walks with, still held, moved the words to a class he had not chosen). -1: the invitation.</summary>
        int About() => Pad ? _ringMoved ? _at : -1 : _under >= 0 ? _under : _goldMoved ? _chosen : -1;

        void Line() => HudText.Set(_pick, About() >= 0 ? KnockedOutWords.Says(ClassIds.All[About()]) : _stays ? _atOnce ? KnockedOutWords.ForNow : KnockedOutWords.ForNext : _tv && _chosen >= 0 ? BackAs() : KnockedOutWords.Pick);

        /// <summary>TV size: lower, so the fight is seen over it; the class you were has a word on it (BoldFocus on: and gold is not a choice).</summary>
        void Lay(bool on)
        {
            if (_tv == on) return;
            _tv = on;
            Parts();
            float h = on ? 250f - TvUp : 250f;
            foreach (Transform t in _top)
                if (t.name != "Wood") ((RectTransform)t).anchoredPosition += new Vector2(0f, on ? TvUp : -TvUp);
            MenuUi.Place(_top, X, on ? TvY : Y, W, h);
            BoldLook.FitBox(_top.Find("Wood").GetComponent<BoldShape>(), W - 8f, h - 4f, 4f, 4f);
            MenuUi.Place(_row, X, on ? TvClassY : ClassY, W, RowH);
            _watching.color = on ? BoldLook.Cream : BoldLook.Soft;
            // here the class you were wears a frame: the line over the faces and the words under them make room for it (no lower: the outer 5 % stays empty)
            foreach (Transform t in _row)
            {
                bool over = t == _pick.transform || t == _keys.transform || t == _pad, name = t.name.StartsWith("Name ", StringComparison.Ordinal), job = t.name.StartsWith("Does ", StringComparison.Ordinal);
                float up = over ? TvPickUp : name ? -TvNameDown : job ? -TvJobDown : t.GetComponent<ClassTile>() != null ? TvFaceUp : 0f;
                if (up != 0f) ((RectTransform)t).anchoredPosition += new Vector2(0f, on ? up : -up);
            }
            Line();
            for (int i = 0; i < _skins.Count; i++)
            {
                _skins[i].Use(i == _chosen && !(on && BoldFocus.On) ? "tile-gold" : "tile-stone");
                Paint(i, _tiles[i].HasFocus);
            }
            Now();
        }

        string BackAs() => KnockedOutWords.BackAs + KillWords.ClassName((ClassId)_chosen);

        void Now()
        {
            for (int i = 0; i < _now.Count; i++) DemoHudUi.Show(_now[i], _tv && i == _was);
        }

        static void Glyph(Transform p, string name, string path, float x)
        {
            var k = new DemoKey(p, name);
            k.Set(InputGlyphs.ForPath(path));
            k.At(x, 0f);
        }

        static bool Pad => ControlBindings.ActiveDevice == ControlDevice.Gamepad;

        /// <summary>The keys of the device used last, and the ring of a controller (also on the gold class).</summary>
        void Device()
        {
            _padShown = Pad;
            DemoHudUi.Show(_keys, !_padShown);
            DemoHudUi.Show(_pad, _padShown);
            for (int i = 0; i < _skins.Count; i++) Paint(i, _tiles[i].HasFocus);
            Steps();
            if (_pick != null) Line();
        }

        /// <summary>The cross of a controller goes from face to face. The keyboard has 1 to 6 for that: its steps are the keys he walks with.</summary>
        void Steps()
        {
            foreach (ClassTile t in _tiles)
            {
                Navigation n = t.navigation;
                n.mode = _padShown ? Navigation.Mode.Explicit : Navigation.Mode.None;
                t.navigation = n;
            }
        }

        /// <summary>With the keys the gold one says enough by itself; with a controller the item it is on always has the ring. At TV
        /// size with BoldFocus nothing is gold, so with the keys the ring is on the class you come back as.</summary>
        void Paint(int i, bool on) => _skins[i].Paint(_tv && BoldFocus.On && !Pad ? i == _chosen : on && (Pad || i != _chosen), false, false);

        RectTransform Box(string name, float x, float y, float w, float h, string part)
        {
            RectTransform rt = MenuUi.Rt(_root, name);
            MenuUi.Place(rt, x, y, w, h);
            if (MenuLook.Bold) BoldLook.Box(rt, "Wood", w - 8f, h - 4f, 0f, 0.96f, 4f, 4f);   // the ink ends where the wood's rim did
            else WoodSprites.Put(rt, "Wood", part, 0f, 0f, w, h);
            HudKeepOut.Add(rt);   // the marks on the screen's edge keep off it
            return rt;
        }

        static Text Body(Transform p, string name, int size, TextAnchor a, float x, float y, float w, string s = "") =>
            DemoHudUi.Words(p, name, CMTokens.Ui, size, MenuLook.Cream, a, x, y, w, s, MenuLook.Bold ? 0f : -1f);

        static Text Paper(Transform p, string name, int size, float x, float y, string s) =>
            DemoHudUi.Words(p, name, CMTokens.Ui, size, MenuLook.Dark, TextAnchor.MiddleCenter, x, y, MenuLook.Bold ? 184f : 204f, s, 0f);

        void Tile(RectTransform row, int i, float x, float y, float w, float h, Action<ClassId> pick)
        {
            ClassId cls = ClassIds.All[i];
            VectorShape hit = MenuUi.Shape(row, "Class " + cls, ShapeKind.RoundRect, x, y, w, h, MenuLook.Ink, 8f, true);
            hit.Hidden = true;
            bool bold = MenuLook.Bold;
            ButtonSkin skin = bold ? (ButtonSkin)MatchSkin.DressTile(hit.rectTransform, "tile-stone", 4f, 2f, 2f, 5f, BoldLook.MatchLean, true) : WoodSkin.Dress(hit.rectTransform, "tile-stone");
            Image head = bold ? WoodSprites.Put(hit.transform, "Head", "card-" + UiIcons.Classes[i], 36f, 0f, 110f, 110f)
                : WoodSprites.Put(hit.transform, "Head", ClassRack.Head(cls), w * 0.5f - 38f, 9f, 80f, 95f);
            _heads.Add(head);
            _headParts.Add(bold ? "card-" + UiIcons.Classes[i] : ClassRack.Head(cls));
            Text number = DemoHudUi.Words(hit.transform, "Number", MenuLook.Letters, bold ? 54 : 44, MenuLook.Cream, TextAnchor.MiddleCenter, bold ? 26f : 24f, bold ? 101f : 98f, 48f, (i + 1).ToString());
            if (bold) BoldLook.OnPicture(number, 4.5f);
            skin.Carry(head.rectTransform);
            skin.Carry(number.rectTransform);
            DemoHudUi.Words(row, "Name " + cls, MenuLook.Letters, 28, MenuLook.Cream, TextAnchor.MiddleCenter, x + w * 0.5f, y + h + 25f, w + 9f, KillWords.ClassName(cls), bold ? 0f : -1f);
            Body(row, "Does " + cls, 24, TextAnchor.MiddleCenter, x + w * 0.5f, y + h + 54f, w + 8f, KnockedOutWords.Does[i]).color = bold ? BoldLook.Soft : MenuLook.Heading;
            Text now = DemoHudUi.Words(hit.transform, "Now", CMTokens.Ui, 28, BoldLook.Gold.Face, TextAnchor.MiddleRight, w - 14f, 18f, 90f, KnockedOutWords.Now, 0f);
            if (bold) BoldLook.OnPicture(now, 4f);
            DemoHudUi.Show(now, false);
            _now.Add(now);
            ClassTile t = hit.gameObject.AddComponent<ClassTile>();
            t.transition = Selectable.Transition.None;
            t.targetGraphic = hit;
            t.Class = cls;
            t.Painted = on => { Paint(i, on); if (on) At(i); };
            t.Pointed = () => Under(i);
            t.Unpointed = () => Left(i);
            t.Submitted = () => pick(cls);
            _tiles.Add(t);
            _skins.Add(skin);
        }

        bool _stays, _atOnce;

        /// <summary>He stands in the match again and the row only stays (ClassSelect.Staying), and one of its faces has the focus.</summary>
        public static bool Standing { get; internal set; }
        public static bool FaceChosen { get; internal set; }

        /// <summary>He is back and has not read the classes yet: their row stays, who did it and the seconds go.</summary>
        public void Stay()
        {
            _stays = true;
            Parts();
            Line();
        }

        void Parts()
        {
            _top.gameObject.SetActive(!_stays);
            _title.gameObject.SetActive(!_stays && !_tv);
            if (_plank != null) _plank.gameObject.SetActive(!_stays && !_tv);
            else
                foreach (Transform t in _root)
                    if (t != _top && t != _row) t.gameObject.SetActive(!_stays);   // the older look: the plank and its nails
        }

        /// <summary>me is waiting to come back: who did it, from what the match itself recorded.</summary>
        public void Open(World w, int me)
        {
            Actor a = w.Actors[me];
            for (int i = 0; i < _heads.Count; i++) WoodSprites.Set(_heads[i], WoodSprites.For(_headParts[i], a.Team));   // he comes back on his own team
            int by = a.LastAttacker;
            DamageCause cause = a.LastCause;
            bool fell = KnockedOutWords.HitThenFell(by, cause);
            bool fighter = (KnockedOutWords.ByFighter(by, cause) || (fell && by >= 0)) && by < w.ActorCount;
            if (!fighter && by >= 0) by = -1;
            TeamId team = fighter ? w.Actors[by].Team : a.Team;
            ClassId cls = fighter ? w.Actors[by].Cls : a.Cls;
            HudText.Set(_by, KnockedOutWords.Lead(by, cause));
            HudText.Set(_who, KnockedOutWords.Who(by, cause, team, cls));
            HudText.Set(_how, KnockedOutWords.How(by, cause, cls, DemoHooks.BackBeside(w, me)));
            _who.color = fighter ? CMTokens.ParseHex(team == TeamId.Azure ? "#8CE8FF" : "#FF8C8C") : MenuLook.Heading;
            if (KnockedOutWords.ByKaiju(cause) || (fell && !fighter)) _face.Show(PictureSlot.PlainStone, PictureSlot.KaijuIcon(w.Kaiju.State), PictureSlot.ForKaiju(w.Kaiju.State));
            else _face.Show(fighter ? PictureSlot.Stone(team) : PictureSlot.PlainStone, UiIcons.Portrait[(int)cls, (int)team], PictureSlot.ForClass(cls, team));
            Shown = true;
            _stays = false;
            _atOnce = DemoHooks.On(w);
            Parts();
            _was = (int)a.Cls;
            _at = _under = -1;
            _ringMoved = _goldMoved = false;
            _fresh = true;
            Steps();
            Line();
            Now();
        }

        public void Close() => Shown = false;

        /// <summary>Every frame while it is up; nothing is rebuilt unless it changed.</summary>
        public void Tick(double respawnIn, ClassId next, string watching, bool panel)
        {
            int s = Mathf.Max(1, Mathf.CeilToInt((float)respawnIn));
            if (s != _secondsShown)
            {
                _secondsShown = s;
                HudText.Set(_seconds, NumberCache.Int(s));
                HudText.Set(_unit, KnockedOutWords.Unit(s));
            }
            HudText.Set(_watching, watching);
            KnockedOutHillLine.Show(ref _hillLine, _watching);   // hill-watch: the hill's line (nothing with the switch off)
            Vector2 at = _home + new Vector2(panel ? -PanelShift : 0f, 0f);
            if (_root.anchoredPosition != at) _root.anchoredPosition = at;
            if (_padShown != Pad) Device();
            Choose(next);
        }

        void Choose(ClassId cls)
        {
            bool first = _fresh;
            _fresh = false;
            if ((int)cls == _chosen) return;
            _chosen = (int)cls;
            _goldMoved = !first;
            for (int i = 0; i < _skins.Count; i++)
            {
                _skins[i].Use(i == _chosen && !(_tv && BoldFocus.On) ? "tile-gold" : "tile-stone");
                Paint(i, _tiles[i].HasFocus);
            }
            Line();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => Shown = Standing = FaceChosen = false;
    }
}
