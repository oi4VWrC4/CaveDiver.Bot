using System.Collections.Generic;
using UnityEngine;

//A spider's trap. Slows the player and most enemies, and lets its spider know when the player is in it.
//It has a Destructible, so one shot breaks it.
public class Web : MonoBehaviour
{
    public float radius = 0.9f;
    [Range(0f, 1f), Tooltip("How fast you still are inside. 1 is full speed.")]
    public float speedInside = 0.35f;

    [Tooltip("Off for webs the player made.")]
    public bool slowsPlayer = true;
    [Tooltip("Seconds until it disappears. 0 is never.")]
    public float lifetime = 0f;

    private static readonly List<Web> allWebs = new List<Web>();

    private void Start()
    {
        if (lifetime > 0)
        {
            Destroy(gameObject, lifetime);
        }
    }

    private void OnEnable()
    {
        allWebs.Add(this);
    }

    private void OnDisable()
    {
        allWebs.Remove(this);
    }

    public bool Contains(Vector2 position)
    {
        return Vector2.Distance(position, transform.position) < radius;
    }

    //Multiply a speed by this to slow it down inside a web.
    public static float SpeedAt(Vector2 position, bool isPlayer = false)
    {
        foreach (Web web in allWebs)
        {
            if (web.Contains(position) && (web.slowsPlayer || !isPlayer))
            {
                return web.speedInside;
            }
        }
        return 1;
    }
}