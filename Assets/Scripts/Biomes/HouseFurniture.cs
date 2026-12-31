using System.Collections.Generic;
using UnityEngine;

//Turns the houses CaveChunkBuilder made into places where someone used to live: doors, windows, and furniture.
[RequireComponent(typeof(CaveDecorator))]
public class HouseFurniture : MonoBehaviour
{
    public HouseDoor doorPrefab;
    public Sprite darkWindow;
    public Sprite litWindow;
    public Sprite litWindowGlow;
    [Range(0f, 1f), Tooltip("Windows with someone behind them.")]
    public float litChance = 0.1f;
    public Sprite table;
    public Sprite chair;
    [Tooltip("Lies around in the corners.")]
    public Sprite[] belongings;
    public GameObject chestPrefab;
    [Range(0f, 1f)]
    public float chestChance = 0.2f;

    //Every step is meant to be done in a different frame.
    public IEnumerable<object> Furnish(CaveChunk chunk, Transform parent, CaveDecorator decorator)
    {
        foreach (CaveHouse house in chunk.houses)
        {
            foreach (Vector2Int door in house.doors)
            {
                Instantiate(doorPrefab, new Vector3(door.x + 1, door.y + 0.5f, 0), Quaternion.identity, parent);
            }
            foreach (Vector2Int window in house.windows)
            {
                AddWindow(window, parent, decorator);
            }
            AddFurniture(chunk, house, parent, decorator);
            yield return null;
        }
    }

    private void AddWindow(Vector2Int tile, Transform parent, CaveDecorator decorator)
    {
        bool isLit = Random.value < litChance;
        Vector2 position = new Vector2(tile.x + 0.5f, tile.y + 0.5f);
        //In front of the wall.
        SpriteRenderer window = decorator.AddSprite(isLit ? litWindow : darkWindow, position, 0, 0.9f, -4, parent);
        if (isLit)
        {
            decorator.AddGlow(litWindowGlow, window, -3);
        }
    }

    private void AddFurniture(CaveChunk chunk, CaveHouse house, Transform parent, CaveDecorator decorator)
    {
        List<Vector2Int> spots = new List<Vector2Int>(house.spots);
        if (spots.Count == 0)
        {
            return;
        }
        Vector2 middle = CaveGenerator.SpotCenter(spots[Random.Range(0, spots.Count)]);
        decorator.AddSprite(table, middle, Random.Range(-8f, 8f), 1, -9, parent);
        int chairs = Random.Range(1, 4);
        for (int i = 0; i < chairs; i++)
        {
            Vector2 side = Quaternion.Euler(0, 0, i * 360f / chairs + Random.Range(0f, 90f)) * Vector2.right * 0.75f;
            //Some have fallen over.
            float tilt = Random.value < 0.3f ? 90 : Random.Range(-12f, 12f);
            if (!chunk.IsWall(Mathf.FloorToInt(middle.x + side.x), Mathf.FloorToInt(middle.y + side.y)))
            {
                decorator.AddSprite(chair, middle + side, tilt, 0.9f, -9, parent);
            }
        }
        if (Random.value < 0.6f)
        {
            Vector2 place = CaveGenerator.SpotCenter(spots[Random.Range(0, spots.Count)]);
            decorator.AddSprite(belongings[Random.Range(0, belongings.Length)], place, Random.Range(-25f, 25f), 0.9f, -8, parent);
        }
        //Not in houses that were rebuilt after the player left, so walking back and forth isn't worth it.
        if (!house.isRebuilt && Random.value < chestChance)
        {
            Instantiate(chestPrefab, CaveGenerator.SpotCenter(spots[Random.Range(0, spots.Count)]), Quaternion.identity);
        }
    }
}
