using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View.Demo;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>
    /// hill-watch (HillWatch, off by default): the hill's line on the knocked-out board, where the "Watching" line is, a size larger so it
    /// reads from a sofa. The two never show together: the "Watching" line is empty while the picture is at the hill. The words are made
    /// the first time there are any, so with the switch off the board is exactly as it was. Nothing here touches the class row.
    /// </summary>
    public static class KnockedOutHillLine
    {
        /// <summary>Letter size, left end, baseline and width on the board's upper box (the "Watching" line: 26 at 228, 562 wide).</summary>
        public const int Size = 32, WatchingSize = 26;
        public const float X = 240f, Y = 230f, W = 580f, WatchingY = 228f, WatchingW = 562f;

        /// <summary>Every frame the board is up: the hill's line, or nothing.</summary>
        public static void Show(ref Text line, Text watching)
        {
            string s = HillWatch.Line;
            if (line == null)
            {
                if (s.Length == 0) return;
                line = Make(watching);
            }
            HudText.Set(line, s);
            DemoHudUi.Show(line, s.Length > 0);
        }

        static Text Make(Text watching)
        {
            Color c = MenuLook.Bold ? BoldLook.Cream : MenuLook.Cream;
            Text t = DemoHudUi.Words(watching.transform.parent, "Hill Line", CMTokens.Ui, Size, c, TextAnchor.MiddleLeft, X, Y, W, "", MenuLook.Bold ? 0f : -1f);
            // At TV size the board lifts every line of its upper box (KnockedOutBoard.Lay); take the same lift from the "Watching" line.
            DemoHudUi.At(t, CMTokens.Ui, WatchingSize, X, WatchingY, WatchingW);
            Vector2 lift = watching.rectTransform.anchoredPosition - t.rectTransform.anchoredPosition;
            DemoHudUi.At(t, CMTokens.Ui, Size, X, Y, W);
            t.rectTransform.anchoredPosition += lift;
            return t;
        }
    }
}
