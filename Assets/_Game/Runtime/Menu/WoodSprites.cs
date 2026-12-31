using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menu
{
    /// <summary>
    /// The painted menu parts: hewn planks, cut stone, paper, rope and iron. The pictures are Resources/UI/Menu, written by
    /// tools/art/menu_parts/export.py, which also prints this table. A part is a body with room around it for its side, its
    /// shadow and its outline; planks and boards stretch between fixed ends.
    /// </summary>
    public static class WoodSprites
    {
        public const string Folder = "UI/Menu/";

        /// <summary>Body size, the room round it (left, top, right, bottom) and the fixed ends inside it, in 1920x1080 px.</summary>
        public readonly struct Part
        {
            public readonly float W, H, L, T, R, B, EndL, EndT, EndR, EndB;

            public Part(float w, float h, float l, float t, float r, float b, float endL, float endT, float endR, float endB)
            {
                W = w; H = h; L = l; T = t; R = r; B = b; EndL = endL; EndT = endT; EndR = endR; EndB = endB;
            }

            public bool Stretches => EndL + EndT + EndR + EndB > 0f;
        }

        public static readonly Dictionary<string, Part> Parts = new Dictionary<string, Part>
        {
            { "wood-l", new Part(330, 120, 8, 8, 16, 34, 48, 22, 48, 22) },
            { "wood-l-on", new Part(330, 120, 8, 8, 16, 34, 48, 22, 48, 22) },
            { "wood-l-down", new Part(330, 120, 8, 8, 16, 34, 48, 22, 48, 22) },
            { "wood-l-rest", new Part(330, 120, 8, 8, 16, 34, 48, 22, 48, 22) },
            { "gold-l", new Part(330, 120, 8, 8, 16, 34, 48, 22, 48, 22) },
            { "gold-l-on", new Part(330, 120, 8, 8, 16, 34, 48, 22, 48, 22) },
            { "gold-l-down", new Part(330, 120, 8, 8, 16, 34, 48, 22, 48, 22) },
            { "wood-m", new Part(330, 84, 8, 8, 16, 31, 44, 20, 44, 20) },
            { "wood-m-on", new Part(330, 84, 8, 8, 16, 31, 44, 20, 44, 20) },
            { "wood-m-down", new Part(330, 84, 8, 8, 16, 31, 44, 20, 44, 20) },
            { "wood-m-rest", new Part(330, 84, 8, 8, 16, 31, 44, 20, 44, 20) },
            { "gold-m", new Part(330, 84, 8, 8, 16, 31, 44, 20, 44, 20) },
            { "gold-m-on", new Part(330, 84, 8, 8, 16, 31, 44, 20, 44, 20) },
            { "gold-m-down", new Part(330, 84, 8, 8, 16, 31, 44, 20, 44, 20) },
            { "wood-s", new Part(180, 54, 8, 8, 16, 28, 26, 16, 26, 16) },
            { "wood-s-on", new Part(180, 54, 8, 8, 16, 28, 26, 16, 26, 16) },
            { "wood-s-down", new Part(180, 54, 8, 8, 16, 28, 26, 16, 26, 16) },
            { "wood-s-rest", new Part(180, 54, 8, 8, 16, 28, 26, 16, 26, 16) },
            { "gold-s", new Part(180, 54, 8, 8, 16, 28, 26, 16, 26, 16) },
            { "gold-s-on", new Part(180, 54, 8, 8, 16, 28, 26, 16, 26, 16) },
            { "gold-s-down", new Part(180, 54, 8, 8, 16, 28, 26, 16, 26, 16) },
            { "red-s", new Part(72, 62, 8, 8, 16, 26, 0, 0, 0, 0) },
            { "red-s-on", new Part(72, 62, 8, 8, 16, 26, 0, 0, 0, 0) },
            { "red-s-down", new Part(72, 62, 8, 8, 16, 26, 0, 0, 0, 0) },
            { "sign-a", new Part(450, 78, 8, 8, 28, 31, 0, 0, 0, 0) },
            { "sign-b", new Part(450, 78, 8, 8, 28, 31, 0, 0, 0, 0) },
            { "sign-play", new Part(560, 136, 8, 16, 32, 40, 0, 0, 0, 0) },
            { "sign-a-on", new Part(450, 78, 8, 8, 28, 31, 0, 0, 0, 0) },
            { "sign-b-on", new Part(450, 78, 8, 8, 28, 31, 0, 0, 0, 0) },
            { "sign-play-on", new Part(560, 136, 8, 16, 32, 40, 0, 0, 0, 0) },
            { "sign-a-down", new Part(450, 78, 8, 8, 28, 31, 0, 0, 0, 0) },
            { "sign-b-down", new Part(450, 78, 8, 8, 28, 31, 0, 0, 0, 0) },
            { "sign-play-down", new Part(560, 136, 8, 16, 32, 40, 0, 0, 0, 0) },
            { "board-a", new Part(480, 134, 8, 8, 16, 32, 40, 20, 40, 20) },
            { "board-b", new Part(480, 134, 8, 8, 16, 32, 40, 20, 40, 20) },
            { "panel", new Part(560, 700, 8, 8, 14, 30, 60, 60, 60, 60) },
            { "rail", new Part(600, 48, 8, 8, 16, 28, 40, 14, 40, 14) },
            { "post", new Part(74, 600, 8, 8, 8, 10, 0, 40, 0, 40) },
            { "post-thin", new Part(46, 600, 8, 8, 9, 10, 0, 40, 0, 40) },
            { "iron", new Part(40, 330, 8, 8, 9, 10, 0, 30, 0, 30) },
            { "nail", new Part(20, 20, 2, 2, 2, 2, 0, 0, 0, 0) },
            { "knot", new Part(40, 34, 20, 20, 21, 21, 0, 0, 0, 0) },
            { "knot-wide", new Part(92, 30, 20, 20, 20, 22, 0, 0, 0, 0) },
            { "rope", new Part(16, 152, 8, 0, 9, 1, 0, 0, 0, 0) },
            { "tile-stone", new Part(150, 90, 8, 8, 10, 16, 24, 22, 24, 22) },
            { "tile-gold", new Part(150, 90, 8, 8, 10, 16, 24, 22, 24, 22) },
            { "tile-dark", new Part(150, 90, 8, 8, 10, 16, 24, 22, 24, 22) },
            { "tile-red", new Part(150, 90, 8, 8, 10, 16, 24, 22, 24, 22) },
            { "slab", new Part(300, 120, 8, 8, 16, 34, 40, 34, 40, 34) },
            { "plinth-a", new Part(276, 46, 12, 46, 18, 31, 0, 0, 0, 0) },
            { "plinth-b", new Part(276, 46, 12, 46, 18, 31, 0, 0, 0, 0) },
            { "paper", new Part(276, 86, 8, 8, 13, 20, 30, 20, 30, 20) },
            { "ring", new Part(120, 90, 6, 6, 6, 6, 28, 28, 28, 28) },
            { "banner", new Part(250, 499, 8, 8, 9, 9, 0, 0, 0, 0) },
            { "banner-on", new Part(250, 499, 8, 8, 9, 9, 0, 0, 0, 0) },
            { "mark-plus", new Part(24, 24, 9, 9, 9, 9, 0, 0, 0, 0) },
            { "mark-minus", new Part(24, 24, 9, 9, 9, 9, 0, 0, 0, 0) },
            { "mark-close", new Part(28, 28, 9, 9, 11, 11, 0, 0, 0, 0) },
            { "figure-warrior", new Part(412, 478, 6, 6, 14, 20, 0, 0, 0, 0) },
            { "head-warrior", new Part(62, 74, 1, 1, 3, 3, 0, 0, 0, 0) },
            { "face-warrior", new Part(62, 52, 1, 1, 3, 1, 0, 0, 0, 0) },
            { "figure-farmer", new Part(334, 478, 6, 6, 14, 20, 0, 0, 0, 0) },
            { "head-farmer", new Part(62, 74, 1, 1, 3, 3, 0, 0, 0, 0) },
            { "face-farmer", new Part(62, 52, 1, 1, 3, 1, 0, 0, 0, 0) },
            { "figure-miner", new Part(390, 478, 6, 6, 15, 20, 0, 0, 0, 0) },
            { "head-miner", new Part(62, 74, 1, 1, 3, 3, 0, 0, 0, 0) },
            { "face-miner", new Part(62, 52, 1, 1, 3, 1, 0, 0, 0, 0) },
            { "figure-demolitions", new Part(373, 478, 6, 6, 14, 20, 0, 0, 0, 0) },
            { "head-demolitions", new Part(62, 74, 1, 1, 3, 3, 0, 0, 0, 0) },
            { "face-demolitions", new Part(62, 52, 1, 1, 3, 1, 0, 0, 0, 0) },
            { "figure-builder", new Part(448, 478, 6, 6, 14, 20, 0, 0, 0, 0) },
            { "head-builder", new Part(62, 74, 1, 1, 3, 3, 0, 0, 0, 0) },
            { "face-builder", new Part(62, 52, 1, 1, 3, 1, 0, 0, 0, 0) },
            { "figure-healer", new Part(445, 478, 6, 6, 14, 20, 0, 0, 0, 0) },
            { "head-healer", new Part(62, 74, 1, 1, 3, 3, 0, 0, 0, 0) },
            { "face-healer", new Part(62, 52, 1, 1, 3, 1, 0, 0, 0, 0) },
            // the match screen
            { "hud-tray", new Part(240, 120, 12, 12, 12, 12, 30, 30, 30, 30) },
            { "hud-tray-hot", new Part(240, 120, 12, 12, 12, 12, 30, 30, 30, 30) },
            { "hud-tray-ice", new Part(240, 120, 12, 12, 12, 12, 30, 30, 30, 30) },
            { "hud-key", new Part(40, 33, 4, 4, 4, 8, 12, 10, 12, 10) },
            { "hud-mouse-l", new Part(28, 39, 4, 4, 4, 5, 0, 0, 0, 0) },
            { "hud-mouse-r", new Part(28, 39, 4, 4, 4, 5, 0, 0, 0, 0) },
            { "hud-you", new Part(76, 49, 5, 5, 6, 6, 0, 0, 0, 0) },
            { "hud-flake", new Part(44, 44, 2, 2, 2, 2, 0, 0, 0, 0) },
            { "card-warrior", new Part(102, 102, 1, 1, 2, 2, 0, 0, 0, 0) },
            { "card-farmer", new Part(102, 102, 1, 1, 2, 2, 0, 0, 0, 0) },
            { "card-miner", new Part(102, 102, 1, 1, 2, 2, 0, 0, 0, 0) },
            { "card-demolitions", new Part(102, 102, 1, 1, 2, 2, 0, 0, 0, 0) },
            { "card-builder", new Part(102, 102, 1, 1, 2, 2, 0, 0, 0, 0) },
            { "card-healer", new Part(102, 102, 1, 1, 2, 2, 0, 0, 0, 0) },
            // the Crimson Miner: the same four with his crystals in red (For)
            { "figure-miner-crimson", new Part(390, 478, 6, 6, 15, 20, 0, 0, 0, 0) },
            { "head-miner-crimson", new Part(62, 74, 1, 1, 3, 3, 0, 0, 0, 0) },
            { "face-miner-crimson", new Part(62, 52, 1, 1, 3, 1, 0, 0, 0, 0) },
            { "card-miner-crimson", new Part(102, 102, 1, 1, 2, 2, 0, 0, 0, 0) },
        };

        /// <summary>The full-screen pictures behind the menus (16:9; wider and taller screens crop them).</summary>
        public static readonly string[] Backdrops = { "bg-main", "bg-classes", "bg-pause", "bg-wall" };

        static readonly Dictionary<string, Sprite> Loaded = new Dictionary<string, Sprite>();

        /// <summary>Another set of pictures is in use (NewMenuPictures).</summary>
        internal static void Forget() => Loaded.Clear();

        /// <summary>A fighter's picture for his team. Both teams share one, but the Miner's blue crystals are Azure's colour, so
        /// Crimson has its own of him (tools/art/crystal_red.py, by the rule the model follows in the match).</summary>
        public static string For(string part, CriticalMass.Sim.Config.TeamId team) =>
            team != CriticalMass.Sim.Config.TeamId.Crimson ? part
            : part == "card-miner" ? "card-miner-crimson" : part == "head-miner" ? "head-miner-crimson"
            : part == "face-miner" ? "face-miner-crimson" : part == "figure-miner" ? "figure-miner-crimson" : part;

        /// <summary>The part's sprite, or null when its picture is missing.</summary>
        public static Sprite Get(string name)
        {
            if (Loaded.TryGetValue(name, out Sprite s) && s != null) return s;
            Texture2D tex = Parts.TryGetValue(name, out Part p) ? Resources.Load<Texture2D>(NewMenuPictures.Path(Folder, name)) : null;
            if (tex == null) return null;
            float k = tex.width / (p.L + p.W + p.R);   // texture pixels per design pixel
            var border = p.Stretches ? new Vector4(p.L + p.EndL, p.B + p.EndB, p.R + p.EndR, p.T + p.EndT) * k : Vector4.zero;
            s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f * k, 0, SpriteMeshType.FullRect, border);
            s.name = name;
            Loaded[name] = s;
            return s;
        }

        /// <summary>Puts a part's body at (x, y) from the parent's top-left; no size = its own size. Never catches the mouse.</summary>
        public static Image Put(Transform parent, string name, string part, float x, float y, float w = 0f, float h = 0f)
        {
            Part p = Parts[part];
            if (w <= 0f) w = p.W;
            if (h <= 0f) h = p.H;
            // a picture shown smaller than it was painted keeps its room in proportion
            float kx = p.Stretches ? 1f : w / p.W, ky = p.Stretches ? 1f : h / p.H;
            RectTransform rt = MenuUi.Rt(parent, name);
            MenuUi.Place(rt, x - p.L * kx, y - p.T * ky, w + (p.L + p.R) * kx, h + (p.T + p.B) * ky);
            Image i = rt.gameObject.AddComponent<Image>();
            i.raycastTarget = false;
            Set(i, part);
            return i;
        }

        public static void Set(Image i, string part)
        {
            Sprite s = Get(part);
            if (i.sprite == s && i.enabled == (s != null)) return;
            i.sprite = s;
            i.enabled = s != null;   // an Image with no sprite is a white box
            i.type = Parts[part].Stretches ? Image.Type.Sliced : Image.Type.Simple;
        }

        /// <summary>Keeps a part's body on the parent's whole rect, moved down by <paramref name="down"/> px and grown by <paramref name="grow"/>.</summary>
        public static void Cover(Image i, string part, float down, float grow = 0f)
        {
            Part p = Parts[part];
            RectTransform rt = i.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(-p.L - grow, -p.B - grow - down);
            rt.offsetMax = new Vector2(p.R + grow, p.T + grow - down);
        }

        /// <summary>The back board of the pause menu: dark planks one above the other. Its buttons cover the seams.</summary>
        public static void Board(Transform parent, float x, float y, float w, float h)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(h / 139f));
            float each = h / n;
            for (int i = 0; i < n; i++) Put(parent, "Board " + i, i % 2 == 0 ? "board-a" : "board-b", x, y + i * each, w, each - 5f);
        }

        /// <summary>A picture that always covers the whole screen; it catches the mouse, so nothing behind it reacts.</summary>
        public static RawImage Backdrop(Transform canvasRoot, string name)
        {
            RectTransform rt = MenuUi.Rt(canvasRoot, "Backdrop " + name);
            RawImage i = rt.gameObject.AddComponent<RawImage>();
            i.texture = Resources.Load<Texture2D>(Folder + name);
            if (i.texture == null) i.color = MenuLook.Ink;
            i.raycastTarget = true;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            AspectRatioFitter f = rt.gameObject.AddComponent<AspectRatioFitter>();
            f.aspectRatio = 16f / 9f;
            f.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            return i;
        }
    }
}
