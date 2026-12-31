using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

//The shop: sells upgrades for gold, between two floors and after every run. RunGoal opens it, or WinScreen after winning.
//If there is no room for an upgrade, the player first picks which one it replaces.
public class UpgradeChoice : MonoBehaviour
{
    public GameObject panel;
    public TextMeshProUGUI header;
    [Tooltip("The sign with the coin. Pulses when something was bought.")]
    public RectTransform goldPlate;
    public TextMeshProUGUI goldText;
    [Tooltip("How many seconds the number takes to count down.")]
    public float countTime = 0.5f;
    public UpgradeCard[] choiceCards;
    [Tooltip("Smaller cards with what the player already has. Enough for all slots of one kind.")]
    public UpgradeCard[] ownedCards;
    [Tooltip("Leaves the shop, or goes back to it.")]
    public Button otherButton;
    public TextMeshProUGUI otherButtonText;
    [Tooltip("Pays for other cards.")]
    public Button rerollButton;
    public TextMeshProUGUI rerollButtonText;
    [Tooltip("What other cards cost the first time. It doubles every time.")]
    public int rerollPrice = 5;
    [Range(0f, 1f), Tooltip("One card is always this cheap, so there is something for every player.")]
    public float salePrice = 0.5f;

    public static bool IsOpen { get; private set; }
    //When the player leaves the shop.
    public event Action Closed;

    private class Offer
    {
        public Upgrade upgrade;
        public int price;
        public bool isSold;
    }

    private LoadSceneOnKeypress continueScript;
    private readonly List<Offer> offers = new List<Offer>();
    private Offer replacing;
    private float shownGold;
    private float countSpeed;
    private float pulse;

    private void Start()
    {
        if (!UpgradeProgress.ChoicePending)
        {
            panel.SetActive(false);
            return;
        }
        //Otherwise the click on a card would already leave the screen.
        continueScript = FindAnyObjectByType<LoadSceneOnKeypress>();
        if (continueScript != null)
        {
            continueScript.enabled = false;
        }
        IsOpen = true;
        Cursor.visible = true;
        shownGold = RunProgress.Gold;
        otherButton.onClick.AddListener(PressOther);
        rerollButton.onClick.AddListener(Reroll);
        RollOffers();
        ShowOffers();
    }

    private void OnDestroy()
    {
        IsOpen = false;
    }

    private void Update()
    {
        UpdateGold();
        //The number keys work too.
        for (int i = 0; i < 9 && panel.activeSelf; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i))
            {
                UpgradeCard[] cards = replacing == null ? choiceCards : ownedCards;
                if (i < cards.Length && cards[i].gameObject.activeSelf && cards[i].button.interactable)
                {
                    cards[i].button.onClick.Invoke();
                }
                return;
            }
        }
    }

    //--- Gold ---

    private void Pay()
    {
        countSpeed = Mathf.Abs(shownGold - RunProgress.Gold) / countTime;
        pulse = 1;
    }

    //In real time, because the game stands still behind the shop.
    private void UpdateGold()
    {
        shownGold = Mathf.MoveTowards(shownGold, RunProgress.Gold, countSpeed * Time.unscaledDeltaTime);
        pulse = Mathf.MoveTowards(pulse, 0, Time.unscaledDeltaTime / countTime);
        goldText.text = Mathf.RoundToInt(shownGold).ToString();
        goldPlate.localScale = Vector3.one * (1 + 0.07f * Mathf.Sin(pulse * Mathf.PI));
    }

    //--- Selling ---

    private void RollOffers()
    {
        offers.Clear();
        Offer cheapest = null;
        foreach (Upgrade upgrade in UpgradeProgress.RollChoices(RunProgress.ShopLevel))
        {
            Offer offer = new Offer { upgrade = upgrade, price = UpgradeProgress.PriceOf(upgrade) };
            offers.Add(offer);
            if (cheapest == null || offer.price < cheapest.price)
            {
                cheapest = offer;
            }
        }
        if (cheapest != null)
        {
            cheapest.price = Mathf.CeilToInt(cheapest.price * salePrice);
        }
    }

    private void Reroll()
    {
        if (replacing == null && RunProgress.TrySpend(rerollPrice))
        {
            rerollPrice *= 2;
            SoundPlayer.Play("reroll");
            Pay();
            RollOffers();
            ShowOffers();
        }
    }

    private void ShowOffers()
    {
        replacing = null;
        bool isEmpty = offers.TrueForAll(offer => offer.isSold);
        string hint = offers.Count == 0 ? "There is nothing left to sell here." : isEmpty ? "Sold out." : "Click a card to buy it. You keep it for every run.";
        header.text = Title() + "\n<size=60%>" + hint + "</size>";
        otherButtonText.text = RunProgress.IsUnderway ? "Go down" : Closed == null ? "Done" : RunProgress.LastEnd == RunEnd.Learned ? "Go down" : "New run";
        rerollButton.gameObject.SetActive(offers.Count > 0);
        rerollButton.interactable = RunProgress.Gold >= rerollPrice;
        rerollButtonText.text = "Other cards: " + rerollPrice;
        HideCards();
        for (int i = 0; i < choiceCards.Length && i < offers.Count; i++)
        {
            Offer offer = offers[i];
            if (!offer.isSold)
            {
                choiceCards[i].Show(offer.upgrade, true, () => Pick(offer));
                choiceCards[i].ShowPrice(offer.price, RunProgress.Gold >= offer.price);
            }
        }
    }

    private static string Title()
    {
        if (RunProgress.IsUnderway)
        {
            return "Floor " + RunProgress.Floor + " is behind you";
        }
        switch (RunProgress.LastEnd)
        {
            case RunEnd.Won:
                return "You made it out";
            case RunEnd.Learned:
                return "Practice is over";
            case RunEnd.GaveUp:
                return "You gave up";
            default:
                return "You died";
        }
    }

    private void Pick(Offer offer)
    {
        if (!UpgradeProgress.NeedsRoom(offer.upgrade))
        {
            Buy(offer, null);
            return;
        }

        SoundPlayer.Play("click");
        replacing = offer;
        header.text = "No room for " + offer.upgrade.title + ". Which one should it replace?\n<size=60%>You lose the replaced one and all its levels.</size>";
        otherButtonText.text = "Back";
        rerollButton.gameObject.SetActive(false);
        HideCards();
        List<Upgrade> owned = UpgradeProgress.GetChosen(offer.upgrade.isAbility);
        for (int i = 0; i < ownedCards.Length && i < owned.Count; i++)
        {
            Upgrade old = owned[i];
            ownedCards[i].Show(old, false, () => Buy(offer, old));
        }
        CenterOwnedCards(owned.Count);
    }

    private void Buy(Offer offer, Upgrade replaced)
    {
        if (!offer.isSold && RunProgress.TrySpend(offer.price))
        {
            offer.isSold = true;
            SoundPlayer.Play("card_bought");
            Pay();
            UpgradeProgress.Choose(offer.upgrade, replaced);
        }
        ShowOffers();
    }

    private void PressOther()
    {
        if (replacing != null)
        {
            ShowOffers();
            return;
        }
        UpgradeProgress.FinishChoice();
        StartCoroutine(Close());
    }

    //--- Cards ---

    //The cards are in rows of 3. Moves the ones in a row that isn't full to the middle.
    private void CenterOwnedCards(int count)
    {
        const int PerRow = 3;
        float spacing = ((RectTransform)ownedCards[1].transform).anchoredPosition.x - ((RectTransform)ownedCards[0].transform).anchoredPosition.x;
        for (int i = 0; i < ownedCards.Length && i < count; i++)
        {
            int inThisRow = Mathf.Min(PerRow, count - i / PerRow * PerRow);
            RectTransform card = (RectTransform)ownedCards[i].transform;
            card.anchoredPosition = new Vector2((i % PerRow - (inThisRow - 1) / 2f) * spacing, card.anchoredPosition.y);
        }
    }

    private void HideCards()
    {
        foreach (UpgradeCard card in choiceCards)
        {
            card.gameObject.SetActive(false);
        }
        foreach (UpgradeCard card in ownedCards)
        {
            card.gameObject.SetActive(false);
        }
    }

    private IEnumerator Close()
    {
        IsOpen = false;
        if (Closed != null)
        {
            //Stays visible until the next floor is there.
            otherButton.interactable = false;
            Closed();
            yield break;
        }
        panel.SetActive(false);
        //The key that was pressed for the card shouldn't count for the next screen.
        yield return null;
        yield return null;
        if (continueScript != null)
        {
            continueScript.enabled = true;
        }
    }
}
