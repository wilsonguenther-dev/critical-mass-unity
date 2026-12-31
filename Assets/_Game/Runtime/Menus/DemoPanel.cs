using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>
    /// DEMO CONTROLS (F1, or the pause menu's line of the same name), in a sandbox match only. The match keeps running behind it: the panel never sets Paused, so a command
    /// lands on the next tick and its result shows at once. This is the plain shell: rows come from DemoPanelRows, so
    /// restyling means replacing DemoPanelGui and nothing else.
    /// </summary>
    [GameOverlay(Order = 97, Scope = OverlayScope.MatchOnly)]
    public sealed class DemoPanel : MonoBehaviour
    {
        /// <summary>The panel is on screen in this match.</summary>
        public static bool IsOpen { get; private set; }

        /// <summary>The match on screen is a sandbox match, so F1 belongs to this panel and not to the debug box.</summary>
        public static bool OwnsF1 { get; private set; }

        readonly DemoPanelContext _context = new DemoPanelContext();
        HumanInputSource _input;
        DemoPanelGui _gui;

        void Start()
        {
            var driver = GetComponent<SimDriverBehaviour>();
            World w = driver != null ? driver.World : null;
            if (w == null || !DemoHooks.On(w))
            {
                enabled = false;
                return;
            }
            _context.Driver = driver;
            _context.World = w;
            _input = GetComponent<HumanInputSource>();
            DemoPanelRows.Build();
            _gui = gameObject.AddComponent<DemoPanelGui>();
            _gui.Context = _context;
            _gui.Close = () => SetOpen(false);
            OwnsF1 = true;
            SetOpen(false);
        }

        void Update()
        {
            // Under the pause menu nothing ticks, so a button would seem dead: the panel steps aside until the match resumes.
            bool paused = _input != null && _input.State.Paused;
            Keyboard kb = Keyboard.current;
            if (!paused && kb != null && kb.f1Key.wasPressedThisFrame) SetOpen(!IsOpen);
            _gui.enabled = IsOpen && !paused;
        }

        public void SetOpen(bool open)
        {
            if (_gui == null) return;
            IsOpen = open;
            _gui.enabled = open;
        }

        void OnDestroy()
        {
            if (_gui == null) return;   // a normal match: never owned the statics
            IsOpen = false;
            OwnsF1 = false;
        }

        /// <summary>SimDriverBehaviour, on the player's frame each tick: with the panel open the two mouse buttons work the panel,
        /// so they never swing or cast. Everything on the keyboard still plays.</summary>
        public static void KeepMouseOffTheFight(InputFrame frame)
        {
            if (!IsOpen) return;
            frame.Attack = false;
            frame.Ability = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            IsOpen = false;
            OwnsF1 = false;
        }
    }

    /// <summary>Draws the rows. Its own component, enabled only while the panel is open, so a closed panel costs nothing.</summary>
    public sealed class DemoPanelGui : MonoBehaviour
    {
        const float Width = 380f, Margin = 16f, DesignHeight = 1080f;

        public DemoPanelContext Context;
        public System.Action Close;

        GUIStyle _box, _title, _section, _text, _button;
        Vector2 _scroll;

        void OnGUI()
        {
            if (Context == null || Context.World == null) return;
            Styles();
            float scale = Mathf.Max(0.5f, Screen.height / DesignHeight);
            Matrix4x4 before = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float x = Screen.width / scale - Width - Margin;
            GUILayout.BeginArea(new Rect(x, Margin, Width, DesignHeight - 2f * Margin), _box);

            GUILayout.BeginHorizontal();
            GUILayout.Label(PauseMenu.DemoControls, _title);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("CLOSE (F1)", _button, GUILayout.ExpandWidth(false))) Close?.Invoke();
            GUILayout.EndHorizontal();

            _scroll = GUILayout.BeginScrollView(_scroll);
            string section = null;
            for (int i = 0; i < DemoPanelRows.All.Count; i++)
            {
                DemoPanelRow row = DemoPanelRows.All[i];
                if (row.Section != section)
                {
                    section = row.Section;
                    GUILayout.Label(section ?? string.Empty, _section);
                }
                Row(row);
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            GUI.matrix = before;
        }

        void Row(DemoPanelRow row)
        {
            if (row.Text != null) GUILayout.Label(row.Text(Context) ?? string.Empty, _text);
            if (row.Buttons == null || row.Buttons.Length == 0) return;
            GUILayout.BeginHorizontal();
            for (int i = 0; i < row.Buttons.Length; i++)
            {
                DemoPanelButton b = row.Buttons[i];
                GUI.enabled = b.Enabled == null || b.Enabled(Context);
                if (GUILayout.Button(b.Label(Context), _button)) b.Press?.Invoke(Context);
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        void Styles()
        {
            if (_box != null) return;
            _box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(16, 16, 14, 14) };
            _title = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
            _section = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, margin = new RectOffset(4, 4, 16, 2) };
            _text = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 18, padding = new RectOffset(10, 10, 8, 8) };
        }
    }
}
