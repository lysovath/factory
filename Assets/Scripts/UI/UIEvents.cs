using System;

namespace Factory.UI
{
    public enum ToolMode
    {
        Select,
        Place,
        Move,
        Delete
    }

    /// <summary>
    /// Decoupled UI event bus so teammates working on Grid Placement, Camera, and Economy
    /// can subscribe cleanly without merge conflicts in UI code.
    /// </summary>
    public static class UIEvents
    {
        /// <summary>Fired when the player selects a building from the Shop to place on the grid.</summary>
        public static event Action<BuildingDefinition> OnBuildingSelectedForPlacement;

        /// <summary>Fired when placement mode is cancelled via RMB, Esc, or Cancel button.</summary>
        public static event Action OnPlacementCancelled;

        /// <summary>Fired when the active HUD tool changes (Select / Place / Move / Delete).</summary>
        public static event Action<ToolMode> OnToolModeChanged;

        /// <summary>Fired when the player presses [R] or clicks Rotate. Passes facing index (0=N, 1=E, 2=S, 3=W).</summary>
        public static event Action<int> OnRotateRequested;

        /// <summary>Fired when clicking HUD Zoom - / +. Passes zoom percentage (e.g. 50..200).</summary>
        public static event Action<float> OnZoomPercentChanged;

        /// <summary>Fired when the Grid Lines setting is toggled in Settings.</summary>
        public static event Action<bool> OnGridOverlayToggled;

        /// <summary>Fired when audio volume sliders change (master, bgm, sfx in 0..1 range).</summary>
        public static event Action<float, float, float> OnAudioSettingsChanged;

        /// <summary>Fired when the player clicks Switch / New Account in the Pause Menu (Phase 2 hook).</summary>
        public static event Action OnSwitchAccountRequested;

        public static void RaiseBuildingSelected(BuildingDefinition def) => OnBuildingSelectedForPlacement?.Invoke(def);
        public static void RaisePlacementCancelled() => OnPlacementCancelled?.Invoke();
        public static void RaiseToolModeChanged(ToolMode mode) => OnToolModeChanged?.Invoke(mode);
        public static void RaiseRotateRequested(int facingIndex) => OnRotateRequested?.Invoke(facingIndex);
        public static void RaiseZoomPercentChanged(float zoomPct) => OnZoomPercentChanged?.Invoke(zoomPct);
        public static void RaiseGridOverlayToggled(bool visible) => OnGridOverlayToggled?.Invoke(visible);
        public static void RaiseAudioSettingsChanged(float master, float bgm, float sfx) => OnAudioSettingsChanged?.Invoke(master, bgm, sfx);
        public static void RaiseSwitchAccountRequested() => OnSwitchAccountRequested?.Invoke();
    }
}
