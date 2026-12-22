using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.UI
{
    /// <summary>
    /// Renders crisp pixel-craft world-space machine status bubbles (! OUTPUT FULL / ! NO INPUT)
    /// and animated floating Riel popups (+600 ៛ / -1,200 ៛) inside the UI Toolkit overlay layer.
    /// Automatically projects world positions to panel coordinates every LateUpdate.
    /// </summary>
    public class UIWorldOverlay : MonoBehaviour
    {
        private class FloatingPopup
        {
            public Label element;
            public Vector3 worldOrigin;
            public float elapsed;
            public float duration;
        }

        private class MachineBubble
        {
            public Building building;
            public VisualElement container;
            public Label label;
        }

        private VisualElement _overlayRoot;
        private VisualElement _bubblesLayer;
        private VisualElement _popupsLayer;

        private readonly List<FloatingPopup> _popups = new List<FloatingPopup>();
        private readonly Dictionary<Building, MachineBubble> _bubbles = new Dictionary<Building, MachineBubble>();
        private readonly List<Building> _cleanupList = new List<Building>();

        private float _bubbleScanTimer;

        public void Bind(VisualElement root)
        {
            if (root == null) return;
            _overlayRoot = root.Q<VisualElement>("world-overlay-layer");
            _bubblesLayer = root.Q<VisualElement>("world-bubbles-container");
            _popupsLayer = root.Q<VisualElement>("world-popups-container");
        }

        private void OnEnable()
        {
            UIEvents.OnRielPopupRequested += SpawnRielPopup;
        }

        private void OnDisable()
        {
            UIEvents.OnRielPopupRequested -= SpawnRielPopup;
        }

        public void SpawnRielPopup(Vector3 worldPos, long deltaRiel)
        {
            if (_popupsLayer == null || deltaRiel == 0) return;

            bool positive = deltaRiel > 0;
            string prefix = positive ? "+" : "-";
            var lbl = new Label($"{prefix}{EconomyState.FormatRiel(System.Math.Abs(deltaRiel))}");
            lbl.AddToClassList("world-riel-popup");
            lbl.AddToClassList(positive ? "world-riel-popup-gain" : "world-riel-popup-spend");
            lbl.pickingMode = PickingMode.Ignore;
            _popupsLayer.Add(lbl);

            _popups.Add(new FloatingPopup
            {
                element = lbl,
                worldOrigin = worldPos + new Vector3(0f, 0.9f, 0f),
                elapsed = 0f,
                duration = 1.15f
            });
        }

        public void SpawnTextToast(Vector3 worldPos, string text, bool isWarning = false)
        {
            if (_popupsLayer == null || string.IsNullOrEmpty(text)) return;

            var lbl = new Label(text);
            lbl.AddToClassList("world-riel-popup");
            lbl.AddToClassList(isWarning ? "world-riel-popup-spend" : "world-riel-popup-gain");
            lbl.pickingMode = PickingMode.Ignore;
            _popupsLayer.Add(lbl);

            _popups.Add(new FloatingPopup
            {
                element = lbl,
                worldOrigin = worldPos + new Vector3(0f, 1.0f, 0f),
                elapsed = 0f,
                duration = 1.0f
            });
        }

        private void LateUpdate()
        {
            if (_overlayRoot == null || _overlayRoot.panel == null) return;

            bool hideOverlay = UIController.Instance != null && UIController.Instance.IsAnyModalOpen;
            _overlayRoot.EnableInClassList("hidden", hideOverlay);
            if (hideOverlay) return;

            Camera cam = Camera.main;
            if (cam == null) return;

            UpdatePopups(cam);

            _bubbleScanTimer += Time.unscaledDeltaTime;
            if (_bubbleScanTimer >= 0.35f)
            {
                _bubbleScanTimer = 0f;
                RefreshMachineBubbles();
            }

            PositionMachineBubbles(cam);
        }

        private void UpdatePopups(Camera cam)
        {
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                FloatingPopup p = _popups[i];
                p.elapsed += Time.unscaledDeltaTime;

                if (p.elapsed >= p.duration)
                {
                    p.element.RemoveFromHierarchy();
                    _popups.RemoveAt(i);
                    continue;
                }

                float t = p.elapsed / p.duration;
                Vector3 worldPos = p.worldOrigin + new Vector3(0f, t * 1.1f, 0f);
                if (TryWorldToPanel(cam, worldPos, out Vector2 panelPos))
                {
                    p.element.style.left = panelPos.x;
                    p.element.style.top = panelPos.y;
                    p.element.style.opacity = 1f - Mathf.Pow(t, 2.2f);
                }
            }
        }

        private void RefreshMachineBubbles()
        {
            if (_bubblesLayer == null || UIGameplayBridge.Instance == null) return;

            IReadOnlyList<Building> placed = UIGameplayBridge.Instance.PlacedBuildings;
            var activeSet = new HashSet<Building>();

            for (int i = 0; i < placed.Count; i++)
            {
                Building b = placed[i];
                if (b == null || !b.gameObject.activeInHierarchy) continue;

                string alertText = GetAlertText(b, out bool isFull);
                if (string.IsNullOrEmpty(alertText)) continue;

                activeSet.Add(b);
                if (!_bubbles.TryGetValue(b, out MachineBubble bubble))
                {
                    var box = new VisualElement();
                    box.AddToClassList("world-status-bubble");
                    box.pickingMode = PickingMode.Ignore;

                    var lbl = new Label(alertText);
                    lbl.AddToClassList("world-status-bubble-text");
                    lbl.pickingMode = PickingMode.Ignore;
                    box.Add(lbl);

                    _bubblesLayer.Add(box);
                    bubble = new MachineBubble { building = b, container = box, label = lbl };
                    _bubbles[b] = bubble;
                }

                bubble.label.text = alertText;
                bubble.container.EnableInClassList("world-status-bubble-full", isFull);
                bubble.container.EnableInClassList("world-status-bubble-empty", !isFull);
            }

            _cleanupList.Clear();
            foreach (var kv in _bubbles)
            {
                if (kv.Key == null || !activeSet.Contains(kv.Key))
                    _cleanupList.Add(kv.Key);
            }

            for (int i = 0; i < _cleanupList.Count; i++)
            {
                Building dead = _cleanupList[i];
                if (_bubbles.TryGetValue(dead, out MachineBubble bubble))
                {
                    bubble.container.RemoveFromHierarchy();
                    _bubbles.Remove(dead);
                }
            }
        }

        private void PositionMachineBubbles(Camera cam)
        {
            foreach (var kv in _bubbles)
            {
                Building b = kv.Key;
                MachineBubble bubble = kv.Value;
                if (b == null) continue;

                Vector3 worldAnchor = b.transform.position + new Vector3(0f, 1.35f, 0f);
                if (TryWorldToPanel(cam, worldAnchor, out Vector2 panelPos))
                {
                    bubble.container.style.display = DisplayStyle.Flex;
                    bubble.container.style.left = panelPos.x;
                    bubble.container.style.top = panelPos.y;
                }
                else
                {
                    bubble.container.style.display = DisplayStyle.None;
                }
            }
        }

        private static string GetAlertText(Building b, out bool isFull)
        {
            isFull = false;
            if (b == null) return null;

            if (b is UIPlaceholderBuilding sim)
            {
                if (sim.IsStalledOutputFull)
                {
                    isFull = true;
                    return "! OUTPUT FULL";
                }
                if (sim.IsStalledNoInput)
                {
                    isFull = false;
                    return "! NO INPUT";
                }
                return null;
            }

            if (b.IsOutputFull)
            {
                isFull = true;
                return "! OUTPUT FULL";
            }

            if (b is ProcessBuilding proc && !proc.HasInput)
            {
                isFull = false;
                return "! NO INPUT";
            }

            return null;
        }

        private bool TryWorldToPanel(Camera cam, Vector3 worldPos, out Vector2 panelPos)
        {
            Vector3 screenPos = cam.WorldToScreenPoint(worldPos);
            if (screenPos.z < 0f)
            {
                panelPos = Vector2.zero;
                return false;
            }

            panelPos = RuntimePanelUtils.ScreenToPanel(
                _overlayRoot.panel,
                new Vector2(screenPos.x, Screen.height - screenPos.y));
            return true;
        }
    }
}
