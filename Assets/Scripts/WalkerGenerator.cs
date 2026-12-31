using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Tilemaps;

public class WalkerGenerator : MonoBehaviour
{
    public enum Grid
    {
        FLOOR,
        WALL,
        EMPTY
    }
    public Grid[,] gridHandler;
    public List<WalkerObject> Walkers;
    public Tilemap tilemap_floor;
    public Tilemap tilemap_walls;
    public Tile floor;
    public Tile wall;
    public int mapWidth = 100;
    public int mapHeight = 100;
    public int maximumWalkers = 20;
    public float fillPercentage = 0.4f;
    public int tileCount = default;
    //One monster spawns for every this many new floor tiles.
    public int floorTilesPerMonster = 18;
    //No monsters spawn within this many tiles of where the player starts.
    public float safeRadius = 5f;
    private int floorTilesSinceMonster = 0;
    private Vector3Int startTile;
    public GameObject monster1, monster2, monster3;
    public bool complete = false;
    private Rigidbody2D playerRigidbody;

    //The whole map is built in Awake, which runs before any Start or Update, so it's finished before the player can move.
    private void Awake()
    {
        if (tilemap_floor == null || tilemap_walls == null || floor == null || wall == null
            || monster1 == null || monster2 == null || monster3 == null)
        {
            Debug.LogWarning("WalkerGenerator is missing tilemap, tile or monster references, so no map will be generated.", this);
            enabled = false;
            return;
        }

        Inventory player = FindAnyObjectByType<Inventory>();
        if (player != null)
        {
            playerRigidbody = player.GetComponent<Rigidbody2D>();
        }
        InitializeGrid();
        CreateFloors();
        CreateWalls();

        //Put the player in the middle of the start room so they can never begin inside a wall.
        if (player != null)
        {
            Vector3 startPosition = tilemap_floor.GetCellCenterWorld(startTile);
            startPosition.z = player.transform.position.z;
            player.transform.position = startPosition;
        }
        complete = true;
    }

    private void SpawnMonster(Vector3Int tilePosition)
    {
        GameObject[] monsters = { monster1, monster2, monster3 };
        GameObject enemy = Instantiate(monsters[Random.Range(0, monsters.Length)]);
        //Use the middle of the tile. The tile's own coordinates are its corner, which can overlap a wall.
        enemy.transform.position = (Vector2)tilemap_floor.GetCellCenterWorld(tilePosition);

        //Prefabs can't store a reference to the player in the scene, so it has to be filled in after spawning.
        if (enemy.TryGetComponent(out ChaserNPC chaser))
        {
            chaser.playerRigidbody = playerRigidbody;
        }
        if (enemy.TryGetComponent(out AvoiderNPC avoider))
        {
            avoider.playerRigidbody = playerRigidbody;
        }
        if (enemy.TryGetComponent(out FollowerNPC follower))
        {
            follower.playerRigidbody = playerRigidbody;
        }
    }

    private void InitializeGrid()
    {
        gridHandler = new Grid[mapWidth, mapHeight];
        for (int x = 0; x < gridHandler.GetLength(0); x++)
        {
            for (int y = 0; y < gridHandler.GetLength(1); y++)
            {
                gridHandler[x, y] = Grid.EMPTY;
            }
        }
        Walkers = new List<WalkerObject>();
        startTile = new Vector3Int(gridHandler.GetLength(0) / 2, gridHandler.GetLength(1) / 2, 0);
        Walkers.Add(new WalkerObject(new Vector2(startTile.x, startTile.y), GetDirection(), 0.5f));

        //Start with a 3x3 room so the player has space to move.
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                PlaceFloor(startTile + new Vector3Int(x, y, 0));
            }
        }
    }

    private void PlaceFloor(Vector3Int position)
    {
        tilemap_floor.SetTile(position, floor);
        gridHandler[position.x, position.y] = Grid.FLOOR;
        tileCount++;
    }

    private Vector2 GetDirection()
    {
        int choice = Mathf.FloorToInt(UnityEngine.Random.value * 3.99f);
        switch (choice)
        {
            case 0: return Vector2.down;
            case 1: return Vector2.up;
            case 2: return Vector2.left;
            case 3: return Vector2.right;
            default: return Vector2.zero;


        }
    }

    void CreateFloors()
    {
        //Walkers never reach the outer edge, so asking for more floor than the inside of the map would loop forever.
        int insideTiles = (mapWidth - 2) * (mapHeight - 2);
        int targetTiles = Mathf.Min(Mathf.CeilToInt(gridHandler.Length * fillPercentage), insideTiles);

        while (tileCount < targetTiles)
        {
            foreach (WalkerObject curWalker in Walkers)
            {
                //Dig 2x2 tiles at a time. The player nearly fills a tile, so they would get stuck in 1 wide paths.
                for (int i = 0; i < 4; i++)
                {
                    Vector3Int curPos = new Vector3Int((int)curWalker.position.x + i % 2, (int)curWalker.position.y + i / 2, 0);
                    if (gridHandler[curPos.x, curPos.y] != Grid.FLOOR)
                    {
                        PlaceFloor(curPos);
                        floorTilesSinceMonster++;

                        if (floorTilesSinceMonster >= floorTilesPerMonster && Vector3Int.Distance(curPos, startTile) > safeRadius)
                        {
                            SpawnMonster(curPos);
                            floorTilesSinceMonster = 0;
                        }
                    }
                }
            }
            ChanceToRemove();
            ChanceToRedirect();
            ChanceToCreate();
            UpdatePosition();
        }
    }
    void ChanceToRemove()
    {
        int updatedCount = Walkers.Count;
        for (int i = 0; i < updatedCount; i++)
        {
            if (UnityEngine.Random.value < Walkers[i].chanceToChange && Walkers.Count > 1)
            {
                Walkers.RemoveAt(i);
                break;
            }
        }
    }

    void ChanceToRedirect()
    {
        for (int i = 0; i < Walkers.Count; i++)
        {
            if (UnityEngine.Random.value < Walkers[i].chanceToChange)
            {
                WalkerObject curWalker = Walkers[i];
                curWalker.direction = GetDirection();
                Walkers[i] = curWalker;
            }
        }
    }

    void ChanceToCreate()
    {
        int updatedCount = Walkers.Count;
        for (int i = 0; i < updatedCount; i++)
        {
            if (UnityEngine.Random.value < Walkers[i].chanceToChange && Walkers.Count < maximumWalkers)
            {
                Vector2 newDirection = GetDirection();
                Vector2 newPosition  = Walkers[i].position;
                WalkerObject newWalker = new WalkerObject(newPosition, newDirection, 0.5f);
                Walkers.Add(newWalker);
            }
        }
    }

    void UpdatePosition()
    {
        for (int i = 0; i < Walkers.Count;i++)
        {
            WalkerObject foundWalker = Walkers[i];
            foundWalker.position += foundWalker.direction;
            foundWalker.position.x = Mathf.Clamp(foundWalker.position.x, 1, gridHandler.GetLength(0) - 3);
            foundWalker.position.y = Mathf.Clamp(foundWalker.position.y, 1, gridHandler.GetLength(1) - 3);
            Walkers[i] = foundWalker;
        }
    }
    
    void CreateWalls()
    {
        for (int x = 0; x < gridHandler.GetLength(0); x++)
        {
            for (int y = 0; y < gridHandler.GetLength(1); y++)
            {
                if (gridHandler[x, y] == Grid.FLOOR)
                {
                    PlaceWallIfEmpty(x + 1, y);
                    PlaceWallIfEmpty(x - 1, y);
                    PlaceWallIfEmpty(x, y + 1);
                    PlaceWallIfEmpty(x, y - 1);
                }
            }
        }
    }

    void PlaceWallIfEmpty(int x, int y)
    {
        if (gridHandler[x, y] == Grid.EMPTY)
        {
            tilemap_walls.SetTile(new Vector3Int(x, y, 0), wall);
            gridHandler[x, y] = Grid.WALL;
        }
    }
}
