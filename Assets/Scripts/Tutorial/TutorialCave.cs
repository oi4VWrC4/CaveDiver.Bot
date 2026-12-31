using System.Collections.Generic;
using UnityEngine;

//The shape of the tutorial: one winding way from left to right that is always the same. All positions are tiles.
//Used from the background, so nothing in here may need Unity's main thread.
public class TutorialCave
{
    //Any number. Only decides how rough the rock looks.
    public const int Seed = 7;
    const int ChunksWide = 3;

    public static readonly Vector2 Start = CaveGenerator.SpotCenter(CaveLayout.Start);
    public static readonly Vector2 Wax = new Vector2(48, 12);
    public static readonly Vector2[] Batteries = { new Vector2(54, 15), new Vector2(57.5f, 13), new Vector2(55.5f, 11.5f) };
    //Next to the way, not on it.
    public static readonly Vector2[] Generators = { new Vector2(15.8f, 16.4f), new Vector2(91.4f, 16) };
    public static readonly Vector2 Fight = new Vector2(67, 26);
    public static readonly Vector2 Lurker = new Vector2(83.5f, 23);
    public static readonly Vector2 Chest = new Vector2(84, 8.5f);
    public static readonly Vector2 Lift = new Vector2(94, 15.5f);
    public static readonly Vector2 Core = new Vector2(96.5f, 28);

    //The way the player takes, for checking that it's open.
    public static readonly Vector2[] Way =
    {
        Start, new Vector2(27, 20), new Vector2(33, 14), new Vector2(45, 12), new Vector2(51, 12), new Vector2(55, 13.5f),
        new Vector2(60, 22), new Vector2(64, 25), new Vector2(74, 24), new Vector2(77, 18), new Vector2(87, 14),
        new Vector2(94, 14), new Vector2(98.5f, 20), Core
    };

    private struct Part
    {
        public Vector2 from;
        public Vector2 to;
        public float radius;
    }

    private readonly List<Part> parts = new List<Part>();

    public TutorialCave()
    {
        for (int i = 1; i < Way.Length; i++)
        {
            //The wax only holds in a narrow tunnel.
            bool hasWax = Way[i - 1].x < Wax.x && Way[i].x > Wax.x;
            Dig(Way[i - 1], Way[i], hasWax ? 1.3f : 1.7f);
        }
        Dig(new Vector2(87, 14), Chest, 1.7f);
        //Rooms
        Dig(Start, Start, 4.5f);
        Dig(new Vector2(55.5f, 13.5f), new Vector2(55.5f, 13.5f), 4);
        Dig(new Vector2(64, 25), new Vector2(66, 25.5f), 5);
        Dig(new Vector2(78, 21), new Vector2(82, 20), 5);
        Dig(Chest, Chest, 2.4f);
        Dig(new Vector2(94, 14), new Vector2(94, 14.5f), 4.2f);
        Dig(Core, Core, 2.8f);
    }

    public List<Vector2Int> GetChunks()
    {
        List<Vector2Int> chunks = new List<Vector2Int>();
        for (int x = 0; x < ChunksWide; x++)
        {
            chunks.Add(new Vector2Int(x, 0));
        }
        return chunks;
    }

    private void Dig(Vector2 from, Vector2 to, float radius)
    {
        parts.Add(new Part { from = from, to = to, radius = radius });
    }

    //x and y in isWall are relative to the corner of the chunk.
    public void Build(Vector2Int chunk, bool[,] isWall)
    {
        for (int x = 0; x < CaveChunk.Size; x++)
        {
            for (int y = 0; y < CaveChunk.Size; y++)
            {
                Vector2 tile = chunk * CaveChunk.Size + new Vector2(x + 0.5f, y + 0.5f);
                //Rooms get uneven edges, tunnels stay wide enough.
                float bump = (CaveMap.SmoothNoise(tile.x / 3f, tile.y / 3f, Seed) - 0.5f) * 1.6f;
                isWall[x, y] = !parts.Exists(part => DistanceTo(part, tile) < part.radius + (part.radius > 2 ? bump : 0));
            }
        }
    }

    private static float DistanceTo(Part part, Vector2 position)
    {
        Vector2 line = part.to - part.from;
        float along = line == Vector2.zero ? 0 : Mathf.Clamp01(Vector2.Dot(position - part.from, line) / line.sqrMagnitude);
        return Vector2.Distance(part.from + line * along, position);
    }
}