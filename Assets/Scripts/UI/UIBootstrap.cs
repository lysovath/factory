using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.UI
{
    /// <summary>
    /// Automatically mounts the Phase 1 UI when entering Play Mode (Hay Day instant-play flow).
    /// Zero scene edits required — avoids merge conflicts with teammates' scene branches.
    /// </summary>
    public static class UIBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InitializeUI()
        {
            if (Object.FindFirstObjectByType<UIController>() != null)
                return;

            VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("UI/UI");
            if (uxml == null)
            {
                Debug.LogWarning("[UI] Missing Assets/Resources/UI/UI.uxml — skipping auto-mount.");
                return;
            }

            var uiRoot = new GameObject("UI_System");
            Object.DontDestroyOnLoad(uiRoot);

            PanelSettings panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            panelSettings.name = "RuntimePanelSettings";
            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.referenceResolution = new Vector2Int(1280, 720);
            panelSettings.screenMatchMode = PanelScreenMatchMode.Expand;
            panelSettings.referenceSpritePixelsPerUnit = 100f;
            panelSettings.sortingOrder = 100;

            UIDocument doc = uiRoot.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings;
            doc.visualTreeAsset = uxml;

            StyleSheet uss = Resources.Load<StyleSheet>("UI/UI");
            if (doc.rootVisualElement != null)
            {
                doc.rootVisualElement.pickingMode = PickingMode.Ignore;
                doc.rootVisualElement.style.flexGrow = 1f;
                doc.rootVisualElement.style.flexShrink = 0f;
                doc.rootVisualElement.style.width = Length.Percent(100);
                doc.rootVisualElement.style.height = Length.Percent(100);

                if (uss != null && !doc.rootVisualElement.styleSheets.Contains(uss))
                {
                    doc.rootVisualElement.styleSheets.Add(uss);
                }
            }

            UIController controller = uiRoot.AddComponent<UIController>();
            UIWorldOverlay overlay = uiRoot.AddComponent<UIWorldOverlay>();
            overlay.Bind(doc.rootVisualElement);
            uiRoot.AddComponent<UIAudioManager>();
            uiRoot.AddComponent<MeadowGroundRenderer>();
            uiRoot.AddComponent<UIGameplayBridge>();
        }
    }
}
