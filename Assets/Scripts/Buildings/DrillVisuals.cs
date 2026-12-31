using System;
using UnityEngine;

/// <summary>
/// Additive procedural mining animation and pixel-art chimney smoke for Extraction drills.
/// Leaves original drill sprites and mining logic untouched, and stays inert on ghost previews
/// or when the drill's output buffer is full.
/// </summary>
[DisallowMultipleComponent]
public class DrillVisuals : MonoBehaviour
{
    public const string SmokeObjectPrefix = "DrillSmokePuff_";

    private const string DefaultSmokeResourcePath = "Mythryl/Pixel Factory/32px/sage-works/effects/smoke";
    private const int SmokePoolSize = 2;

    public static bool IsSmokeObject(GameObject go) =>
        go != null && go.name.StartsWith(SmokeObjectPrefix);

    [Header("Body Chug & Rumble")]
    [SerializeField] private float chugFrequency = 2.2f;
    [SerializeField, Range(0f, 0.2f)] private float squashAmount = 0.02f;
    [SerializeField, Range(0f, 0.08f)] private float verticalHop = 0.003f;
    [SerializeField, Range(0f, 0.05f)] private float horizontalRumble = 0.0015f;
    [SerializeField] private float windUpDownSpeed = 5f;

    [Header("Ore Extraction Pop")]
    [SerializeField] private float popDuration = 0.22f;
    [SerializeField, Range(0f, 0.3f)] private float popScaleAmount = 0.05f;

    [Header("Chimney Smoke")]
    [SerializeField] private bool enableSmoke = true;
    [SerializeField] private Vector2 smokeLocalOffset = new Vector2(0.03f, 0.58f);
    [SerializeField] private float smokeScale = 1f;
    [SerializeField] private float smokeFps = 10f;
    [SerializeField] private float smokeSpawnInterval = 0.65f;
    [SerializeField, Range(0f, 1f)] private float smokeAlpha = 0.95f;
    [SerializeField] private Sprite[] smokeFrames;

    private struct SmokePuff
    {
        public SpriteRenderer renderer;
        public float timer;
        public bool active;
    }

    private static Sprite[] _cachedFallbackSmokeFrames;

    private Extraction _extraction;
    private Transform _bodyTransform;
    private SpriteRenderer _bodyRenderer;
    private Vector3 _baseLocalPosition;
    private Vector3 _baseLocalScale;

    private float _animTime;
    private float _phaseOffset;
    private float _activityWeight;
    private float _popTimer;

    private SmokePuff[] _puffs;
    private float _smokeSpawnTimer;
    private bool _smokeInitialized;

    private void Awake()
    {
        _extraction = GetComponent<Extraction>();
        Transform bodyChild = transform.Find("Body");
        if (bodyChild != null)
        {
            _bodyTransform = bodyChild;
            _bodyRenderer = bodyChild.GetComponent<SpriteRenderer>();
        }
        else
        {
            _bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            if (_bodyRenderer != null)
                _bodyTransform = _bodyRenderer.transform;
        }

        if (_bodyTransform != null)
        {
            _baseLocalPosition = _bodyTransform.localPosition;
            _baseLocalScale = _bodyTransform.localScale;
        }

        // Desynchronize drills placed across the map so rows of drills feel organic.
        _phaseOffset = UnityEngine.Random.Range(0f, 10f);
    }

    private void OnEnable()
    {
        if (_extraction != null)
        {
            _extraction.OnItemExtracted += HandleItemExtracted;
        }
    }

    private void OnDisable()
    {
        if (_extraction != null)
        {
            _extraction.OnItemExtracted -= HandleItemExtracted;
        }

        ResetBodyTransform();
        HideAllSmokePuffs();
    }

    private void HandleItemExtracted()
    {
        _popTimer = popDuration;

        // Nudge a fresh puff sooner when an ore pops out if none just spawned.
        if (_smokeSpawnTimer > 0.15f)
        {
            _smokeSpawnTimer = 0f;
        }
    }

    private void LateUpdate()
    {
        // Ghost placement previews disable the Extraction component; stay completely still on ghosts.
        bool isPlaced = _extraction != null && _extraction.enabled;
        if (!isPlaced)
        {
            ResetBodyTransform();
            HideAllSmokePuffs();
            return;
        }

        bool isMining = _extraction.IsMining;
        float dt = Time.deltaTime;

        UpdateBodyMotion(isMining, dt);
        UpdateSmoke(isMining, dt);
    }

    private void UpdateBodyMotion(bool isMining, float dt)
    {
        if (_bodyTransform == null) return;

        float targetWeight = isMining ? 1f : 0f;
        _activityWeight = Mathf.MoveTowards(_activityWeight, targetWeight, dt * Mathf.Max(0.1f, windUpDownSpeed));

        if (_activityWeight > 0.0001f)
        {
            _animTime += dt * (0.4f + 0.6f * _activityWeight);
        }

        float posX = 0f;
        float posY = 0f;
        float scaleDeltaX = 0f;
        float scaleDeltaY = 0f;

        if (_activityWeight > 0.0001f)
        {
            float phase = (_animTime * chugFrequency + _phaseOffset) * Mathf.PI * 2f;
            float rawWave = Mathf.Sin(phase);
            // Asymmetric stroke: crisp downward bite, smooth upward return.
            float chug = rawWave >= 0f
                ? Mathf.Pow(rawWave, 0.75f)
                : -Mathf.Pow(-rawWave, 1.35f);

            scaleDeltaY += chug * squashAmount * _activityWeight;
            scaleDeltaX -= chug * (squashAmount * 0.75f) * _activityWeight;

            posY += Mathf.Max(0f, Mathf.Sin(phase * 2f)) * verticalHop * _activityWeight;
            posX += Mathf.Sin(_animTime * 18f + _phaseOffset) * horizontalRumble * _activityWeight;
        }

        if (_popTimer > 0f && popDuration > 0.001f)
        {
            _popTimer = Mathf.Max(0f, _popTimer - dt);
            float t = 1f - (_popTimer / popDuration);
            float pop = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.3f);

            scaleDeltaY += pop * popScaleAmount;
            scaleDeltaX -= pop * (popScaleAmount * 0.6f);
            posY += pop * 0.005f;
        }

        _bodyTransform.localPosition = _baseLocalPosition + new Vector3(posX, posY, 0f);
        _bodyTransform.localScale = new Vector3(
            _baseLocalScale.x * (1f + scaleDeltaX),
            _baseLocalScale.y * (1f + scaleDeltaY),
            _baseLocalScale.z
        );
    }

    private void UpdateSmoke(bool isMining, float dt)
    {
        if (!enableSmoke) return;

        Sprite[] frames = GetSmokeFrames();
        if (frames == null || frames.Length == 0) return;

        EnsureSmokePoolInitialized();

        if (isMining)
        {
            _smokeSpawnTimer -= dt;
            if (_smokeSpawnTimer <= 0f)
            {
                if (TrySpawnPuff(frames[0]))
                {
                    _smokeSpawnTimer = Mathf.Max(0.15f, smokeSpawnInterval);
                }
            }
        }

        float frameDuration = 1f / Mathf.Max(1f, smokeFps);
        int sortingLayerId = _bodyRenderer != null ? _bodyRenderer.sortingLayerID : 0;
        int sortingOrder = _bodyRenderer != null
            ? Mathf.Clamp(_bodyRenderer.sortingOrder + 1, short.MinValue, short.MaxValue)
            : 1;

        for (int i = 0; i < _puffs.Length; i++)
        {
            if (!_puffs[i].active || _puffs[i].renderer == null) continue;

            _puffs[i].timer += dt;
            int frameIndex = Mathf.FloorToInt(_puffs[i].timer / frameDuration);
            if (frameIndex >= frames.Length)
            {
                _puffs[i].active = false;
                _puffs[i].renderer.sprite = null;
                _puffs[i].renderer.enabled = false;
                continue;
            }

            _puffs[i].renderer.sprite = frames[frameIndex];
            _puffs[i].renderer.sortingLayerID = sortingLayerId;
            _puffs[i].renderer.sortingOrder = sortingOrder;
        }
    }

    private bool TrySpawnPuff(Sprite firstFrame)
    {
        if (_puffs == null) return false;

        for (int i = 0; i < _puffs.Length; i++)
        {
            if (_puffs[i].active || _puffs[i].renderer == null) continue;

            _puffs[i].active = true;
            _puffs[i].timer = 0f;
            _puffs[i].renderer.transform.localPosition = new Vector3(smokeLocalOffset.x, smokeLocalOffset.y, 0f);
            _puffs[i].renderer.transform.localScale = new Vector3(smokeScale, smokeScale, 1f);
            _puffs[i].renderer.sprite = firstFrame;
            _puffs[i].renderer.enabled = true;
            return true;
        }

        return false;
    }

    private void EnsureSmokePoolInitialized()
    {
        if (_smokeInitialized) return;
        _smokeInitialized = true;

        _puffs = new SmokePuff[SmokePoolSize];
        for (int i = 0; i < SmokePoolSize; i++)
        {
            GameObject puffObj = new GameObject($"{SmokeObjectPrefix}{i}");
            puffObj.transform.SetParent(transform, worldPositionStays: false);
            puffObj.transform.localPosition = new Vector3(smokeLocalOffset.x, smokeLocalOffset.y, 0f);
            puffObj.transform.localRotation = Quaternion.identity;
            puffObj.transform.localScale = new Vector3(smokeScale, smokeScale, 1f);

            SpriteRenderer sr = puffObj.AddComponent<SpriteRenderer>();
            if (_bodyRenderer != null && _bodyRenderer.sharedMaterial != null)
            {
                sr.sharedMaterial = _bodyRenderer.sharedMaterial;
            }
            sr.color = new Color(1f, 1f, 1f, smokeAlpha);
            sr.enabled = false;

            _puffs[i] = new SmokePuff
            {
                renderer = sr,
                timer = 0f,
                active = false
            };
        }
    }

    private Sprite[] GetSmokeFrames()
    {
        if (smokeFrames != null && smokeFrames.Length > 0 && smokeFrames[0] != null)
            return smokeFrames;

        if (_cachedFallbackSmokeFrames != null)
            return _cachedFallbackSmokeFrames;

        Sprite[] loaded = Resources.LoadAll<Sprite>(DefaultSmokeResourcePath);
        if (loaded != null && loaded.Length > 0)
        {
            Array.Sort(loaded, (a, b) => a.rect.x.CompareTo(b.rect.x));
        }

        _cachedFallbackSmokeFrames = loaded;
        return _cachedFallbackSmokeFrames;
    }

    private void ResetBodyTransform()
    {
        if (_bodyTransform == null) return;
        _bodyTransform.localPosition = _baseLocalPosition;
        _bodyTransform.localScale = _baseLocalScale;
    }

    private void HideAllSmokePuffs()
    {
        if (_puffs == null) return;
        for (int i = 0; i < _puffs.Length; i++)
        {
            _puffs[i].active = false;
            if (_puffs[i].renderer != null)
            {
                _puffs[i].renderer.sprite = null;
                _puffs[i].renderer.enabled = false;
            }
        }
    }
}
