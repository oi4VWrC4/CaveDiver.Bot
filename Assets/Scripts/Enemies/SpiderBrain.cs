using System.Collections;
using System.Collections.Generic;
using UnityEngine;

//The trapper: hangs webs in narrow tunnels and waits nearby in the dark.
//It comes for the player when one of its webs is touched, or when they get very close.
public class SpiderBrain : EnemyBrain
{
    [Header("Webs")]
    public Web webPrefab;
    public int maxWebs = 3;
    [Tooltip("Webs that are already there when the game starts.")]
    public int startWebs = 2;
    public float webDistance = 12f;
    public float weaveTime = 2.5f;
    [Tooltip("Webs are at least this far from each other.")]
    public float webSpacing = 5f;
    [Tooltip("Never weaves this close to the player.")]
    public float shyDistance = 8f;

    [Header("Bite")]
    public float biteDistance = 1.7f;
    public float biteDamage = 15f;

    private readonly List<Web> webs = new List<Web>();
    private Vector2 weaveTarget;
    private Vector2 lurkTarget;
    private bool hasWeaveTarget;
    private float nextPlan;

    protected override void Start()
    {
        base.Start();
        lurkTarget = transform.position;
        for (int i = 0; enabled && i < startWebs; i++)
        {
            if (PickWebPosition(out Vector2 position))
            {
                AddWeb(position);
            }
        }
    }

    protected override bool NoticesPlayer()
    {
        foreach (Web web in webs)
        {
            if (web != null && web.Contains(PlayerPosition))
            {
                return true;
            }
        }
        return base.NoticesPlayer();
    }

    protected override void Hunt()
    {
        if (SeesPlayer && PlayerDistance < biteDistance && Paths.CanSee(Position, PlayerPosition)
            && TryAttack(Lunge(0.45f, 6f, 0.3f, biteDamage, 0.8f)))
        {
            return;
        }
        ChaseOrSearch();
    }

    //While nobody is around it repairs its webs, then waits close to one of them.
    protected override void Wander()
    {
        if (Time.time >= nextPlan)
        {
            nextPlan = Time.time + Random.Range(6f, 12f);
            webs.RemoveAll(web => web == null);
            hasWeaveTarget = webs.Count < maxWebs && PickWebPosition(out weaveTarget);
            if (webs.Count > 0)
            {
                lurkTarget = Paths.RandomPosition(webs[Random.Range(0, webs.Count)].transform.position, 3);
            }
        }

        if (hasWeaveTarget && Vector2.Distance(Position, weaveTarget) < 0.3f)
        {
            hasWeaveTarget = false;
            if (PlayerDistance > shyDistance)
            {
                StartCoroutine(Weave());
            }
        }
        else if (hasWeaveTarget)
        {
            //Don't plan anything else on the way.
            nextPlan = Time.time + 6;
            MoveTo(weaveTarget, wanderSpeed);
        }
        else if (Vector2.Distance(Position, lurkTarget) > 0.3f)
        {
            MoveTo(lurkTarget, wanderSpeed);
        }
        else
        {
            StandStill();
        }
    }

    private IEnumerator Weave()
    {
        Vector2 position = Position;
        lurkTarget = position;
        nextPlan = Time.time + weaveTime + 1;
        yield return new WaitForSeconds(weaveTime);
        //It stops if it noticed the player in the meantime.
        if (!IsHunting && Vector2.Distance(Position, position) < 1)
        {
            AddWeb(position);
        }
    }

    private void AddWeb(Vector2 position)
    {
        webs.Add(Instantiate(webPrefab, position, Quaternion.Euler(0, 0, Random.Range(0f, 360f))));
    }

    private bool PickWebPosition(out Vector2 position)
    {
        List<Vector2> options = Paths.GetTunnels(transform.position, webDistance);
        //Trying a few random ones is a lot faster than checking them all.
        for (int i = 0; i < 12 && options.Count > 0; i++)
        {
            position = options[Random.Range(0, options.Count)];
            if (IsGoodForWeb(position))
            {
                return true;
            }
        }
        position = Vector2.zero;
        return false;
    }

    private bool IsGoodForWeb(Vector2 position)
    {
        if (Vector2.Distance(position, PlayerPosition) < shyDistance)
        {
            return false;
        }
        //Also keeps away from the webs of other spiders.
        foreach (Web web in FindObjectsByType<Web>())
        {
            if (Vector2.Distance(position, web.transform.position) < webSpacing)
            {
                return false;
            }
        }
        return true;
    }
}