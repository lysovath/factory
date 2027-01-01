using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public struct TileData
{
    public Building building;
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [SerializeField] private FloorGenerator floorGenerator;
    [SerializeField] private Grid grid;

    private Dictionary<Vector2Int, Building> buildingGrid = new Dictionary<Vector2Int, Building>();
    private Camera mainCamera;

    public FloorGenerator FloorGenerator => floorGenerator;
    public Grid Grid => grid;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        mainCamera = Camera.main;
    }

    public Vector2Int WorldToGrid(Vector3 position)
    {
        Vector3Int cell = grid.WorldToCell(position);
        return new Vector2Int(cell.x, cell.y);
    }

    public Vector3 GridToWorldCenter(Vector2Int cell)
    {
        Vector3 center = grid.GetCellCenterWorld(new Vector3Int(cell.x, cell.y, 0));
        center.z = 0f;
        return center;
    }

    public Vector3 GetScreenCenterWorld()
    {
        Camera cam = mainCamera != null ? mainCamera : Camera.main;
        if (cam == null) return Vector3.zero;

        Vector3 screenCenter = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, -cam.transform.position.z);
        Vector3 worldCenter = cam.ScreenToWorldPoint(screenCenter);
        worldCenter.z = 0f;
        return worldCenter;
    }

    public bool IsInsideBounds(Vector2Int cell) =>
        floorGenerator != null && floorGenerator.IsInsideBounds(cell);

    public bool IsTileOccupied(Vector2Int cell) => buildingGrid.ContainsKey(cell);

    public bool CanPlaceBuilding(Building prefab, Vector2Int cell)
    {
        if (prefab == null) return false;
        if (!IsInsideBounds(cell) || IsTileOccupied(cell)) return false;
        return prefab.CanBePlacedAt(cell);
    }

    public bool TryFindNearestValidCell(Building prefab, Vector3 targetWorldPos, out Vector2Int resultCell)
    {
        resultCell = Vector2Int.zero;
        if (prefab == null || floorGenerator == null) return false;

        bool found = false;
        float bestDistSqr = float.MaxValue;
        Vector2 target2D = new Vector2(targetWorldPos.x, targetWorldPos.y);

        for (int x = floorGenerator.MinX; x <= floorGenerator.MaxX; x++)
        {
            for (int y = floorGenerator.MinY; y <= floorGenerator.MaxY; y++)
            {
                Vector2Int candidate = new Vector2Int(x, y);
                if (!CanPlaceBuilding(prefab, candidate)) continue;

                Vector3 cellCenter = GridToWorldCenter(candidate);
                float distSqr = (new Vector2(cellCenter.x, cellCenter.y) - target2D).sqrMagnitude;
                if (distSqr < bestDistSqr)
                {
                    bestDistSqr = distSqr;
                    resultCell = candidate;
                    found = true;
                }
            }
        }

        return found;
    }

    public Building GetBuildingAt(Vector2Int cell)
    {
        buildingGrid.TryGetValue(cell, out Building building);
        return building;
    }

    public bool TryPlaceBuilding(Building prefab, Vector2Int cell, Direction dir)
    {
        if (!CanPlaceBuilding(prefab, cell))
            return false;

        if (!Factory.UI.EconomyState.TrySpend(prefab.BuildCost))
            return false;

        Vector3 spawnPos = GridToWorldCenter(cell);
        Building newBuilding = Instantiate(prefab, spawnPos, Quaternion.identity);

        buildingGrid.Add(cell, newBuilding);
        newBuilding.Initialize(cell, dir);
        return true;
    }

    public bool DetachBuilding(Vector2Int cell, out Building building)
    {
        if (!buildingGrid.TryGetValue(cell, out building) || building == null)
            return false;

        buildingGrid.Remove(cell);
        building.OnDemolish();
        return true;
    }

    public bool PlaceExistingBuilding(Building building, Vector2Int cell, Direction dir)
    {
        if (building == null || !CanPlaceBuilding(building, cell))
            return false;

        building.transform.position = GridToWorldCenter(cell);
        building.enabled = true;
        buildingGrid.Add(cell, building);
        building.Initialize(cell, dir);
        return true;
    }

    public bool SellBuilding(Vector2Int cell)
    {
        if (!buildingGrid.TryGetValue(cell, out Building building))
            return false;

        long refund = Factory.UI.EconomyState.GetDeleteRefund(building.BuildCost);
        RemoveBuilding(cell);
        Factory.UI.EconomyState.AddRiel(refund);
        return true;
    }

    public void RemoveBuilding(Vector2Int cell)
    {
        if (buildingGrid.TryGetValue(cell, out Building building))
        {
            buildingGrid.Remove(cell);
            building.OnDemolish();
            Destroy(building.gameObject);
        }
    }

    private void Update()
    {
        if (Mouse.current == null || mainCamera == null || grid == null) return;

        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();
        Vector3 mouseWorldPos = mainCamera.ScreenToWorldPoint(new Vector3(mouseScreenPos.x, mouseScreenPos.y, -mainCamera.transform.position.z));
        mouseWorldPos.z = 0f;

        Vector2Int cell = WorldToGrid(mouseWorldPos);
        Vector3 cellCenter = GridToWorldCenter(cell);

        Debug.DrawLine(mouseWorldPos, cellCenter, Color.green);
    }
}
