using TMPro;
using UnityEngine;
using UnityEngine.UI;

//Shows the player's energy as a bar, with a short message when there is something to know.
public class EnergyDisplay : MonoBehaviour
{
    public PlayerEnergy energy;
    [Tooltip("Its right side moves to show how much energy is left.")]
    public Image fill;
    public TextMeshProUGUI message;
    public Color normalColor = new Color(1f, 0.85f, 0.25f);
    public Color lowColor = new Color(0.9f, 0.25f, 0.15f);
    public Color offColor = new Color(0.45f, 0.45f, 0.5f);
    [Tooltip("Above 100%.")]
    public Color overchargedColor = new Color(1f, 0.97f, 0.8f);

    private float shownPart = -1;

    private void Update()
    {
        //Every change makes Unity build the whole HUD again, so it waits until there is something to see.
        float part = Mathf.Clamp01(energy.Energy / energy.Capacity);
        if (Mathf.Abs(part - shownPart) > 0.002f || (part != shownPart && (part <= 0 || part >= 1)))
        {
            shownPart = part;
            fill.rectTransform.anchorMax = new Vector2(part, 1);
        }

        bool isLow = energy.Energy < energy.lowEnergy;
        if (isLow)
        {
            //Pulses, so it's noticed from the corner of the eye.
            fill.color = Color.Lerp(lowColor, lowColor * 0.55f + Color.black * 0.45f, 0.5f + 0.5f * Mathf.Sin(Time.time * 7));
        }
        else if (energy.Energy > energy.maxEnergy)
        {
            fill.color = overchargedColor;
        }
        else
        {
            fill.color = energy.LightIsOn ? normalColor : offColor;
        }

        message.text = GetMessage(isLow);
    }

    private string GetMessage(bool isLow)
    {
        if (energy.IsSwapping)
        {
            return "Swapping battery...";
        }
        if (energy.Energy > energy.maxEnergy)
        {
            return Mathf.CeilToInt(energy.Energy) + "%";
        }
        if (isLow && energy.Spares > 0)
        {
            return "Low energy - " + energy.swapKey + " to swap battery";
        }
        if (energy.RanOut)
        {
            return "Out of energy - find a battery";
        }
        if (!energy.LightIsOn)
        {
            return "Light off - " + energy.lightKey + " to turn on";
        }
        return "";
    }
}
