using TMPro;
using UnityEngine;
using UnityEngine.UI;

//Shows what the player carries. Fields that a scene doesn't use can stay empty.
public class InventoryDisplay : MonoBehaviour
{
    public Inventory inventory;
    public TextMeshProUGUI treasureDisplayField;
    public TextMeshProUGUI keyDisplayField;
    public TextMeshProUGUI goldDisplayField;
    [Tooltip("One for each spare battery the player could ever carry.")]
    public Image[] spareIcons;
    [Tooltip("One for each power core of the floor with the most.")]
    public Image[] coreIcons;
    public TextMeshProUGUI floorField;
    [Tooltip("For batteries and cores the player doesn't have yet.")]
    public Color missingColor = new Color(0.45f, 0.45f, 0.5f, 0.75f);

    private PlayerEnergy energy;
    private RunGoal goal;
    //Of the texts for batteries, keys and gold.
    private readonly int[] shownNumbers = { -1, -1, -1 };

    private void Start()
    {
        energy = inventory.GetComponent<PlayerEnergy>();
        goal = FindAnyObjectByType<RunGoal>();
        if (floorField != null)
        {
            CaveFloors floors = CaveFloors.Instance;
            floorField.text = Tutorial.Instance != null ? "PRACTICE" : floors == null ? "" : floors.IsLast ? "LAST FLOOR" : "FLOOR " + (RunProgress.Floor + 1);
        }
    }

    private void Update()
    {
        if (treasureDisplayField != null)
        {
            Show(treasureDisplayField, 0, energy.Spares);
        }
        if (keyDisplayField != null)
        {
            //The cave has power cores instead of keys.
            int keys = goal != null ? goal.Collected : inventory.keyCount;
            if (Show(keyDisplayField, 1, keys) && goal != null)
            {
                keyDisplayField.text = keys + "/" + goal.coreCount;
            }
        }
        if (goldDisplayField != null)
        {
            //The same number as in the shop.
            Show(goldDisplayField, 2, RunProgress.Gold);
        }
        ShowIcons(spareIcons, energy.Spares, energy.SpareCapacity);
        if (goal != null)
        {
            ShowIcons(coreIcons, goal.Collected, goal.coreCount);
        }
    }

    //Only makes a new text if the number is a different one. Returns true if it did.
    private bool Show(TextMeshProUGUI field, int index, int number)
    {
        if (shownNumbers[index] == number)
        {
            return false;
        }
        shownNumbers[index] = number;
        field.text = number.ToString();
        return true;
    }

    private void ShowIcons(Image[] icons, int count, int limit)
    {
        for (int i = 0; i < icons.Length; i++)
        {
            icons[i].gameObject.SetActive(i < limit);
            icons[i].color = i < count ? Color.white : missingColor;
        }
    }
}