using System;
using UnityEngine;

namespace Factory.UI
{
    public enum ToolMode
    {
        Select,
        Place,
        Move,
        Delete
    }

    public enum GridOverlayMode
    {
        OnBuild = 0,
        AlwaysOn = 1,
        Off = 2
    }

    /// <summary>
    /// Decoupled UI event bus for Grid Placement, Camera, Inspector, Economy, and Account systems.
    /// </summary>
    public static class UIEvents
    {
        /// <summary>Fired when the player selects a building from the Hotbar or Catalog to place on the grid.</summary>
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

        /// <summary>Fired when Grid Overlay display mode changes (OnBuild / AlwaysOn / Off).</summary>
        public static event Action<GridOverlayMode> OnGridOverlayModeChanged;

        /// <summary>Fired when audio volume sliders change (master, bgm, sfx in 0..1 range).</summary>
        public static event Action<float, float, float> OnAudioSettingsChanged;

        /// <summary>Fired when the player opens Switch / New Account in the Pause Menu.</summary>
        public static event Action OnSwitchAccountRequested;

        // ==================== PHASE 2 GAMEPLAY & INSPECTOR EVENTS ====================

        /// <summary>Fired after a building is successfully placed on the grid.</summary>
        public static event Action<Building, Vector2Int, BuildingDefinition> OnBuildingPlaced;

        /// <summary>Fired after a building is demolished and its 50% Riel refund is credited.</summary>
        public static event Action<Vector2Int, long> OnBuildingDeleted;

        /// <summary>Fired when a placed building is clicked to open the Machine Inspector (null clears selection).</summary>
        public static event Action<Building> OnBuildingInspected;

        /// <summary>Fired when a floating Riel popup should spawn at a world position (positive = earned/refund, negative = spent).</summary>
        public static event Action<Vector3, long> OnRielPopupRequested;

        public static void RaiseBuildingSelected(BuildingDefinition def) => OnBuildingSelectedForPlacement?.Invoke(def);
        public static void RaisePlacementCancelled() => OnPlacementCancelled?.Invoke();
        public static void RaiseToolModeChanged(ToolMode mode) => OnToolModeChanged?.Invoke(mode);
        public static void RaiseRotateRequested(int facingIndex) => OnRotateRequested?.Invoke(facingIndex);
        public static void RaiseZoomPercentChanged(float zoomPct) => OnZoomPercentChanged?.Invoke(zoomPct);
        public static void RaiseGridOverlayToggled(bool visible) => OnGridOverlayToggled?.Invoke(visible);
        public static void RaiseGridOverlayModeChanged(GridOverlayMode mode) => OnGridOverlayModeChanged?.Invoke(mode);
        public static void RaiseAudioSettingsChanged(float master, float bgm, float sfx) => OnAudioSettingsChanged?.Invoke(master, bgm, sfx);
        public static void RaiseSwitchAccountRequested() => OnSwitchAccountRequested?.Invoke();

        public static void RaiseBuildingPlaced(Building b, Vector2Int cell, BuildingDefinition def) => OnBuildingPlaced?.Invoke(b, cell, def);
        public static void RaiseBuildingDeleted(Vector2Int cell, long refundRiel) => OnBuildingDeleted?.Invoke(cell, refundRiel);
        public static void RaiseBuildingInspected(Building b) => OnBuildingInspected?.Invoke(b);
        public static void RaiseRielPopupRequested(Vector3 worldPos, long deltaRiel) => OnRielPopupRequested?.Invoke(worldPos, deltaRiel);
    }
}
