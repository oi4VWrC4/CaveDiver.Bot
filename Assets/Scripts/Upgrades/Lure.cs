using System.Collections.Generic;
using UnityEngine;

//Something enemies go to instead of the player, like a decoy they can see or a noise they can hear.
public class Lure : MonoBehaviour
{
    public float radius = 9f;
    [Tooltip("Sounds go through walls, and also work on enemies that can't see.")]
    public bool isSound = false;
    [Tooltip("Seconds until it disappears. 0 means something else removes it.")]
    public float timeLeft = 0f;

    private static readonly List<Lure> allLures = new List<Lure>();

    private void OnEnable()
    {
        allLures.Add(this);
    }

    private void OnDisable()
    {
        allLures.Remove(this);
    }

    private void Update()
    {
        if (timeLeft > 0)
        {
            timeLeft -= Time.deltaTime;
            if (timeLeft <= 0)
            {
                Destroy(gameObject);
            }
        }
    }

    //The closest one this enemy notices, or null.
    public static Lure FindFor(EnemyBrain enemy)
    {
        Lure nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (Lure lure in allLures)
        {
            float distance = Vector2.Distance(lure.transform.position, enemy.transform.position);
            if (distance < lure.radius && distance < nearestDistance && enemy.Notices(lure))
            {
                nearest = lure;
                nearestDistance = distance;
            }
        }
        return nearest;
    }
}
