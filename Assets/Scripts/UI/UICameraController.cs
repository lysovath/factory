using UnityEngine;
using UnityEngine.InputSystem;

namespace Factory.UI
{
    // Simple fallback camera controls (WASD/Arrows, Middle-Mouse drag, Scroll zoom).
    // Automatically disables itself if another camera controller script is attached to Main Camera.
    public class UICameraController : MonoBehaviour
    {
        private float _baseOrthoSize = 5f;
        private float _zoomPercent = 100f;
        private bool _hasExternalCamera;
        private bool _isDragging;
        private Vector3 _dragOriginWorld;

        private void Start()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            _baseOrthoSize = cam.orthographicSize > 0.1f ? cam.orthographicSize : 5f;
            _hasExternalCamera = HasCustomCameraScript(cam);
        }

        private void OnEnable()  => UIEvents.OnZoomPercentChanged += OnZoomChanged;
        private void OnDisable() => UIEvents.OnZoomPercentChanged -= OnZoomChanged;

        private void Update()
        {
            if (_hasExternalCamera || Camera.main == null) return;
            if (UIController.Instance != null && UIController.Instance.IsAnyModalOpen)
            {
                _isDragging = false;
                return;
            }

            Camera cam = Camera.main;
            HandleKeyboardPan(cam);
            HandleMouseDragAndZoom(cam);
        }

        private void OnZoomChanged(float percent)
        {
            _zoomPercent = Mathf.Clamp(percent, 50f, 200f);
            Camera cam = Camera.main;
            if (cam != null && cam.orthographic)
                cam.orthographicSize = Mathf.Clamp(_baseOrthoSize * (100f / _zoomPercent), 2.2f, 12f);
        }

        private void HandleKeyboardPan(Camera cam)
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            Vector2 dir = Vector2.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed)    dir.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed)  dir.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)  dir.x -= 1f;
            if (dir.sqrMagnitude < 0.001f) return;

            float speed = 9f * (cam.orthographicSize / _baseOrthoSize);
            MoveCamera(cam, cam.transform.position + (Vector3)(dir.normalized * speed * Time.unscaledDeltaTime));
        }

        private void HandleMouseDragAndZoom(Camera cam)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            bool overUI = UIController.Instance != null && UIController.Instance.IsPointerOverUI;

            if (!overUI && mouse.middleButton.wasPressedThisFrame)
            {
                _isDragging = true;
                _dragOriginWorld = ScreenToWorld(cam, mouse.position.ReadValue());
            }
            else if (mouse.middleButton.wasReleasedThisFrame)
            {
                _isDragging = false;
            }

            if (_isDragging && mouse.middleButton.isPressed)
            {
                Vector3 current = ScreenToWorld(cam, mouse.position.ReadValue());
                MoveCamera(cam, cam.transform.position + (_dragOriginWorld - current));
            }

            if (!overUI)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    UIController.Instance?.SetZoomPercent(_zoomPercent + (scroll > 0f ? 10f : -10f));
            }
        }

        private static void MoveCamera(Camera cam, Vector3 pos)
        {
            pos.x = Mathf.Clamp(pos.x, -26f, 26f);
            pos.y = Mathf.Clamp(pos.y, -15f, 15f);
            cam.transform.position = pos;
        }

        private static Vector3 ScreenToWorld(Camera cam, Vector2 screenPos)
        {
            Vector3 world = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -cam.transform.position.z));
            world.z = 0f;
            return world;
        }

        private static bool HasCustomCameraScript(Camera cam)
        {
            foreach (MonoBehaviour script in cam.GetComponents<MonoBehaviour>())
                if (script != null && script.GetType().Name != "UniversalAdditionalCameraData") return true;
            return false;
        }
    }
}
