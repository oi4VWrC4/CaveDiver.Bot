using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class SavedUpgrade
{
    //As text, so the save still works if the order of UpgradeId changes.
    public string name;
    public int level;
}

[Serializable]
public class SaveData
{
    //Kept between runs.
    public int gold;
    public List<SavedUpgrade> chosen = new List<SavedUpgrade>();
    public int choicesMade;
    //From starting a new game until the tutorial was finished or skipped.
    public bool needsTutorial;

    //The current run, as it was after the last floor.
    public bool isUnderway;
    //In the middle of a floor. Leaving the game then ends the run.
    public bool isOnFloor;
    public int floor;
    public bool hasPlayerState;
    public float health;
    public int spares;
    //Second Wind saves the player only once per run, not once per floor.
    public bool usedSecondWind;
    public List<SavedUpgrade> found = new List<SavedUpgrade>();
}

//The one saved game. "Continue" on the home screen loads it: the player has all their gold and upgrades again. The run
//only goes on if they left between two floors. Leaving in the middle of one ends it, no matter how, or it would be a way
//out of dying. "New game" deletes the save.
//RunProgress and UpgradeProgress work directly on Data.
public static class SaveGame
{
    const string Key = "Save";

    public static SaveData Data { get; private set; } = new SaveData();

    public static bool Exists => PlayerPrefs.HasKey(Key);
    //Is there anything the player would miss?
    public static bool IsWorthKeeping => Exists && (Data.gold > 0 || Data.chosen.Count > 0 || (Data.isUnderway && Data.floor > 0));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StartGame()
    {
        Application.quitting -= SaveOnQuit;
        Application.quitting += SaveOnQuit;
        Load();
    }

    //Closing the window in the middle of a floor keeps the gold too.
    private static void SaveOnQuit()
    {
        if (Exists)
        {
            Save();
        }
    }

    public static void Load()
    {
        Data = null;
        try
        {
            Data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Key, "{}"));
        }
        catch (ArgumentException)
        {
            Debug.LogWarning("The saved game is damaged, starting without it.");
        }
        Data = Data ?? new SaveData();
        if (Data.isOnFloor)
        {
            Data.isOnFloor = false;
            Data.isUnderway = false;
        }
        if (!Data.isUnderway)
        {
            //Temporary upgrades belong to the run.
            Data.found.Clear();
        }
        UpgradeProgress.Load();
    }

    public static void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data));
        PlayerPrefs.Save();
    }

    //The first floor saves the new one.
    public static void Delete()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
        Load();
    }
}