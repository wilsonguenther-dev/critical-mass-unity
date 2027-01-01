using System.Collections.Generic;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>
    /// A tile (cut stone, or a leaning plate in the bold look) with a picture in it. The picture is found by its file name in Resources/UI/Menu, so a new one is
    /// dropped in without touching code: any square PNG, with or without its own background. The first name that has a file is
    /// shown; with none of them, the game's own icon.
    /// <para>Names: portrait-(class)-(azure|crimson), else portrait-(class); portrait-hill;
    /// portrait-kaiju-(azure|crimson|wild|none|egg).</para>
    /// </summary>
    public sealed class PictureSlot
    {
        const float Inset = 8f;
        static readonly Dictionary<string, Texture2D> Files = new Dictionary<string, Texture2D>();

        readonly RawImage _picture;
        readonly Image _tile;
        readonly BoldShape _plate;
        readonly BoldFace _face;
        /// <summary>On the knocked-out page: the leaning tile cuts the picture off at its own edge.</summary>
        readonly bool _cut;
        readonly float _size;

        /// <summary>The file or icon on show (tests).</summary>
        public string Shown { get; private set; }

        public PictureSlot(Transform parent, string name, float x, float y, float size)
        {
            _size = size;
            _cut = MenuLook.InMatch;
            if (_cut) _plate = BoldLook.Flat(parent, name + " Tile", MatchSkin.TilePaint, x + 6f, y + 6f, size - 12f, size - 12f, 0f, 5f, 0f);
            else if (MenuLook.Bold) _plate = BoldLook.Plate(parent, name + " Tile", BoldLook.Pointed, x, y, size, size, 0f, 18f, 4f);
            else _tile = WoodSprites.Put(parent, name + " Tile", "tile-stone", x, y, size, size);
            RectTransform rt = MenuUi.Rt(parent, name);
            MenuUi.Place(rt, x + Inset, y + Inset, size - 2f * Inset, size - 2f * Inset);
            _picture = rt.gameObject.AddComponent<RawImage>();
            _picture.raycastTarget = false;
            if (_plate == null) return;
            RectTransform face = MenuUi.Rt(parent, name + " Face");
            if (_cut) MenuUi.Place(face, x + 6f, y + 6f, size - 12f, size - 12f);
            else MenuUi.Place(face, x + 2f, y + 2f, size - 4f, size - 4f);
            _face = face.gameObject.AddComponent<BoldFace>();
            _face.raycastTarget = false;
            _face.enabled = false;
            if (!_cut) return;
            _face.Chip = 0f;
            _face.Slope = BoldLook.MatchLean;
        }

        /// <summary>The bold look: the head of the class's own still, so a class has one picture.</summary>
        public void ShowHead(TeamId team, ClassId c)
        {
            Show(Stone(team), UiIcons.Portrait[(int)c, (int)team], BoldLook.Figure(c, team));
            if (Shown != BoldLook.Figure(c, team)) return;   // no still: the game's icon is up
            _picture.enabled = false;
            _face.Show(_picture.texture, BoldLook.HeadOf(c));
        }

        /// <summary>The stone in a team's colour.</summary>
        public static Color Stone(TeamId t) => t == TeamId.Azure ? CMTokens.ParseHex("#4FC3D6") : CMTokens.ParseHex("#F0696C");

        public static readonly Color PlainStone = Color.white;

        public static string[] ForClass(ClassId c, TeamId t)
        {
            string cls = "portrait-" + UiIcons.Classes[Mathf.Clamp((int)c, 0, UiIcons.Classes.Length - 1)];
            return new[] { cls + "-" + UiIcons.Teams[(int)t], cls };
        }

        public static string ForKaiju(KaijuState k) => ForKaiju(k, false);
        /// <summary>purple: the corruption has turned the egg (NewKaijuEgg.Purple).</summary>
        public static string ForKaiju(KaijuState k, bool purple) => "portrait-kaiju-" + (k == KaijuState.Azure ? "azure" : k == KaijuState.Crimson ? "crimson"
            : k == KaijuState.Berserk ? "wild" : k == KaijuState.Egg ? purple ? "egg-corrupt" : "egg" : "none");

        public static string KaijuIcon(KaijuState k) => KaijuIcon(k, false);
        public static string KaijuIcon(KaijuState k, bool purple) => k == KaijuState.Egg ? UiIcons.EggFor(UiIcons.Egg, purple)
            : UiIcons.Adult[k == KaijuState.Azure ? 1 : k == KaijuState.Crimson ? 2 : k == KaijuState.Berserk ? 3 : 0];

        public void Show(Color stone, string icon, params string[] files)
        {
            if (_plate != null)
            {
                _plate.Paint = stone == Stone(TeamId.Azure) ? BoldLook.Azure : stone == Stone(TeamId.Crimson) ? BoldLook.Crimson : _cut ? MatchSkin.TilePaint : BoldLook.Pointed;
                _plate.Shadow = false;
                _plate.SetVerticesDirty();
            }
            else _tile.color = stone;
            if (_face != null) _face.enabled = false;
            Texture2D t = null;
            bool file = false;
            Shown = icon;
            foreach (string f in files)
            {
                t = File(f);
                if (t == null) continue;
                Shown = f;
                file = true;
                break;
            }
            if (t == null) t = UiIcons.Get(icon, 4);
            _picture.texture = t;
            _picture.enabled = t != null;
            if (t == null) return;
            if (_cut && file)
            {
                _picture.enabled = false;
                _face.Show(t, new Vector3(0.5f, 0.488f, 0.952f));
                return;
            }
            // the whole picture, in its own proportions
            float k = (_size - 2f * Inset) / Mathf.Max(t.width, t.height), w = t.width * k, h = t.height * k;
            RectTransform rt = _picture.rectTransform;
            Vector2 mid = rt.anchoredPosition + new Vector2((0.5f - rt.pivot.x) * rt.sizeDelta.x, (0.5f - rt.pivot.y) * rt.sizeDelta.y);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = mid + new Vector2((rt.pivot.x - 0.5f) * w, (rt.pivot.y - 0.5f) * h);
        }

        internal static void Forget() => Files.Clear();

        static Texture2D File(string name)
        {
            if (!Files.TryGetValue(name, out Texture2D t)) Files[name] = t = BoldLook.Load(name);
            return t;
        }
    }
}
