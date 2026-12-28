using UnityEngine;

public class MapCamera : MonoBehaviour
{
    [Header("Keyboard Pan (WASD / Arrows)")]
    [Range(1f, 30f)]
    public float moveSpeed = 10f;

    [Header("Zoom (Scroll / Touchpad)")]
    [Range(1f, 15f)]
    public float zoomSpeed = 5f;
    public float minZoom = 3f;
    public float maxZoom = 15f;

    [Header("Glide (Inertia)")]
    [Range(1f, 15f)]
    public float glideStopSpeed = 5f; // Higher = stops faster

    [Header("Map Limits")]
    public Vector2 minBounds = new Vector2(-20f, -20f);
    public Vector2 maxBounds = new Vector2(20f, 20f);

    private Camera cam;
    private Vector3 dragOrigin;
    private Vector3 velocity;
    private float targetZoom;
    private bool isDragging = false;

    void Start()
    {
        cam = GetComponent<Camera>();
        targetZoom = Mathf.Clamp(cam.orthographicSize, minZoom, maxZoom);
    }

    void Update()
    {
        if (Time.timeScale == 0f)
        {
            isDragging = false;
            return;
        }

        HandleKeyboard();

        if (Input.touchCount > 0)
            HandleTouch();
        else
            HandleMouse();

        // Smooth glide after letting go of mouse/finger
        if (!isDragging && velocity.magnitude > 0.01f)
        {
            transform.position += velocity * Time.deltaTime;
            velocity = Vector3.Lerp(velocity, Vector3.zero, glideStopSpeed * Time.deltaTime);
        }

        // Smooth zoom
        cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetZoom, 10f * Time.deltaTime);

        // Keep camera inside map limits
        float x = Mathf.Clamp(transform.position.x, minBounds.x, maxBounds.x);
        float y = Mathf.Clamp(transform.position.y, minBounds.y, maxBounds.y);
        transform.position = new Vector3(x, y, transform.position.z);
    }

    private void HandleKeyboard()
    {
        // Automatically supports W, A, S, D and Arrow Keys
        float x = Input.GetAxis("Horizontal");
        float y = Input.GetAxis("Vertical");

        if (x != 0f || y != 0f)
        {
            Vector3 move = new Vector3(x, y, 0f) * moveSpeed * Time.deltaTime;
            transform.position += move;
            velocity = Vector3.zero; // Stop any leftover drag glide
        }
    }

    private void HandleMouse()
    {
        // Right-Click (1) and hold to drag
        if (Input.GetMouseButtonDown(1))
        {
            dragOrigin = cam.ScreenToWorldPoint(Input.mousePosition);
            isDragging = true;
            velocity = Vector3.zero;
        }

        if (Input.GetMouseButtonUp(1))
        {
            isDragging = false;
        }

        if (isDragging && Input.GetMouseButton(1))
        {
            Vector3 diff = dragOrigin - cam.ScreenToWorldPoint(Input.mousePosition);
            transform.position += diff;
            if (Time.deltaTime > 0f) velocity = diff / Time.deltaTime;
        }

        // Works with both Mouse Scroll Wheel and Laptop Touchpad two-finger scroll
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (scroll != 0f)
        {
            targetZoom = Mathf.Clamp(targetZoom - scroll * zoomSpeed, minZoom, maxZoom);
        }
    }


//end
    private void HandleTouch()
    {
        // 1 finger to drag (Mobile / Touchscreen)
        if (Input.touchCount == 1)
        {
            Touch touch = Input.GetTouch(0);

            if (touch.phase == TouchPhase.Began || !isDragging)
            {
                dragOrigin = cam.ScreenToWorldPoint(touch.position);
                isDragging = true;
                velocity = Vector3.zero;
            }
            else if (touch.phase == TouchPhase.Moved)
            {
                Vector3 diff = dragOrigin - cam.ScreenToWorldPoint(touch.position);
                transform.position += diff;
                if (Time.deltaTime > 0f) velocity = diff / Time.deltaTime;
            }
            else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
            {
                isDragging = false;
            }
        }
        // 2 fingers to pinch zoom
        else if (Input.touchCount == 2)
        {
            isDragging = false;
            velocity = Vector3.zero;

            Touch t0 = Input.GetTouch(0);
            Touch t1 = Input.GetTouch(1);

            float prevDist = ((t0.position - t0.deltaPosition) - (t1.position - t1.deltaPosition)).magnitude;
            float currDist = (t0.position - t1.position).magnitude;

            targetZoom = Mathf.Clamp(targetZoom - (currDist - prevDist) * (zoomSpeed * 0.01f), minZoom, maxZoom);
        }
    }

    // Draws a green box in Scene view so you can see your map limits
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Vector3 center = new Vector3((minBounds.x + maxBounds.x) * 0.5f, (minBounds.y + maxBounds.y) * 0.5f, 0f);
        Vector3 size = new Vector3(maxBounds.x - minBounds.x, maxBounds.y - minBounds.y, 0.1f);
        Gizmos.DrawWireCube(center, size);
    }
}