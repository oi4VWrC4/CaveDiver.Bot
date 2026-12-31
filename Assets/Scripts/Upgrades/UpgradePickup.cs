using UnityEngine;

//A temporary upgrade lying on the ground. Hold C to take it. It only lasts for this run, and the texts say so.
public class UpgradePickup : MonoBehaviour
{
    public float pulseSpeed = 3f;
    [Tooltip("Shows which upgrade it is.")]
    public SpriteRenderer icon;

    private Upgrade upgrade;
    private Vector3 normalScale;

    //Puts a random one on the ground. Returns false if there is nothing left that the player could use.
    public static bool Drop(UpgradePickup prefab, Vector2 position)
    {
        Upgrade upgrade = UpgradeProgress.RollFound();
        if (prefab == null || upgrade == null)
        {
            return false;
        }
        Instantiate(prefab, position, Quaternion.identity).upgrade = upgrade;
        return true;
    }

    private void Start()
    {
        normalScale = transform.localScale;
        if (icon != null && upgrade != null)
        {
            icon.sprite = upgrade.icon;
        }
    }

    private void Update()
    {
        transform.localScale = normalScale * (1 + 0.12f * Mathf.Sin(Time.time * pulseSpeed));
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (collision.GetComponent<Inventory>() == null)
        {
            return;
        }
        if (Input.GetKey(KeyCode.C))
        {
            Take();
        }
        else
        {
            UpgradeHud.ShowMessage(upgrade.title + " - hold C to take\nTEMPORARY: only for this run", 0.2f);
        }
    }

    public void Take()
    {
        //False if another one like it was picked up in the meantime.
        if (UpgradeProgress.Find(upgrade.id))
        {
            SoundPlayer.Play("upgrade_found");
            string effect = upgrade.levels[UpgradeProgress.Level(upgrade.id) - 1];
            UpgradeHud.ShowMessage("TEMPORARY UPGRADE: " + upgrade.title + "\n" + effect + "\nGone when this run ends", 5);
        }
        else
        {
            UpgradeHud.ShowMessage(upgrade.title + " can't get any better by finding it", 3);
        }
        Destroy(gameObject);
    }
}
