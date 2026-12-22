using System;
using UnityEngine;

public class FloorGenerator : MonoBehaviour
{
    public const int FloorBodySortingOrder = -32000;
    public const int FloorShadowSortingOrder = -32001;

    [SerializeField] private GameObject floorTile;
    [SerializeField] private Grid grid;
    [SerializeField] public Vector3 center = Vector3.zero;
    [SerializeField] public int width = 15;
    [SerializeField] public int height = 15;

    public int MinX => -width / 2;
    public int MaxX => MinX + width - 1;
    public int MinY => -height / 2;
    public int MaxY => MinY + height - 1;

    public bool IsInsideBounds(Vector2Int cell) =>
        cell.x >= MinX && cell.x <= MaxX && cell.y >= MinY && cell.y <= MaxY;

    public Vector2Int ClampToBounds(Vector2Int cell) =>
        new Vector2Int(Mathf.Clamp(cell.x, MinX, MaxX), Mathf.Clamp(cell.y, MinY, MaxY));

    private void Start()
    {
        if (floorTile == null)
            throw new Exception("Floor Tile need to present in FloorGenerator");

        if (grid == null)
            grid = FindFirstObjectByType<Grid>();

        if (grid == null)
            throw new Exception("Grid reference is required in FloorGenerator");

        InitFloor();
    }

    private void InitFloor()
    {
        for (int x = MinX; x <= MaxX; x++)
        {
            for (int y = MinY; y <= MaxY; y++)
            {
                Vector3 tilePosition = grid.GetCellCenterWorld(new Vector3Int(x, y, 0)) + center;
                tilePosition.z = 0f;

                GameObject tile = Instantiate(floorTile, tilePosition, Quaternion.identity, transform);
                ApplyFloorSorting(tile);
            }
        }
    }

    private static void ApplyFloorSorting(GameObject tile)
    {
        SpriteRenderer[] renderers = tile.GetComponentsInChildren<SpriteRenderer>(true);
        foreach (SpriteRenderer sr in renderers)
        {
            bool isShadow = sr.gameObject.name.Contains("Shadow");
            sr.sortingOrder = isShadow ? FloorShadowSortingOrder : FloorBodySortingOrder;
        }
    }
}
