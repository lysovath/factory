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
        return grid.GetCellCenterWorld(new Vector3Int(cell.x, cell.y, 0));
    }

    public bool IsTileOccupied(Vector2Int cell) => buildingGrid.ContainsKey(cell);

    public Building GetBuildingAt(Vector2Int cell)
    {
        buildingGrid.TryGetValue(cell, out Building building);
        return building;
    }

    public bool TryPlaceBuilding(Building prefab, Vector2Int cell, Direction dir)
    {
        if (IsTileOccupied(cell) || !prefab.CanBePlacedAt(cell))
            return false;

        Vector3 spawnPos = GridToWorldCenter(cell);
        Building newBuilding = Instantiate(prefab, spawnPos, Quaternion.identity);

        buildingGrid.Add(cell, newBuilding);
        newBuilding.Initialize(cell, dir);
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
        if (Mouse.current == null) return;

        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();
        Vector3 mouseWorldPos = mainCamera.ScreenToWorldPoint(mouseScreenPos);
        mouseWorldPos.z = 0f;

        Vector2Int cell = WorldToGrid(mouseWorldPos);
        Vector3 cellCenter = GridToWorldCenter(cell);

        Debug.DrawLine(mouseWorldPos, cellCenter, Color.green);
    }
}
