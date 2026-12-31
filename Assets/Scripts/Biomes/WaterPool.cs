using System.Collections.Generic;
using UnityEngine;

//Water to wade through: slow, and loud. Sometimes something lives in it.
public class WaterPool : MonoBehaviour
{
    public float radius = 1.35f;
    [Range(0f, 1f)]
    public float speedInside = 0.6f;
    [Tooltip("How many tiles away wading can be heard.")]
    public float noise = 13f;
    public DrownerBrain drownerPrefab;
    [Range(0f, 1f)]
    public float drownerChance = 0.1f;

    //Only one drowner fits.
    public DrownerBrain Occupant { get; set; }

    private static readonly List<WaterPool> allPools = new List<WaterPool>();

    private void OnEnable()
    {
        allPools.Add(this);
    }

    private void OnDisable()
    {
        allPools.Remove(this);
    }

    private void Start()
    {
        if (drownerPrefab != null && Random.value < drownerChance)
        {
            CaveFloors.SpawnMonster(drownerPrefab.gameObject, transform.position);
        }
    }

    //The water at this position, or null.
    public static WaterPool At(Vector2 position)
    {
        WaterPool pool = FindNearest(position, float.MaxValue);
        return pool != null && Vector2.Distance(position, pool.transform.position) < pool.radius ? pool : null;
    }

    public static WaterPool FindNearest(Vector2 position, float maxDistance)
    {
        WaterPool nearest = null;
        foreach (WaterPool pool in allPools)
        {
            float distance = Vector2.Distance(position, pool.transform.position);
            if (distance < maxDistance)
            {
                nearest = pool;
                maxDistance = distance;
            }
        }
        return nearest;
    }
}
