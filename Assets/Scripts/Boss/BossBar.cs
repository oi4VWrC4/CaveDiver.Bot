using UnityEngine;
using UnityEngine.UI;

//How much health the heart has left.
public class BossBar : MonoBehaviour
{
    public Image fill;
    [Tooltip("Follows the other one more slowly, to show what was just lost.")]
    public Image lostFill;

    public void Show(float amount)
    {
        fill.fillAmount = amount;
        lostFill.fillAmount = Mathf.Max(Mathf.MoveTowards(lostFill.fillAmount, amount, Time.deltaTime * 0.25f), amount);
    }
}