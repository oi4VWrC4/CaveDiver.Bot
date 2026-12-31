using System.Collections.Generic;
using UnityEngine;

//Add new ones at the end. Saved games use the names, so renaming one makes players lose it.
public enum UpgradeId
{
    Afterimage, VolatileCell, Railshot, Drill, Tripwire, Noisemaker, Flashbang, Repair,
    RamPlate, ChainArc, ColdCore,
    Magnet, HeavyCells, Plating,
    GreasedTreads, CapacitorDash, Dynamo, DeepPockets, Sniffer, Overcharge, Ricochet, Bloodrush,
    Collapse, Shrapnel, OreSense, SeismicSense, Terraformer, Bait, Rewire, Vulture,
    NightVision, SoftTreads, Ambush, FocusedBeam, Prism, Afterglow, Halo, ShockShell, SecondWind, Symbiote
}

[System.Serializable]
public class Upgrade
{
    public UpgradeId id;
    public string title;
    public Sprite icon;
    [Tooltip("Has to be used with a key, and goes in one of the ability slots.")]
    public bool isAbility;
    [Tooltip("Can be found during a run. Those only last for that run.")]
    public bool canBeFound;
    [Tooltip("Upgrades with the same number fit together, so they are offered together a bit more often. The player never sees this.")]
    public int playStyle;
    [Tooltip("Does nothing without one of these, so it's only offered to players who have one. Empty if it always works.")]
    public UpgradeId[] needs;
    [Tooltip("What using the ability costs at each level.")]
    public float[] energyCosts;
    [Tooltip("Shown behind the cost, like /s for abilities that you hold.")]
    public string costSuffix;
    [TextArea, Tooltip("What each level does.")]
    public string[] levels;
}

//All upgrades in the game. The asset is in a Resources folder, so it can be loaded from every scene.
[CreateAssetMenu(menuName = "Upgrade List")]
public class UpgradeList : ScriptableObject
{
    public List<Upgrade> upgrades = new List<Upgrade>();

    private static UpgradeList instance;

    public static List<Upgrade> All
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<UpgradeList>("UpgradeList");
            }
            return instance.upgrades;
        }
    }

    public static Upgrade Get(UpgradeId id)
    {
        return All.Find(upgrade => upgrade.id == id);
    }
}
