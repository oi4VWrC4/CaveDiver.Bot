using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

//Which upgrades the player has. There are two kinds:
//- Chosen ones, bought between runs. They stay until the player starts a new game, but only a few fit.
//- Found ones, from chests and enemies. They are gone when the run ends.
public static class UpgradeProgress
{
    public const int MaxLevel = 3;
    //Finding upgrades never gets one higher than this. The best levels have to be chosen.
    public const int MaxFoundLevel = 2;
    public const int AbilitySlots = 2;
    public const int PassiveSlots = 6;
    //Every this many choices there is always a new ability. The other times it's luck.
    public const int ChoicesPerAbility = 3;
    const float AbilityChance = 0.15f;
    const int CardCount = 3;

    //Gold for level 1, 2 and 3.
    private static readonly int[] prices = { 25, 55, 125 };
    const float AbilityPrice = 1.5f;

    private static SaveData saved => SaveGame.Data;
    private static readonly Dictionary<UpgradeId, int> found = new Dictionary<UpgradeId, int>();
    //Set by CreativeMode to try things out. The last one is the newest.
    private static readonly List<KeyValuePair<UpgradeId, int>> tests = new List<KeyValuePair<UpgradeId, int>>();

    //Called whenever a level changes during a run.
    public static event Action Changed;
    //True until the player leaves the shop.
    public static bool ChoicePending { get; private set; }

    //Called by SaveGame, which has just loaded the rest.
    public static void Load()
    {
        found.Clear();
        foreach (SavedUpgrade entry in saved.found)
        {
            if (Enum.TryParse(entry.name, out UpgradeId id))
            {
                found[id] = entry.level;
            }
        }
        tests.Clear();
        Changed = null;
        ChoicePending = false;
    }

    //So the player still has the found ones when they continue on the next floor.
    public static void KeepFound()
    {
        saved.found.Clear();
        foreach (KeyValuePair<UpgradeId, int> pair in found)
        {
            saved.found.Add(new SavedUpgrade { name = pair.Key.ToString(), level = pair.Value });
        }
    }

    public static void StartRun()
    {
        EndRun();
        ChoicePending = false;
    }

    //Everything that only lasts for one run is gone at once, not just when the next one starts.
    public static void EndRun()
    {
        found.Clear();
        saved.found.Clear();
        tests.Clear();
        Changed?.Invoke();
    }

    //The next UpgradeChoice that starts will sell something.
    public static void OpenShop()
    {
        ChoicePending = true;
    }

    public static void ForgetEverything()
    {
        saved.chosen.Clear();
        saved.choicesMade = 0;
        found.Clear();
        saved.found.Clear();
        tests.Clear();
        SaveGame.Save();
        Changed?.Invoke();
    }

    //--- Levels ---

    //0 means the player doesn't have it.
    public static int Level(UpgradeId id)
    {
        //This is asked many times per frame, so it has to be fast and leave no garbage behind.
        for (int i = 0; i < tests.Count; i++)
        {
            if (tests[i].Key == id)
            {
                return tests[i].Value;
            }
        }
        return ChosenLevel(id) + FoundLevel(id);
    }

    public static int ChosenLevel(UpgradeId id)
    {
        List<SavedUpgrade> chosen = saved.chosen;
        if (chosen.Count == 0)
        {
            return 0;
        }
        string name = names[(int)id];
        for (int i = 0; i < chosen.Count; i++)
        {
            if (chosen[i].name == name)
            {
                return chosen[i].level;
            }
        }
        return 0;
    }

    //Turning an UpgradeId into text or back is very slow, so that's only done once.
    private static readonly string[] names = Enum.GetNames(typeof(UpgradeId));
    private static readonly Dictionary<string, UpgradeId> ids = MakeIds();

    private static Dictionary<string, UpgradeId> MakeIds()
    {
        Dictionary<string, UpgradeId> result = new Dictionary<string, UpgradeId>();
        for (int i = 0; i < names.Length; i++)
        {
            result[names[i]] = (UpgradeId)i;
        }
        return result;
    }

    public static int FoundLevel(UpgradeId id)
    {
        found.TryGetValue(id, out int level);
        return level;
    }

    public static List<Upgrade> GetChosen(bool abilities)
    {
        List<Upgrade> result = new List<Upgrade>();
        foreach (SavedUpgrade entry in saved.chosen)
        {
            if (ids.TryGetValue(entry.name, out UpgradeId id) && UpgradeList.Get(id) is Upgrade upgrade && upgrade.isAbility == abilities)
            {
                result.Add(upgrade);
            }
        }
        return result;
    }

    public static List<Upgrade> GetFound()
    {
        return UpgradeList.All.FindAll(upgrade => FoundLevel(upgrade.id) > 0);
    }

    //The abilities that can be used right now, in the order of their keys.
    public static List<Upgrade> GetAbilities()
    {
        List<Upgrade> result = new List<Upgrade>();
        for (int i = tests.Count - 1; i >= 0; i--)
        {
            Upgrade upgrade = UpgradeList.Get(tests[i].Key);
            if (upgrade.isAbility && tests[i].Value > 0)
            {
                result.Add(upgrade);
            }
        }
        result.AddRange(GetChosen(true).FindAll(upgrade => !tests.Exists(pair => pair.Key == upgrade.id)));
        if (result.Count > AbilitySlots)
        {
            result.RemoveRange(AbilitySlots, result.Count - AbilitySlots);
        }
        return result;
    }

    public static void SetTestLevel(UpgradeId id, int level)
    {
        tests.RemoveAll(pair => pair.Key == id);
        tests.Add(new KeyValuePair<UpgradeId, int>(id, level));
        Changed?.Invoke();
    }

    //Some upgrades do nothing without another one, like the ones for traps.
    private static bool IsUseful(Upgrade upgrade, Func<UpgradeId, int> levelOf)
    {
        return upgrade.needs == null || upgrade.needs.Length == 0 || Array.Exists(upgrade.needs, id => levelOf(id) > 0);
    }

    //--- Finding ---

    //Something to find that the player can still use, or null if there is nothing left.
    public static Upgrade RollFound()
    {
        List<Upgrade> options = UpgradeList.All.FindAll(upgrade => upgrade.canBeFound && Level(upgrade.id) < MaxFoundLevel && IsUseful(upgrade, Level));
        return options.Count > 0 ? options[Random.Range(0, options.Count)] : null;
    }

    //Returns false if it wouldn't do anything.
    public static bool Find(UpgradeId id)
    {
        if (Level(id) >= MaxFoundLevel)
        {
            return false;
        }
        if (tests.Exists(pair => pair.Key == id))
        {
            //A level set in creative mode counts instead of the real one, so that's the one to raise.
            SetTestLevel(id, Level(id) + 1);
            return true;
        }
        found[id] = FoundLevel(id) + 1;
        Changed?.Invoke();
        return true;
    }

    //--- Choosing ---

    //For the next level of it.
    public static int PriceOf(Upgrade upgrade)
    {
        int price = prices[Mathf.Min(ChosenLevel(upgrade.id), MaxLevel - 1)];
        return upgrade.isAbility ? Mathf.RoundToInt(price * AbilityPrice) : price;
    }

    //None of them gets a higher level than maxLevel.
    public static List<Upgrade> RollChoices(int maxLevel = MaxLevel)
    {
        List<Upgrade> options = UpgradeList.All.FindAll(upgrade => ChosenLevel(upgrade.id) < maxLevel && IsUseful(upgrade, ChosenLevel));
        List<Upgrade> cards = new List<Upgrade>();

        //One card always makes something better that the player already has.
        AddCard(cards, options.FindAll(upgrade => ChosenLevel(upgrade.id) > 0));
        if ((saved.choicesMade + 1) % ChoicesPerAbility == 0)
        {
            AddCard(cards, options.FindAll(upgrade => upgrade.isAbility && ChosenLevel(upgrade.id) == 0));
        }
        while (cards.Count < CardCount && cards.Count < options.Count)
        {
            bool wantsAbility = Random.value < AbilityChance;
            if (!AddCard(cards, options.FindAll(upgrade => upgrade.isAbility == wantsAbility)))
            {
                AddCard(cards, options);
            }
        }

        //In a random order, so the kinds aren't always in the same place.
        for (int i = cards.Count - 1; i > 0; i--)
        {
            int other = Random.Range(0, i + 1);
            (cards[i], cards[other]) = (cards[other], cards[i]);
        }
        return cards;
    }

    private static bool AddCard(List<Upgrade> cards, List<Upgrade> options)
    {
        List<Upgrade> bag = new List<Upgrade>();
        foreach (Upgrade option in options)
        {
            if (cards.Contains(option))
            {
                continue;
            }
            bag.Add(option);
            //Twice as likely if it fits something the player has.
            if (UpgradeList.All.Exists(other => other.playStyle == option.playStyle && ChosenLevel(other.id) > 0))
            {
                bag.Add(option);
            }
        }
        if (bag.Count == 0)
        {
            return false;
        }
        cards.Add(bag[Random.Range(0, bag.Count)]);
        return true;
    }

    //Does something have to be replaced to make room for this one?
    public static bool NeedsRoom(Upgrade upgrade)
    {
        return ChosenLevel(upgrade.id) == 0
            && GetChosen(upgrade.isAbility).Count >= (upgrade.isAbility ? AbilitySlots : PassiveSlots);
    }

    //Adds it, or makes it one level better. The replaced one, if any, is gone completely.
    public static void Choose(Upgrade upgrade, Upgrade replaced = null)
    {
        SavedUpgrade entry = saved.chosen.Find(other => other.name == upgrade.id.ToString());
        if (entry == null)
        {
            entry = new SavedUpgrade { name = upgrade.id.ToString() };
            int position = replaced != null ? saved.chosen.FindIndex(other => other.name == replaced.id.ToString()) : -1;
            if (position >= 0)
            {
                //In the same place, so the other ability keeps its key.
                saved.chosen[position] = entry;
            }
            else
            {
                saved.chosen.Add(entry);
            }
        }
        entry.level = Mathf.Min(entry.level + 1, MaxLevel);
        SaveGame.Save();
    }

    public static void FinishChoice()
    {
        saved.choicesMade++;
        ChoicePending = false;
        SaveGame.Save();
    }
}
