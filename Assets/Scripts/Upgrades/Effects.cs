using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

//Quick lines, rings and flashes for upgrades. They are drawn in code and glow in the dark.
public class Effects : MonoBehaviour
{
    [Tooltip("Material that ignores lights, like Sprite-Unlit-Default.")]
    public Material glowMaterial;
    //In front of the characters, but still hidden by the darkness behind walls.
    public int sortingOrder = 20;

    public static Material GlowMaterial => instance.glowMaterial;

    private static Effects instance;

    private void Awake()
    {
        instance = this;
    }

    public static void Line(Vector2 from, Vector2 to, Color color, float width, float time)
    {
        LineRenderer line = CreateLine(color, width);
        line.positionCount = 2;
        line.SetPosition(0, from);
        line.SetPosition(1, to);
        instance.StartCoroutine(FadeLine(line, color, time));
    }

    //A circle that grows until it reaches the radius.
    //An order above 100 shows it through walls.
    public static void Ring(Vector2 center, float radius, Color color, float time, int order = 0)
    {
        const int points = 32;
        LineRenderer ring = CreateLine(color, 0.08f);
        if (order != 0)
        {
            ring.sortingOrder = order;
        }
        ring.loop = true;
        ring.useWorldSpace = false;
        ring.positionCount = points;
        ring.transform.position = center;
        for (int i = 0; i < points; i++)
        {
            float angle = i * 2 * Mathf.PI / points;
            ring.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius);
        }
        instance.StartCoroutine(FadeLine(ring, color, time));
    }

    //Lights up the surroundings for a moment.
    public static void Flash(Vector2 center, float radius, Color color, float time)
    {
        instance.StartCoroutine(FadeLight(CreateLight("Flash", center, radius, color, 0), time));
    }

    //Stays until something destroys it.
    public static Light2D CreateLight(string name, Vector2 center, float radius, Color color, float intensity)
    {
        GameObject lightObject = new GameObject(name);
        lightObject.transform.position = center;
        Light2D light = lightObject.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.pointLightInnerRadius = radius * 0.3f;
        light.pointLightOuterRadius = radius;
        light.color = color;
        light.intensity = intensity;
        return light;
    }

    //Stays until something destroys it.
    public static LineRenderer CreateLine(Color color, float width)
    {
        LineRenderer line = new GameObject("Effect").AddComponent<LineRenderer>();
        line.sharedMaterial = instance.glowMaterial;
        line.sortingOrder = instance.sortingOrder;
        line.startWidth = line.endWidth = width;
        line.startColor = line.endColor = color;
        return line;
    }

    //Stays until something destroys it. Invisible until PointArrow, and then as long as it's enabled.
    //An order above 100 shows it through walls.
    public static LineRenderer CreateArrow(Color color, int order)
    {
        LineRenderer arrow = CreateLine(color, 0.09f);
        arrow.name = "Arrow";
        arrow.sortingOrder = order;
        arrow.positionCount = 3;
        arrow.numCornerVertices = 2;
        arrow.enabled = false;
        return arrow;
    }

    //Puts an arrow at some distance from a position, pointing at the target.
    public static void PointArrow(LineRenderer arrow, Vector2 from, Vector2 target, float distance)
    {
        Vector2 direction = (target - from).normalized;
        Vector2 side = new Vector2(-direction.y, direction.x);
        Vector2 tip = from + direction * distance;
        arrow.enabled = true;
        arrow.SetPosition(0, tip - direction * 0.2f + side * 0.2f);
        arrow.SetPosition(1, tip);
        arrow.SetPosition(2, tip - direction * 0.2f - side * 0.2f);
    }

    private static IEnumerator FadeLine(LineRenderer line, Color color, float time)
    {
        for (float passed = 0; passed < time; passed += Time.deltaTime)
        {
            float progress = passed / time;
            color.a = 1 - progress;
            line.startColor = line.endColor = color;
            if (line.loop)
            {
                line.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1, progress);
            }
            yield return null;
        }
        Destroy(line.gameObject);
    }

    private static IEnumerator FadeLight(Light2D flash, float time)
    {
        for (float passed = 0; passed < time; passed += Time.deltaTime)
        {
            flash.intensity = 2.5f * (1 - passed / time);
            yield return null;
        }
        Destroy(flash.gameObject);
    }
}
