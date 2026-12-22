using UnityEngine;
using UnityEngine.UIElements;

namespace Factory.UI
{
    // Auto-mounts the UI Toolkit HUD and gameplay helpers when Play Mode starts (zero scene edits needed).
    public static class UIBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void InitializeUI()
        {
            if (Object.FindFirstObjectByType<UIController>() != null) return;

            VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("UI/UI");
            if (uxml == null)
            {
                Debug.LogWarning("[UI] Missing Assets/Resources/UI/UI.uxml — skipping auto-mount.");
                return;
            }

            var uiRoot = new GameObject("UI_System");
            Object.DontDestroyOnLoad(uiRoot);

            PanelSettings panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.name = "RuntimePanelSettings";
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1280, 720);
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            panel.referenceSpritePixelsPerUnit = 100f;
            panel.sortingOrder = 100;

            UIDocument doc = uiRoot.AddComponent<UIDocument>();
            doc.panelSettings = panel;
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
                    doc.rootVisualElement.styleSheets.Add(uss);
            }

            uiRoot.AddComponent<UIController>();
            uiRoot.AddComponent<UIWorldOverlay>().Bind(doc.rootVisualElement);
            uiRoot.AddComponent<UIAudioManager>();
            uiRoot.AddComponent<MeadowGroundRenderer>();
            uiRoot.AddComponent<UICameraController>();
            uiRoot.AddComponent<UIGridVisuals>();
            uiRoot.AddComponent<UIGameplayBridge>();
        }
    }
}
