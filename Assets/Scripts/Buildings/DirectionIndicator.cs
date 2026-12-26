using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Renders crisp isometric input (cyan, pointing in) and output (orange, pointing out)
/// arrow indicators on a <see cref="Building"/> for both placement previews and placed buildings.
/// </summary>
public class DirectionIndicator : MonoBehaviour
{
    public const string ObjectPrefix = "DirIndicator_";

    private static readonly Color InputColor = new Color(0.25f, 0.85f, 1f, 0.95f);
    private static readonly Color OutputColor = new Color(1f, 0.65f, 0.15f, 0.95f);

    private const float InputEdgeFactor = 0.36f;
    private const float OutputEdgeFactor = 0.44f;
    private const float ArrowWorldScale = 1.0f;
    private const int PlacedOrderOffset = 5;
    private const int PreviewExtraOrder = 100;

    private static Sprite _cachedArrowSprite;

    private readonly List<GameObject> _arrowObjects = new List<GameObject>();

    public static bool IsIndicatorObject(GameObject go) =>
        go != null && go.name.StartsWith(ObjectPrefix);

    public static void Refresh(Building building, Direction facing, Vector2Int cell, bool isPreview)
    {
        if (building == null) return;

        DirectionIndicator indicator = building.GetComponent<DirectionIndicator>();
        if (!building.ShowDirectionArrows)
        {
            if (indicator != null) indicator.Clear();
            return;
        }

        if (indicator == null)
        {
            indicator = building.gameObject.AddComponent<DirectionIndicator>();
        }

        indicator.Rebuild(building, facing, cell, isPreview);
    }

    public static void Hide(Building building)
    {
        if (building == null) return;

        DirectionIndicator indicator = building.GetComponent<DirectionIndicator>();
        if (indicator != null)
        {
            indicator.Clear();
        }
    }

    private void Rebuild(Building building, Direction facing, Vector2Int cell, bool isPreview)
    {
        Clear();

        Sprite arrowSprite = GetOrCreateArrowSprite();
        int sortingOrder = isPreview
            ? Building.CalculateDepthOrder(cell) + Building.PreviewOrderOffset + PreviewExtraOrder
            : Building.CalculateDepthOrder(cell) + PlacedOrderOffset;
        sortingOrder = Mathf.Clamp(sortingOrder, short.MinValue, short.MaxValue);

        IReadOnlyList<Direction> inputs = building.GetWorldInputDirections(facing);
        if (inputs != null)
        {
            for (int i = 0; i < inputs.Count; i++)
            {
                SpawnArrow(inputs[i], isInput: true, arrowSprite, sortingOrder);
            }
        }

        IReadOnlyList<Direction> outputs = building.GetWorldOutputDirections(facing);
        if (outputs != null)
        {
            for (int i = 0; i < outputs.Count; i++)
            {
                SpawnArrow(outputs[i], isInput: false, arrowSprite, sortingOrder);
            }
        }
    }

    private void SpawnArrow(Direction worldDir, bool isInput, Sprite sprite, int sortingOrder)
    {
        Vector2 deltaWorld = GetWorldDirectionVector(worldDir);
        if (deltaWorld.sqrMagnitude < 0.0001f) return;

        Vector2 dirNormalized = deltaWorld.normalized;
        float edgeFactor = isInput ? InputEdgeFactor : OutputEdgeFactor;
        Vector3 worldOffset = (Vector3)(deltaWorld * edgeFactor);

        // Input arrows point IN toward the building center; output arrows point OUT.
        Vector2 arrowFacing = isInput ? -dirNormalized : dirNormalized;
        float angleDeg = Mathf.Atan2(arrowFacing.y, arrowFacing.x) * Mathf.Rad2Deg;

        GameObject arrowObj = new GameObject($"{ObjectPrefix}{(isInput ? "In" : "Out")}_{worldDir}");
        arrowObj.transform.SetParent(transform, worldPositionStays: false);
        arrowObj.transform.position = transform.position + worldOffset;
        arrowObj.transform.rotation = Quaternion.Euler(0f, 0f, angleDeg);

        // Keep arrow size consistent regardless of parent prefab scale (e.g. belt 3x, drill 1.5x).
        Vector3 parentScale = transform.lossyScale;
        float sx = Mathf.Abs(parentScale.x) > 0.0001f ? ArrowWorldScale / parentScale.x : ArrowWorldScale;
        float sy = Mathf.Abs(parentScale.y) > 0.0001f ? ArrowWorldScale / parentScale.y : ArrowWorldScale;
        arrowObj.transform.localScale = new Vector3(sx, sy, 1f);

        SpriteRenderer sr = arrowObj.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = isInput ? InputColor : OutputColor;
        sr.sortingOrder = sortingOrder;

        _arrowObjects.Add(arrowObj);
    }

    public void Clear()
    {
        for (int i = 0; i < _arrowObjects.Count; i++)
        {
            if (_arrowObjects[i] != null)
            {
                Destroy(_arrowObjects[i]);
            }
        }
        _arrowObjects.Clear();
    }

    private void OnDestroy()
    {
        Clear();
    }

    private static Vector2 GetWorldDirectionVector(Direction dir)
    {
        Vector2Int offset = Building.DirectionToOffset(dir);
        Grid grid = GameManager.Instance != null ? GameManager.Instance.Grid : null;
        if (grid != null)
        {
            Vector3 origin = grid.GetCellCenterWorld(Vector3Int.zero);
            Vector3 neighbor = grid.GetCellCenterWorld(new Vector3Int(offset.x, offset.y, 0));
            return new Vector2(neighbor.x - origin.x, neighbor.y - origin.y);
        }

        return new Vector2(offset.x, offset.y);
    }

    private static Sprite GetOrCreateArrowSprite()
    {
        if (_cachedArrowSprite != null) return _cachedArrowSprite;

        const int size = 15;
        const int mid = size / 2; // 7
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "ProceduralDirectionArrow"
        };

        bool[,] filled = new bool[size, size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inShaft = x >= 2 && x <= 7 && Mathf.Abs(y - mid) <= 1;
                int dx = x - 7;
                bool inHead = dx >= 0 && dx <= 5 && Mathf.Abs(y - mid) <= (5 - dx);
                filled[x, y] = inShaft || inHead;
            }
        }

        Color clear = new Color(0f, 0f, 0f, 0f);
        Color outline = new Color(0.15f, 0.15f, 0.15f, 0.9f);
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (filled[x, y])
                {
                    pixels[y * size + x] = Color.white;
                    continue;
                }

                bool touchesFilled =
                    (x > 0 && filled[x - 1, y]) ||
                    (x < size - 1 && filled[x + 1, y]) ||
                    (y > 0 && filled[x, y - 1]) ||
                    (y < size - 1 && filled[x, y + 1]);

                pixels[y * size + x] = touchesFilled ? outline : clear;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        _cachedArrowSprite = Sprite.Create(
            tex,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            pixelsPerUnit: 32f
        );
        return _cachedArrowSprite;
    }
}
