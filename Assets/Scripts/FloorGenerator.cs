using System;
using System.Collections.Generic;
using UnityEditor.VersionControl;
using UnityEngine;
using UnityEngine.Tilemaps;


public class FloorGenerator : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    [SerializeField] private GameObject floorTile;
    [SerializeField] public Vector3 center = new Vector3(0,0,0);
    
    [SerializeField] public int width = 15;

    [SerializeField] public int height = 15;

    readonly public double tileSize = 3;

    void Start()
    {
        if(floorTile == null) throw new Exception("Floor Tile need to present in FloorGenerator");
        InitFloor();
    }

    void InitFloor()
    {
        double diagonalLength = Math.Sqrt(width*width + height*height);
        Vector3 tilePosition = new Vector3(0, (float)diagonalLength/2, 1000);


        for(int i = 0; i < height ; i++)
        {
            for(int j = 0; j < i + 1 ; j++)
            {
                Instantiate(floorTile, tilePosition, Quaternion.identity);

                tilePosition.x += (float)tileSize;
            }
            tilePosition.x -= (float)tileSize * (i + 1.5f);
            tilePosition.y -= (float)tileSize/4;
        }

        for(int i = height - 1; i >= 0 ; i--)
        {
            for(int j = 0; j < i + 1 ; j++)
            {
                Instantiate(floorTile, tilePosition, Quaternion.identity);

                tilePosition.x += (float)tileSize;
            }
            tilePosition.x -= (float)tileSize * (i + 0.5f);
            tilePosition.y -= (float)tileSize/4;
        }
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
