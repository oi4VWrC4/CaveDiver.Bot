using UnityEngine;

//Venom slowly takes away the player's health. Getting hit again starts the time over instead of adding up.
[RequireComponent(typeof(Inventory))]
public class Poison : MonoBehaviour
{
    public float damagePerSecond = 5f;
    public float duration = 4f;

    public bool IsPoisoned => timeLeft > 0;

    private float timeLeft;
    private Inventory inventory;

    private void Awake()
    {
        inventory = GetComponent<Inventory>();
    }

    public void StartPoison()
    {
        timeLeft = duration;
    }

    private void Update()
    {
        if (timeLeft > 0)
        {
            inventory.LoseHealth(damagePerSecond * PlayerUpgrades.PoisonStrength * Mathf.Min(Time.deltaTime, timeLeft));
            timeLeft -= Time.deltaTime;
        }
    }
}