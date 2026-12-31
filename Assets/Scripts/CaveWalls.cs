using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

//Creates the GameObjects for the cave: the floor, and the walls with their colliders.
//Every chunk is made of square blocks, so digging only has to replace a few of them.
public class CaveWalls : MonoBehaviour
{
    [Tooltip("Has to use the CaveRock shader.")]
    public Material material;
    [Tooltip("Has to use the CaveRock shader.")]
    public Material floorMaterial;
    [Tooltip("How many tiles wide one copy of the rock texture is.")]
    public float textureSize = 4f;
    [Range(0, 3), Tooltip("How many tiles biomes fade into each other on both sides of the border.")]
    public int biomeBlend = 2;
    [Range(0f, 0.5f), Tooltip("How much lighter and darker patches the rock has.")]
    public float patchiness = 0.25f;
    [Range(0f, 0.3f), Tooltip("How uneven the cave edges are. 0 gives perfectly smooth curves.")]
    public float roughness = 0.15f;

    //One block. Everything except the GameObjects can be worked out in the background.
    public class BlockData
    {
        public Vector2Int block;
        //The biomes in this block, 4 at most. The amounts of a vertex are in the same order.
        public List<int> biomes;
        public CaveShape shape;
        public MeshData walls;
        //Only for new chunks, because digging doesn't change the floor.
        public MeshData floor;
        public GameObject wallObject;
        public GameObject floorObject;
    }

    public class MeshData
    {
        public List<Vector3> vertices;
        public List<int> triangles;
        public readonly List<Color> colors;
        public readonly List<Vector4> biomeAmounts;
        public readonly List<Vector2> textureCoordinates;

        //Knowing the size from the start leaves less garbage behind, which would make the game stutter.
        public MeshData(int vertexCount)
        {
            colors = new List<Color>(vertexCount);
            biomeAmounts = new List<Vector4>(vertexCount);
            textureCoordinates = new List<Vector2>(vertexCount);
        }
    }

    //In tiles. A chunk has to be a whole number of blocks.
    const int BlockSize = 12;
    const int BlocksPerChunk = CaveChunk.Size / BlockSize;
    //How many biomes the shader can mix. That's per block, a run can have more.
    const int MaxBiomes = 4;
    //The shape at a position depends on the tiles up to this far away.
    const int Reach = 2;
    const int FloorPointsPerTile = 2;
    //The same for every block.
    static readonly List<int> FloorTriangles = MakeFloorTriangles();

    private IList<CaveBiome> biomes;
    //The shader needs all textures of a block in one material. Blocks with the same biomes share it.
    private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    private readonly Dictionary<Vector2Int, GameObject> wallBlocks = new Dictionary<Vector2Int, GameObject>();
    private readonly Dictionary<Vector2Int, GameObject> floorBlocks = new Dictionary<Vector2Int, GameObject>();
    //Copies, because the background can't read the biomes themselves.
    private Color[] floorColors;
    private Color[] edgeColors;
    private Color[] insideColors;

    //Has to be called first. The region numbers of the cave are positions in this list.
    public void SetBiomes(IList<CaveBiome> biomes)
    {
        this.biomes = biomes;
        floorColors = new Color[biomes.Count];
        edgeColors = new Color[biomes.Count];
        insideColors = new Color[biomes.Count];
        for (int i = 0; i < biomes.Count; i++)
        {
            floorColors[i] = biomes[i].floorColor;
            edgeColors[i] = biomes[i].wallEdgeColor;
            insideColors[i] = biomes[i].wallInsideColor;
        }
    }

    private void OnDestroy()
    {
        foreach (Material copy in materials.Values)
        {
            Destroy(copy);
        }
    }

    private Material GetMaterial(Material original, List<int> blockBiomes, bool isFloor)
    {
        string key = (isFloor ? "Floor " : "Wall ") + string.Join(",", blockBiomes);
        if (materials.TryGetValue(key, out Material copy))
        {
            return copy;
        }
        copy = new Material(original) { name = key };
        bool hasGlow = false;
        for (int i = 0; i < blockBiomes.Count; i++)
        {
            CaveBiome biome = biomes[blockBiomes[i]];
            copy.SetTexture(i == 0 ? "_MainTex" : "_Biome" + i, isFloor ? biome.floorTexture : biome.wallTexture);
            //Without a texture the shader uses black, which means no glow.
            Texture glow = isFloor ? biome.floorGlow : biome.wallGlow;
            copy.SetTexture("_Glow" + i, glow);
            hasGlow |= glow != null;
        }
        //Leaves out the textures that aren't needed, which makes it a lot less work for weak graphics cards.
        SetKeyword(copy, "MORE_BIOMES", blockBiomes.Count > 1);
        SetKeyword(copy, "HAS_GLOW", hasGlow);
        materials[key] = copy;
        return copy;
    }

    private static void SetKeyword(Material material, string keyword, bool isOn)
    {
        if (isOn)
        {
            material.EnableKeyword(keyword);
        }
        else
        {
            material.DisableKeyword(keyword);
        }
    }

    //--- Which blocks ---

    static Vector2Int BlockAt(int x, int y)
    {
        Vector2Int chunk = CaveChunk.At(x, y);
        return chunk * BlocksPerChunk + new Vector2Int((x - chunk.x * CaveChunk.Size) / BlockSize, (y - chunk.y * CaveChunk.Size) / BlockSize);
    }

    static Vector2Int ChunkOf(Vector2Int block)
    {
        return CaveChunk.At(block.x * BlockSize, block.y * BlockSize);
    }

    //The blocks that look different when these tiles change.
    public static List<Vector2Int> FindBlocks(CaveMap map, List<Vector2Int> changedTiles)
    {
        List<Vector2Int> blocks = new List<Vector2Int>();
        foreach (Vector2Int tile in changedTiles)
        {
            for (int x = -Reach; x <= Reach; x += Reach)
            {
                for (int y = -Reach; y <= Reach; y += Reach)
                {
                    Vector2Int block = BlockAt(tile.x + x, tile.y + y);
                    if (!blocks.Contains(block) && map.GetChunk(ChunkOf(block)) != null)
                    {
                        blocks.Add(block);
                    }
                }
            }
        }
        return blocks;
    }

    //The blocks of a new chunk, and the ones of other chunks that touch it.
    public static List<Vector2Int> FindBlocks(CaveMap map, Vector2Int newChunk)
    {
        List<Vector2Int> blocks = new List<Vector2Int>();
        for (int x = -1; x <= BlocksPerChunk; x++)
        {
            for (int y = -1; y <= BlocksPerChunk; y++)
            {
                Vector2Int block = newChunk * BlocksPerChunk + new Vector2Int(x, y);
                if (map.GetChunk(ChunkOf(block)) != null)
                {
                    blocks.Add(block);
                }
            }
        }
        return blocks;
    }

    //--- Making blocks ---

    public static bool UsesLinearColors => QualitySettings.activeColorSpace == ColorSpace.Linear;

    //Right away, in one frame. Only meant for a few blocks while playing.
    public void ReplaceBlocks(CaveMap map, int seed, List<Vector2Int> changedBlocks)
    {
        List<BlockData> newBlocks = Prepare(map, seed, UsesLinearColors, changedBlocks);
        newBlocks.ForEach(CreateBlock);
        UseBlocks(newBlocks);
    }

    //To replace blocks smoothly: Prepare, then CreateBlock for each, then UseBlocks. They can be spread over several frames.
    //Prepare is slow but works in the background. That's why it can't look up the color space itself.
    //Blocks that have no floor yet get one if their chunk is one of newChunks.
    //In the background it should leave most of the processor to the game, so use a low number of threads there. -1 uses all.
    public List<BlockData> Prepare(CaveMap map, int seed, bool linearColors, List<Vector2Int> changedBlocks, ICollection<Vector2Int> newChunks = null, int threads = -1)
    {
        BlockData[] result = new BlockData[changedBlocks.Count];
        ForAll(result.Length, threads, i =>
        {
            bool needsFloor = newChunks != null && newChunks.Contains(ChunkOf(changedBlocks[i]));
            result[i] = PrepareBlock(map, seed, linearColors, changedBlocks[i], needsFloor);
        });
        return new List<BlockData>(result);
    }

    //Uses several threads, except in browsers: those have only one, and Parallel.For would freeze the game there forever.
    public static void ForAll(int count, int threads, System.Action<int> work)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        for (int i = 0; i < count; i++)
        {
            work(i);
        }
#else
        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = threads }, work);
#endif
    }

    //The same without a background thread, one block per step. For browsers, which don't have any.
    public IEnumerable<object> PrepareInSteps(CaveMap map, int seed, bool linearColors, List<Vector2Int> changedBlocks, ICollection<Vector2Int> newChunks, List<BlockData> result)
    {
        foreach (Vector2Int block in changedBlocks)
        {
            result.Add(PrepareBlock(map, seed, linearColors, block, newChunks.Contains(ChunkOf(block))));
            yield return null;
        }
    }

    BlockData PrepareBlock(CaveMap map, int seed, bool linearColors, Vector2Int block, bool needsFloor)
    {
        RectInt tiles = new RectInt(block * BlockSize, Vector2Int.one * BlockSize);
        CaveShape shape = new CaveShape(map, roughness, seed, tiles);
        BlockData data = new BlockData { block = block, shape = shape };
        Vector4[,] tileBiomes = MixBiomes(map.GetChunk(ChunkOf(block)), tiles, out data.biomes);

        data.walls = new MeshData(shape.vertices.Count) { vertices = shape.vertices, triangles = shape.triangles };
        for (int i = 0; i < shape.vertices.Count; i++)
        {
            //Light at the edge and quickly darker inside, so the outline of the cave stands out.
            Vector4 amounts = data.biomes.Count == 1 ? OnlyOne : BiomesAt(tileBiomes, tiles, shape.vertices[i]);
            Color color = Color.Lerp(Mix(edgeColors, data.biomes, amounts), Mix(insideColors, data.biomes, amounts), Mathf.Sqrt(shape.depths[i]));
            AddLook(data.walls, shape.vertices[i], amounts, color, seed, linearColors);
        }

        if (needsFloor)
        {
            data.floor = PrepareFloor(tiles, data.biomes, tileBiomes, seed + 7, linearColors);
        }
        return data;
    }

    MeshData PrepareFloor(RectInt tiles, List<int> blockBiomes, Vector4[,] tileBiomes, int seed, bool linearColors)
    {
        const int points = BlockSize * FloorPointsPerTile + 1;
        MeshData floor = new MeshData(points * points) { vertices = new List<Vector3>(points * points), triangles = FloorTriangles };
        for (int y = 0; y < points; y++)
        {
            for (int x = 0; x < points; x++)
            {
                Vector3 position = new Vector3(tiles.x + (float)x / FloorPointsPerTile, tiles.y + (float)y / FloorPointsPerTile, 0);
                Vector4 amounts = blockBiomes.Count == 1 ? OnlyOne : BiomesAt(tileBiomes, tiles, position);
                floor.vertices.Add(position);
                AddLook(floor, position, amounts, Mix(floorColors, blockBiomes, amounts), seed, linearColors);
            }
        }
        return floor;
    }

    static List<int> MakeFloorTriangles()
    {
        const int points = BlockSize * FloorPointsPerTile + 1;
        List<int> triangles = new List<int>();
        for (int y = 0; y < points - 1; y++)
        {
            for (int x = 0; x < points - 1; x++)
            {
                int corner = y * points + x;
                triangles.AddRange(new[] { corner, corner + points, corner + points + 1, corner, corner + points + 1, corner + 1 });
            }
        }
        return triangles;
    }

    void AddLook(MeshData mesh, Vector3 position, Vector4 amounts, Color color, int seed, bool linearColors)
    {
        mesh.biomeAmounts.Add(amounts);
        mesh.textureCoordinates.Add(position / textureSize);
        mesh.colors.Add(AddPatches(color, position, seed, linearColors));
    }

    static readonly Vector4 OnlyOne = new Vector4(1, 0, 0, 0);

    //How much of each biome every tile has, for the block and one tile around it. Null if there is only one biome.
    //Averaging with the tiles around it makes the biomes fade into each other.
    Vector4[,] MixBiomes(CaveChunk chunk, RectInt tiles, out List<int> blockBiomes)
    {
        int size = BlockSize + 2;
        //Most blocks are completely in one biome.
        int only = chunk.RegionAt(tiles.x - 1 - biomeBlend, tiles.y - 1 - biomeBlend);
        bool isMixed = false;
        for (int x = -1 - biomeBlend; x <= BlockSize + biomeBlend && !isMixed; x++)
        {
            for (int y = -1 - biomeBlend; y <= BlockSize + biomeBlend && !isMixed; y++)
            {
                isMixed = chunk.RegionAt(tiles.x + x, tiles.y + y) != only;
            }
        }
        if (!isMixed)
        {
            blockBiomes = new List<int> { only };
            return null;
        }

        int[,,] counts = new int[size, size, floorColors.Length];
        int[] totals = new int[floorColors.Length];
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {

                for (int nearX = x - biomeBlend; nearX <= x + biomeBlend; nearX++)
                {
                    for (int nearY = y - biomeBlend; nearY <= y + biomeBlend; nearY++)
                    {
                        int region = chunk.RegionAt(tiles.x - 1 + nearX, tiles.y - 1 + nearY);
                        counts[x, y, region]++;
                        totals[region]++;
                    }
                }
            }
        }

        //More than 4 in one block is very rare. Then the smallest ones are left out.
        blockBiomes = new List<int>();
        for (int i = 0; i < totals.Length; i++)
        {
            if (totals[i] > 0)
            {
                blockBiomes.Add(i);
            }
        }
        while (blockBiomes.Count > MaxBiomes)
        {
            int smallest = blockBiomes[0];
            foreach (int biome in blockBiomes)
            {
                smallest = totals[biome] < totals[smallest] ? biome : smallest;
            }
            blockBiomes.Remove(smallest);
        }

        Vector4[,] amounts = new Vector4[size, size];
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float total = 0;
                for (int i = 0; i < blockBiomes.Count; i++)
                {
                    amounts[x, y][i] = counts[x, y, blockBiomes[i]];
                    total += amounts[x, y][i];
                }
                amounts[x, y] = total > 0 ? amounts[x, y] / total : new Vector4(1, 0, 0, 0);
            }
        }
        return amounts;
    }

    //Changes gradually between the centers of tiles.
    static Vector4 BiomesAt(Vector4[,] tileBiomes, RectInt tiles, Vector2 position)
    {
        float x = Mathf.Clamp(position.x + 0.5f - tiles.x, 0, tileBiomes.GetLength(0) - 1.01f);
        float y = Mathf.Clamp(position.y + 0.5f - tiles.y, 0, tileBiomes.GetLength(1) - 1.01f);
        int tileX = (int)x;
        int tileY = (int)y;
        Vector4 bottom = Vector4.Lerp(tileBiomes[tileX, tileY], tileBiomes[tileX + 1, tileY], x - tileX);
        Vector4 top = Vector4.Lerp(tileBiomes[tileX, tileY + 1], tileBiomes[tileX + 1, tileY + 1], x - tileX);
        return Vector4.Lerp(bottom, top, y - tileY);
    }

    static Color Mix(Color[] colors, List<int> blockBiomes, Vector4 amounts)
    {
        Color mixed = Color.clear;
        for (int i = 0; i < blockBiomes.Count; i++)
        {
            mixed += colors[blockBiomes[i]] * amounts[i];
        }
        return mixed;
    }

    Color AddPatches(Color color, Vector3 position, int seed, bool linearColors)
    {
        //Mix big patches with small ones.
        float noise = CaveMap.SmoothNoise(position.x * 0.4f, position.y * 0.4f, seed) * 0.6f
            + CaveMap.SmoothNoise(position.x * 1.7f, position.y * 1.7f, seed) * 0.4f;
        float brightness = 1 + (noise - 0.5f) * 2 * patchiness;
        color = new Color(color.r * brightness, color.g * brightness, color.b * brightness, 1);
        //Unity converts sprite colors for us, but not the colors of a mesh.
        return linearColors ? color.linear : color;
    }

    //--- Showing blocks ---

    //The new block stays invisible until UseBlocks.
    public void CreateBlock(BlockData data)
    {
        if (data.floor != null)
        {
            data.floorObject = CreateMeshObject("Cave Floor", data.floor, GetMaterial(floorMaterial, data.biomes, true), 2f, -10);
        }
        if (data.shape.triangles.Count == 0)
        {
            return;
        }
        //Further back than the characters (who are at z = 0), so they are always drawn on top.
        data.wallObject = CreateMeshObject("Cave Walls", data.walls, GetMaterial(material, data.biomes, false), 1f, -5);

        //Added while it's still off, so the collider is only calculated once.
        //Outlines inside other ones cut out the caves, and the ones inside those are boulders.
        PolygonCollider2D wallCollider = data.wallObject.AddComponent<PolygonCollider2D>();
        wallCollider.pathCount = data.shape.outlines.Count;
        for (int i = 0; i < data.shape.outlines.Count; i++)
        {
            wallCollider.SetPath(i, data.shape.outlines[i]);
        }
    }

    public void UseBlocks(List<BlockData> newBlocks)
    {
        newBlocks.ForEach(UseBlock);
    }

    public void UseBlock(BlockData data)
    {
        Replace(wallBlocks, data.block, data.wallObject);
        if (data.floorObject != null)
        {
            Replace(floorBlocks, data.block, data.floorObject);
        }
    }

    //For blocks that were created but not used after all.
    public void DiscardBlocks(List<BlockData> newBlocks)
    {
        foreach (BlockData data in newBlocks)
        {
            ClearObject(data.wallObject);
            ClearObject(data.floorObject);
        }
    }

    //One block per step, to spread it over several frames.
    public IEnumerable<object> RemoveChunk(Vector2Int chunk)
    {
        for (int x = 0; x < BlocksPerChunk; x++)
        {
            for (int y = 0; y < BlocksPerChunk; y++)
            {
                Vector2Int block = chunk * BlocksPerChunk + new Vector2Int(x, y);
                Replace(wallBlocks, block, null);
                Replace(floorBlocks, block, null);
                yield return null;
            }
        }
    }

    static void Replace(Dictionary<Vector2Int, GameObject> blocks, Vector2Int block, GameObject newObject)
    {
        blocks.TryGetValue(block, out GameObject old);
        ClearObject(old);
        blocks.Remove(block);
        if (newObject != null)
        {
            blocks[block] = newObject;
            newObject.SetActive(true);
        }
    }

    static void ClearObject(GameObject old)
    {
        if (old != null)
        {
            //Meshes made in code aren't cleaned up automatically.
            Destroy(old.GetComponent<MeshFilter>().sharedMesh);
            //Destroy waits until the end of the frame, so turn it off to never have two blocks in one place.
            old.SetActive(false);
            Destroy(old);
        }
    }

    GameObject CreateMeshObject(string objectName, MeshData data, Material meshMaterial, float depth, int sortingOrder)
    {
        Mesh mesh = new Mesh { name = objectName };
        //The default format only allows 65535 vertices.
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(data.vertices);
        mesh.SetColors(data.colors);
        mesh.SetUVs(0, data.textureCoordinates);
        mesh.SetUVs(1, data.biomeAmounts);
        mesh.SetTriangles(data.triangles, 0);

        GameObject meshObject = new GameObject(objectName);
        meshObject.SetActive(false);
        meshObject.transform.SetParent(transform, false);
        meshObject.transform.localPosition = new Vector3(0, 0, depth);
        meshObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer meshRenderer = meshObject.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = meshMaterial;
        meshRenderer.sortingOrder = sortingOrder;
        return meshObject;
    }
}
