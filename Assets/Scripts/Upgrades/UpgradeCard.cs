using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

//One card on the screen where the player chooses an upgrade.
public class UpgradeCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Button button;
    [Tooltip("Behind the frame, which has a window for it.")]
    public Image illustration;
    public Image frame;
    [Tooltip("Shown while the mouse is on the card.")]
    public Image highlight;
    [Tooltip("Shown on upgrades the player doesn't have yet.")]
    public GameObject newBadge;
    [Tooltip("One light per level.")]
    public Image[] pips;
    public TextMeshProUGUI title;
    public TextMeshProUGUI kind;
    public TextMeshProUGUI description;
    public TextMeshProUGUI cost;
    [Tooltip("Only on the cards that are for sale.")]
    public GameObject priceTag;
    public TextMeshProUGUI price;
    public Color priceColor = new Color(1f, 0.89f, 0.59f);
    public Color tooExpensiveColor = new Color(0.9f, 0.4f, 0.33f);

    [Header("Pictures")]
    public Sprite upgradeFrame;
    public Sprite abilityFrame;
    public Sprite upgradeHighlight;
    public Sprite abilityHighlight;
    public Sprite emptyPip;
    public Sprite filledPip;
    public Sprite newPip;

    [Header("Layout")]
    public float descriptionHeight = 170f;
    [Tooltip("Abilities need room for the cost below it.")]
    public float abilityDescriptionHeight = 124f;

    //Shows what the card would give, or what the player has now.
    public void Show(Upgrade upgrade, bool showsNextLevel, Action clicked)
    {
        int level = UpgradeProgress.ChosenLevel(upgrade.id);
        int shownLevel = showsNextLevel ? level + 1 : level;
        bool isNew = showsNextLevel && level == 0;
        gameObject.SetActive(true);
        highlight.enabled = false;
        frame.sprite = upgrade.isAbility ? abilityFrame : upgradeFrame;
        highlight.sprite = upgrade.isAbility ? abilityHighlight : upgradeHighlight;
        //Only loaded here, so the pictures don't take up memory during a run.
        illustration.sprite = Resources.Load<Sprite>("UpgradeCards/" + upgrade.id);
        newBadge.SetActive(isNew);
        for (int i = 0; i < pips.Length; i++)
        {
            pips[i].sprite = i < level ? filledPip : i < shownLevel ? newPip : emptyPip;
        }

        title.text = upgrade.title;
        string levelText = isNew ? "" : showsNextLevel ? " - Level " + level + " > " + shownLevel : " - Level " + level;
        kind.text = (upgrade.isAbility ? "Ability" : "Upgrade") + levelText;
        description.text = upgrade.levels[shownLevel - 1];
        Vector2 size = description.rectTransform.sizeDelta;
        size.y = upgrade.isAbility ? abilityDescriptionHeight : descriptionHeight;
        description.rectTransform.sizeDelta = size;
        cost.gameObject.SetActive(upgrade.isAbility);
        if (upgrade.isAbility)
        {
            string amount = upgrade.id == UpgradeId.VolatileCell ? "1 spare battery" : upgrade.energyCosts[shownLevel - 1] + upgrade.costSuffix + " energy";
            cost.text = "Costs " + amount;
        }
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(() => clicked());
    }

    //After Show. The card gets darker if the player can't afford it.
    public void ShowPrice(int amount, bool canAfford)
    {
        priceTag.SetActive(true);
        price.text = amount.ToString();
        price.color = canAfford ? priceColor : tooExpensiveColor;
        button.interactable = canAfford;
        Color shade = canAfford ? Color.white : new Color(0.5f, 0.5f, 0.5f);
        illustration.color = shade;
        frame.color = shade;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        highlight.enabled = button.interactable;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        highlight.enabled = false;
    }
}
