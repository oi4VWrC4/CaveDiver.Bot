using System.Collections.Generic;
using UnityEngine;

//Draws the glowing parts of an animated sprite on top of it, so they also show in the dark.
public class GlowLayer : MonoBehaviour
{
    [Tooltip("Material that ignores lights, like Sprite-Unlit-Default.")]
    public Material material;
    [Tooltip("Every frame of the animation, including those of other color versions.")]
    public Sprite[] bodyFrames;
    [Tooltip("The glowing parts, in the same order.")]
    public Sprite[] glowFrames;

    private readonly Dictionary<Sprite, Sprite> glows = new Dictionary<Sprite, Sprite>();
    private SpriteRenderer body;
    private SpriteRenderer glow;

    private void Start()
    {
        body = GetComponent<SpriteRenderer>();
        for (int i = 0; i < bodyFrames.Length; i++)
        {
            glows[bodyFrames[i]] = glowFrames[i];
        }
        GameObject glowObject = new GameObject("Glow");
        glowObject.transform.SetParent(transform, false);
        glow = glowObject.AddComponent<SpriteRenderer>();
        glow.sharedMaterial = material;
        glow.sortingOrder = body.sortingOrder + 1;
    }

    private void LateUpdate()
    {
        glows.TryGetValue(body.sprite, out Sprite sprite);
        glow.sprite = sprite;
    }
}