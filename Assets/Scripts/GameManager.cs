using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;



public class GameManager : MonoBehaviour
{
    [SerializeField] private FloorGenerator floorGenerator;

    [SerializeField] private Grid grid;
    private List<List<Building>> buildingsGrid;

    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {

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



    // Update is called once per frame
    void Update()
    {
        Debug.Log(Mouse.current.position);
        Vector3 mouseWorldPos = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        Debug.Log(mouseWorldPos);

        Vector2Int cell = WorldToGrid(mouseWorldPos);

        Debug.Log(cell);

        Vector3 cellCenter = GridToWorldCenter(cell);

        Debug.Log(cellCenter);
    }
}
