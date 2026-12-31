using UnityEngine;

//Hold C next to it to open it. Usually has batteries inside, sometimes an upgrade for this run.
public class LootChest : MonoBehaviour
{
    public Sprite openSprite;
    public GameObject batteryPrefab;
    public int batteryCount = 2;
    public UpgradePickup upgradePrefab;
    [Range(0f, 1f)]
    public float upgradeChance = 0.35f;
    [Tooltip("Always in it. What it's worth on the first floor.")]
    public float goldAmount = 9f;

    public bool IsOpen => isOpen;

    private bool isOpen;

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (Input.GetKey(KeyCode.C) && collision.GetComponent<Inventory>() != null)
        {
            Open();
        }
    }

    public void Open()
    {
        if (isOpen)
        {
            return;
        }
        isOpen = true;
        SoundPlayer.PlayAt("chest", transform.position);
        GetComponent<SpriteRenderer>().sprite = openSprite;
        CaveFloors.DropGold(transform.position, goldAmount);
        if (Random.value < upgradeChance && UpgradePickup.Drop(upgradePrefab, transform.position))
        {
            return;
        }
        for (int i = 0; i < batteryCount; i++)
        {
            Vector3 offset = new Vector3((i - (batteryCount - 1) / 2f) * 0.6f, -0.2f, 0);
            Instantiate(batteryPrefab, transform.position + offset, Quaternion.identity);
        }
    }
}
