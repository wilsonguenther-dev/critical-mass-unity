namespace CriticalMass.Runtime.Input
{
    /// <summary>Who owns the shared controls right now (2026-11-12, UI rough spots).</summary>
    public enum InputContextKind { Play = 0, MapOpen = 1, Spectating = 2, PadBoard = 3 }

    /// <summary>
    /// One rule for the controls several actions share, resolved by context instead of firing everything at once
    /// (integration batch 2, known defect 6):
    /// <para>Controller d-pad: in play it is Map (up), Ping (left), HUD cursor (down) and Minimap zoom (right); while
    /// spectating it belongs to the spectator's objective jumps (Hill, Shrine, bases), so the HUD's d-pad actions wait
    /// (their keyboard keys M, G, Left Alt, N still work).</para>
    /// <para>Mouse wheel (and the bumpers that share its action): in play it switches the Miner's dig / place mode; with the
    /// full map open it zooms the map only; while spectating it zooms the spectator camera only.</para>
    /// <para>With Camera/ViewZoom on, the wheel in play zooms the view from above, for every class but the Builder, whose tools are on it.</para>
    /// <para>Demo build: while a controller walks the demo controls or the six classes of the knocked-out board (PadBoard), the
    /// d-pad and the bumpers belong to that board.</para>
    /// Pure functions of the context, so EditMode tests pin every pair.
    /// </summary>
    public static class InputContext
    {
        public static InputContextKind Resolve(bool mapOpen, bool spectating) =>
            spectating ? InputContextKind.Spectating : mapOpen ? InputContextKind.MapOpen : InputContextKind.Play;

        /// <summary>May the HUD's d-pad actions (map, ping, HUD cursor, minimap zoom) take a controller press?</summary>
        public static bool HudOwnsDpad(InputContextKind k) => k != InputContextKind.Spectating && k != InputContextKind.PadBoard;

        /// <summary>May the dig / place switch (wheel or bumper) fire?</summary>
        public static bool DigSwitchOwnsWheel(InputContextKind k) => k == InputContextKind.Play;

        /// <summary>Does the wheel zoom the full map?</summary>
        public static bool MapOwnsWheel(InputContextKind k) => k == InputContextKind.MapOpen;

        /// <summary>Does the wheel zoom the spectator camera?</summary>
        public static bool SpectatorOwnsWheel(InputContextKind k) => k == InputContextKind.Spectating;

        /// <summary>
        /// Lane I (2026-11-22, one job per button): on a controller LB is Cancel inside your own swing window (a cancel would
        /// do something) and Next tool everywhere else (HumanInputState.Fill). HumanInputSource writes this every frame
        /// (CombatFeel.CancelWindow for the local seat, and the CANCEL BUTTON setting on) so the HUD prompt can name the job
        /// LB does right now: true = "CANCEL", false = "NEXT TOOL".
        /// </summary>
        public static bool PadLbCancels;

        /// <summary>The same with a board on screen that a controller is choosing from. The map and watching come first.</summary>
        public static InputContextKind Resolve(bool mapOpen, bool spectating, bool padBoard)
        {
            InputContextKind k = Resolve(mapOpen, spectating);
            return k == InputContextKind.Play && padBoard ? InputContextKind.PadBoard : k;
        }

        /// <summary>A controller is choosing from the demo controls or from the knocked-out board.</summary>
        public static bool PadBoard => CriticalMass.Runtime.Menus.DemoPanel.PadDrives ||
            (CriticalMass.Runtime.Menus.KnockedOutBoard.Shown && ControlBindings.ActiveDevice == ControlDevice.Gamepad &&
             BoardTakesPad(CriticalMass.Runtime.Menus.KnockedOutBoard.Standing, CriticalMass.Runtime.Menus.KnockedOutBoard.FaceChosen, TurnsToFaces));

        /// <summary>The board has the controller while he is down. Once he stands again and its row only stays, every button and stick is his fighter's, until he
        /// turns to the faces with the D-pad and for as long as one is chosen. Pure.</summary>
        public static bool BoardTakesPad(bool standing, bool chosen, bool turns) => !standing || chosen || turns;

        /// <summary>D-pad left or right is held: with the row on screen that is a turn to its faces, not a ping or the small map's zoom.</summary>
        static bool TurnsToFaces
        {
            get
            {
                UnityEngine.InputSystem.Gamepad gp = UnityEngine.InputSystem.Gamepad.current;
                return gp != null && (gp.dpad.left.isPressed || gp.dpad.right.isPressed);
            }
        }

        /// <summary>The live context (full map, spectator and board state read from their owners).</summary>
        public static InputContextKind Current =>
            Resolve(CriticalMass.Runtime.Hud.Interact.FullMap.IsOpen, CriticalMass.Runtime.Spectator.SpectatorMode.IsSpectating, PadBoard);
    }
}
