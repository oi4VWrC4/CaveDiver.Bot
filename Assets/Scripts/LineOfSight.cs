using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

//Hides everything the player can't see because a wall is in the way.
//
//It casts rays from the player in every direction. Everything behind the first wall a ray hits is covered with black.
//The first bit of the wall fades to black instead, so its edge still catches the light.
//This needs no setup for the walls: it always uses their current colliders, even if the cave changes.
public class LineOfSight : MonoBehaviour
{
    public Material darknessMaterial;
    [Tooltip("How many tiles deep the light reaches into a wall.")]
    public float wallGlowDepth = 0.9f;
    [Tooltip("Rays in a full circle. More follows curved walls better but is slower.")]
    public int rayCount = 360;
    [Tooltip("How far the darkness reaches. Has to be further than the corner of the screen.")]
    public float range = 25f;
    public int sortingOrder = 100;

    //Extra rays used to find exactly where a wall ends.
    const int EdgeSteps = 7;

    private struct RayResult
    {
        public Vector2 direction;
        public float angle;
        public float wallStart;  //where the wall begins
        public float darkStart;  //where it's completely dark
        public bool hit;
    }

    private Mesh mesh;
    private GameObject darkness;
    private ContactFilter2D wallFilter;
    private readonly RaycastHit2D[] hits = new RaycastHit2D[1];
    private readonly List<RayResult> rays = new List<RayResult>();
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color32> colors = new List<Color32>();
    private readonly List<int> triangles = new List<int>();
    private Vector2 origin;
    //Rays only have to reach the corners of the screen. Behind that it's dark without looking for walls.
    private float castDistance;
    private int connectedRays;
    private CaveMap shownMap;
    private float shownZoom;
    private float nextCheck;
    private Camera view;
    private CaveGenerator generator;

    private void Start()
    {
        view = Camera.main;
        generator = FindAnyObjectByType<CaveGenerator>();
        //CaveWalls puts the walls at z = 1 and everything else is at 0, so this makes the rays ignore characters and items.
        wallFilter = new ContactFilter2D { useTriggers = false };
        wallFilter.SetDepth(0.5f, 1.5f);

        mesh = new Mesh { name = "Darkness" };
        mesh.MarkDynamic();
        darkness = new GameObject("Darkness");
        darkness.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer meshRenderer = darkness.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = darknessMaterial;
        meshRenderer.sortingOrder = sortingOrder;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    //Without this component there is no darkness either.
    private void OnEnable()
    {
        if (darkness != null)
        {
            darkness.SetActive(true);
        }
    }

    private void OnDisable()
    {
        if (darkness != null)
        {
            darkness.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        Destroy(mesh);
        Destroy(darkness);
    }

    //LateUpdate runs after everything has moved.
    private void LateUpdate()
    {
        Rebuild();
    }

    public void Rebuild()
    {
        Vector2 position = transform.position;
        CaveMap map = generator != null ? generator.Map : null;
        float zoom = view != null ? view.orthographicSize * view.aspect : 0;
        //Standing still, the shadows stay the same. It still looks a few times per second, because doors and wax can open.
        if (position == origin && map == shownMap && zoom == shownZoom && Time.unscaledTime < nextCheck)
        {
            return;
        }
        shownMap = map;
        shownZoom = zoom;
        nextCheck = Time.unscaledTime + 0.05f;

        origin = position;
        castDistance = range;
        if (view != null && view.orthographic)
        {
            //The camera can be a bit behind the player.
            Vector2 corner = new Vector2(view.orthographicSize * view.aspect, view.orthographicSize);
            castDistance = Mathf.Min(corner.magnitude + Vector2.Distance(view.transform.position, origin) + 0.5f, range);
        }
        rays.Clear();
        vertices.Clear();
        colors.Clear();

        //Only every second ray is needed along a wall. Corners get extra ones that find exactly where they are.
        int count = rayCount / 2;
        RayResult first = Cast(0);
        RayResult previous = first;
        rays.Add(first);
        for (int i = 1; i <= count; i++)
        {
            RayResult current = i < count ? Cast(i * 2 * Mathf.PI / count) : first;
            current.angle = i * 2 * Mathf.PI / count;
            if (IsEdgeBetween(previous, current))
            {
                AddEdge(previous, current);
            }
            rays.Add(current);
            previous = current;
        }

        for (int i = 0; i < rays.Count; i++)
        {
            RayResult ray = rays[i];
            ray.darkStart = ray.wallStart + SmoothGlow(i);
            AddToMesh(ray);
        }

        //The points are always connected in the same way, so that only changes with the number of rays.
        bool isSameSize = connectedRays == rays.Count;
        if (!isSameSize)
        {
            mesh.Clear();
        }
        mesh.SetVertices(vertices);
        if (!isSameSize)
        {
            connectedRays = rays.Count;
            mesh.SetColors(colors);
            //6 for each of the 2 quads. The list only ever grows, and the mesh gets as much of it as it needs.
            const int perRay = 12;
            for (int i = triangles.Count / perRay + 1; i < rays.Count; i++)
            {
                Connect(i * 3);
            }
            mesh.SetTriangles(triangles, 0, (rays.Count - 1) * perRay, 0, false);
        }
        mesh.bounds = new Bounds(origin, Vector3.one * range * 2);
    }

    private RayResult Cast(float angle)
    {
        RayResult result = new RayResult
        {
            angle = angle,
            direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)),
            wallStart = castDistance,
            darkStart = castDistance
        };
        if (Physics2D.Raycast(origin, result.direction, wallFilter, hits, castDistance) == 0)
        {
            return result;
        }

        result.hit = true;
        result.wallStart = hits[0].distance;
        //Light that hits a wall at an angle has to travel further to get equally deep.
        float straightness = Mathf.Max(-Vector2.Dot(hits[0].normal, result.direction), 0.3f);
        float glow = wallGlowDepth / straightness;

        //Look back from the end of the glow. If that point is already past the wall, the wall is thin, so stop at its far side.
        Vector2 glowEnd = origin + result.direction * (result.wallStart + glow);
        if (!IsDeepInRock(glowEnd) && Physics2D.Raycast(glowEnd, -result.direction, wallFilter, hits, glow) > 0)
        {
            glow -= hits[0].distance;
        }
        result.darkStart = Mathf.Min(result.wallStart + Mathf.Max(glow, 0.02f), range);
        return result;
    }

    //Most walls are thick, and looking that up is a lot faster than another ray. False if it isn't sure.
    private bool IsDeepInRock(Vector2 position)
    {
        if (generator == null || !generator.isActiveAndEnabled || generator.Map == null)
        {
            return false;
        }
        CaveMap map = generator.Map;
        int tileX = Mathf.FloorToInt(position.x);
        int tileY = Mathf.FloorToInt(position.y);
        for (int x = tileX - 1; x <= tileX + 1; x++)
        {
            for (int y = tileY - 1; y <= tileY + 1; y++)
            {
                if (!map.IsWall(x, y))
                {
                    return false;
                }
            }
        }
        return true;
    }

    private static bool IsEdgeBetween(RayResult a, RayResult b)
    {
        return a.hit != b.hit || Mathf.Abs(a.wallStart - b.wallStart) > 0.4f || Mathf.Abs(a.darkStart - b.darkStart) > 0.6f;
    }

    //Two rays next to each other ended up at very different distances, so there is a corner between them.
    //Keep halving the gap to find it, otherwise the edge of the shadow would jump around while moving.
    //Stops early if there is no real corner, only a wall that is far from straight on.
    private void AddEdge(RayResult a, RayResult b)
    {
        for (int i = 0; i < EdgeSteps && IsEdgeBetween(a, b); i++)
        {
            RayResult middle = Cast((a.angle + b.angle) / 2);
            if (IsEdgeBetween(a, middle))
            {
                b = middle;
            }
            else
            {
                a = middle;
            }
        }
        rays.Add(a);
        rays.Add(b);
    }

    //Walls are made of short straight pieces, so the glow depth jumps a little from ray to ray.
    //Averaging it with the rays next to it hides that. It never gets deeper than the ray's own glow, so it can't leak past thin walls.
    private float SmoothGlow(int index)
    {
        RayResult ray = rays[index];
        float own = ray.darkStart - ray.wallStart;
        float total = 0;
        int count = 0;
        for (int i = Mathf.Max(index - 2, 0); i <= Mathf.Min(index + 2, rays.Count - 1); i++)
        {
            if (rays[i].hit == ray.hit && Mathf.Abs(rays[i].wallStart - ray.wallStart) < 0.4f)
            {
                total += rays[i].darkStart - rays[i].wallStart;
                count++;
            }
        }
        return Mathf.Min(total / count, own);
    }

    //Each ray adds 3 points: clear where the wall starts, black where the glow ends, and black at the end of the range.
    private void AddToMesh(RayResult ray)
    {
        vertices.Add(origin + ray.direction * ray.wallStart);
        vertices.Add(origin + ray.direction * ray.darkStart);
        vertices.Add(origin + ray.direction * range);
        colors.Add(new Color32(0, 0, 0, 0));
        colors.Add(new Color32(0, 0, 0, 255));
        colors.Add(new Color32(0, 0, 0, 255));
    }

    //Connects the points of a ray to those of the previous one.
    private void Connect(int index)
    {
        for (int i = 0; i < 2; i++)
        {
            int previous = index - 3 + i;
            int current = index + i;
            triangles.Add(previous);
            triangles.Add(previous + 1);
            triangles.Add(current + 1);
            triangles.Add(previous);
            triangles.Add(current + 1);
            triangles.Add(current);
        }
    }
}
