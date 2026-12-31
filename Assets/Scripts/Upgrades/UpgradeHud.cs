using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

//Shows the abilities with their keys, the temporary upgrades of this run, and short messages.
public class UpgradeHud : MonoBehaviour
{
    [Tooltip("One text for each ability slot.")]
    public TextMeshProUGUI[] abilityTexts;
    [Tooltip("One for each ability slot.")]
    public Image[] abilityIcons;
    [Tooltip("The keys, and the frames that are dark without an ability. One for each ability slot.")]
    public TextMeshProUGUI[] keyTexts;
    public Image[] abilityFrames;
    [Tooltip("One for each passive slot.")]
    public Image[] passiveIcons;
    [Tooltip("Hidden without an upgrade.")]
    public Image[] passiveFrames;
    [Tooltip("In front of the lines of the temporary text. Upgrades without room for an icon still get a line.")]
    public Image[] temporaryIcons;
    public TextMeshProUGUI temporaryText;
    public TextMeshProUGUI messageText;
    [Tooltip("Makes messages readable on bright ground.")]
    public Image messageBack;
    public Color readyColor = new Color(1f, 0.9f, 0.5f);
    public Color tooExpensiveColor = new Color(0.5f, 0.5f, 0.55f);

    private static UpgradeHud instance;

    private PlayerAbilities abilities;
    private float messageEnd;
    private float nextUpdate;
    private Color messageColor;

    private void Awake()
    {
        instance = this;
        messageColor = messageText.color;
        messageText.text = "";
    }

    private void Start()
    {
        abilities = FindAnyObjectByType<PlayerAbilities>();
        UpgradeProgress.Changed += UpdateTemporary;
        UpdateTemporary();
        ShowIcons(passiveIcons, UpgradeProgress.GetChosen(false));
        for (int i = 0; i < passiveFrames.Length; i++)
        {
            passiveFrames[i].enabled = passiveIcons[i].enabled;
        }
        for (int i = 0; i < keyTexts.Length; i++)
        {
            keyTexts[i].text = KeyName(abilities.keys[i]);
        }
    }

    private static void ShowIcons(Image[] images, List<Upgrade> upgrades)
    {
        for (int i = 0; i < images.Length; i++)
        {
            images[i].enabled = i < upgrades.Count && upgrades[i].icon != null;
            if (images[i].enabled)
            {
                images[i].sprite = upgrades[i].icon;
            }
        }
    }

    private void OnDestroy()
    {
        UpgradeProgress.Changed -= UpdateTemporary;
    }

    //The normal color is the one of temporary upgrades, so use another one for everything else.
    public static void ShowMessage(string message, float seconds, Color? color = null)
    {
        //A short hint doesn't cut off a longer message that is still showing.
        if (instance == null || (seconds < 1 && Time.time + seconds < instance.messageEnd))
        {
            return;
        }
        instance.messageText.text = message;
        instance.messageText.color = color ?? instance.messageColor;
        instance.messageEnd = Time.time + seconds;
    }

    private void Update()
    {
        if (Time.time >= messageEnd)
        {
            messageText.text = PlayerUpgrades.Instance.IsHidden ? "Hidden" : "";
            messageText.color = messageColor;
        }
        messageBack.enabled = messageText.text != "";

        //Nobody can see the difference to doing this every frame.
        if (Time.unscaledTime < nextUpdate)
        {
            return;
        }
        nextUpdate = Time.unscaledTime + 0.1f;
        List<Upgrade> equipped = UpgradeProgress.GetAbilities();
        ShowIcons(abilityIcons, equipped);
        for (int i = 0; i < abilityTexts.Length; i++)
        {
            float brightness = i < equipped.Count ? 1 : 0.4f;
            abilityFrames[i].color = new Color(brightness, brightness, brightness);
            keyTexts[i].transform.parent.gameObject.SetActive(i < equipped.Count);
            if (i >= equipped.Count)
            {
                abilityTexts[i].text = "";
                continue;
            }
            Upgrade ability = equipped[i];
            abilityTexts[i].text = ability.title + "\n<size=80%>" + CostText(ability) + "</size>";
            abilityTexts[i].color = abilities.CanAfford(ability.id) ? readyColor : tooExpensiveColor;
            abilityIcons[i].color = abilities.CanAfford(ability.id) ? Color.white : tooExpensiveColor;
        }
    }

    private void UpdateTemporary()
    {
        List<Upgrade> found = UpgradeProgress.GetFound();
        ShowIcons(temporaryIcons, found);
        if (found.Count == 0)
        {
            temporaryText.text = "";
            return;
        }
        StringBuilder text = new StringBuilder("TEMPORARY - THIS RUN ONLY");
        foreach (Upgrade upgrade in found)
        {
            text.Append("\n").Append(upgrade.title).Append(" +").Append(UpgradeProgress.FoundLevel(upgrade.id));
        }
        temporaryText.text = text.ToString();
    }

    public static string CostText(Upgrade ability)
    {
        return ability.id == UpgradeId.VolatileCell ? "1 spare battery" : PlayerAbilities.CostOf(ability.id) + ability.costSuffix + " energy";
    }

    private static string KeyName(KeyCode key)
    {
        return key == KeyCode.Mouse1 ? "RMB" : key.ToString();
    }
}
