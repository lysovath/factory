using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.UI
{
    // Shows floating +Riel / -Riel popups and ! OUTPUT FULL / ! NO INPUT bubbles over machines.
    public class UIWorldOverlay : MonoBehaviour
    {
        private class FloatingPopup
        {
            public Label label;
            public Vector3 origin;
            public float elapsed;
            public float duration;
        }

        private VisualElement _overlayRoot;
        private VisualElement _bubblesLayer;
        private VisualElement _popupsLayer;

        private readonly List<FloatingPopup> _popups = new List<FloatingPopup>();
        private readonly Dictionary<Building, (VisualElement box, Label text)> _bubbles = new Dictionary<Building, (VisualElement, Label)>();
        private float _scanTimer;

        public void Bind(VisualElement root)
        {
            if (root == null) return;
            _overlayRoot  = root.Q<VisualElement>("world-overlay-layer");
            _bubblesLayer = root.Q<VisualElement>("world-bubbles-container");
            _popupsLayer  = root.Q<VisualElement>("world-popups-container");
        }

        private void OnEnable()  => UIEvents.OnRielPopupRequested += SpawnRielPopup;
        private void OnDisable() => UIEvents.OnRielPopupRequested -= SpawnRielPopup;

        public void SpawnRielPopup(Vector3 worldPos, long deltaRiel)
        {
            if (deltaRiel == 0) return;
            string sign = deltaRiel > 0 ? "+" : "-";
            SpawnPopup(worldPos + new Vector3(0f, 0.9f, 0f), $"{sign}{EconomyState.FormatRiel(System.Math.Abs(deltaRiel))}", deltaRiel < 0, 1.15f);
        }

        public void SpawnTextToast(Vector3 worldPos, string text, bool isWarning = false)
        {
            SpawnPopup(worldPos + new Vector3(0f, 1.0f, 0f), text, isWarning, 1.0f);
        }

        private void SpawnPopup(Vector3 origin, string text, bool isWarning, float duration)
        {
            if (_popupsLayer == null || string.IsNullOrEmpty(text)) return;

            var lbl = new Label(text) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("world-riel-popup");
            lbl.AddToClassList(isWarning ? "world-riel-popup-spend" : "world-riel-popup-gain");
            _popupsLayer.Add(lbl);

            _popups.Add(new FloatingPopup { label = lbl, origin = origin, duration = duration });
        }

        private void LateUpdate()
        {
            if (_overlayRoot == null || _overlayRoot.panel == null || Camera.main == null) return;

            bool hide = UIController.Instance != null && UIController.Instance.IsAnyModalOpen;
            _overlayRoot.EnableInClassList("hidden", hide);
            if (hide) return;

            Camera cam = Camera.main;
            UpdatePopups(cam);

            _scanTimer += Time.unscaledDeltaTime;
            if (_scanTimer >= 0.35f)
            {
                _scanTimer = 0f;
                RefreshBubbles();
            }
            PositionBubbles(cam);
        }

        private void UpdatePopups(Camera cam)
        {
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                FloatingPopup p = _popups[i];
                p.elapsed += Time.unscaledDeltaTime;
                if (p.elapsed >= p.duration)
                {
                    p.label.RemoveFromHierarchy();
                    _popups.RemoveAt(i);
                    continue;
                }

                float t = p.elapsed / p.duration;
                if (TryWorldToPanel(cam, p.origin + new Vector3(0f, t * 1.1f, 0f), out Vector2 pos))
                {
                    p.label.style.left = pos.x;
                    p.label.style.top = pos.y;
                    p.label.style.opacity = 1f - Mathf.Pow(t, 2.2f);
                }
            }
        }

        private void RefreshBubbles()
        {
            if (_bubblesLayer == null || UIGameplayBridge.Instance == null) return;

            var active = new HashSet<Building>();
            foreach (Building b in UIGameplayBridge.Instance.PlacedBuildings)
            {
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                string alert = GetAlertText(b, out bool isFull);
                if (string.IsNullOrEmpty(alert)) continue;

                active.Add(b);
                if (!_bubbles.TryGetValue(b, out var bubble))
                {
                    var box = new VisualElement { pickingMode = PickingMode.Ignore };
                    box.AddToClassList("world-status-bubble");
                    var lbl = new Label(alert) { pickingMode = PickingMode.Ignore };
                    lbl.AddToClassList("world-status-bubble-text");
                    box.Add(lbl);
                    _bubblesLayer.Add(box);
                    bubble = (box, lbl);
                    _bubbles[b] = bubble;
                }

                bubble.text.text = alert;
                bubble.box.EnableInClassList("world-status-bubble-full", isFull);
                bubble.box.EnableInClassList("world-status-bubble-empty", !isFull);
            }

            var toRemove = new List<Building>();
            foreach (Building b in _bubbles.Keys)
                if (b == null || !active.Contains(b)) toRemove.Add(b);

            foreach (Building dead in toRemove)
            {
                _bubbles[dead].box.RemoveFromHierarchy();
                _bubbles.Remove(dead);
            }
        }

        private void PositionBubbles(Camera cam)
        {
            foreach (var kv in _bubbles)
            {
                if (kv.Key == null) continue;
                bool onScreen = TryWorldToPanel(cam, kv.Key.transform.position + new Vector3(0f, 1.35f, 0f), out Vector2 pos);
                kv.Value.box.style.display = onScreen ? DisplayStyle.Flex : DisplayStyle.None;
                if (onScreen)
                {
                    kv.Value.box.style.left = pos.x;
                    kv.Value.box.style.top = pos.y;
                }
            }
        }

        private static string GetAlertText(Building b, out bool isFull)
        {
            isFull = false;
            if (b is UIPlaceholderBuilding sim)
            {
                if (sim.IsStalledOutputFull) { isFull = true; return "! OUTPUT FULL"; }
                if (sim.IsStalledNoInput) return "! NO INPUT";
                return null;
            }
            if (b.IsOutputFull) { isFull = true; return "! OUTPUT FULL"; }
            if (b is ProcessBuilding proc && !proc.HasInput) return "! NO INPUT";
            return null;
        }

        private bool TryWorldToPanel(Camera cam, Vector3 worldPos, out Vector2 panelPos)
        {
            Vector3 screen = cam.WorldToScreenPoint(worldPos);
            if (screen.z < 0f) { panelPos = Vector2.zero; return false; }
            panelPos = RuntimePanelUtils.ScreenToPanel(_overlayRoot.panel, new Vector2(screen.x, Screen.height - screen.y));
            return true;
        }
    }
}
