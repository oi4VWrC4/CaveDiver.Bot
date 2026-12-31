using UnityEngine;

public enum RunEnd
{
    Died,
    GaveUp,
    Won,
    //The tutorial, which isn't a real run.
    Learned
}

//Which floor the player is on, how much gold they have, and what they take along to the next floor.
//Gold is always kept, no matter how a run ends. All of this is part of the saved game.
public static class RunProgress
{
    //The lift repairs this much of the missing health.
    const float HealedByLift = 0.5f;

    private static SaveData Data => SaveGame.Data;

    //False before the first floor, and after dying, giving up or winning.
    public static bool IsUnderway => Data.isUnderway;
    //0 is the first one.
    public static int Floor => Data.floor;
    //From all runs together, and not spent yet.
    public static int Gold => Data.gold;
    //The highest upgrade level the shop sells. It gets better with every floor.
    public static int ShopLevel { get; private set; } = 1;
    public static RunEnd LastEnd { get; private set; }

    //--- The run ---

    //Called at the start of every floor. Only starts a new run if there is none.
    public static void Begin()
    {
        if (!IsUnderway)
        {
            Data.isUnderway = true;
            Data.floor = 0;
            Data.hasPlayerState = false;
            Data.usedSecondWind = false;
            UpgradeProgress.StartRun();
        }
        Data.isOnFloor = true;
        SaveGame.Save();
    }

    public static void FinishFloor(Inventory player, PlayerEnergy energy)
    {
        UpdateShop();
        Data.health = player.health;
        Data.spares = energy.Spares;
        Data.hasPlayerState = true;
        Data.floor++;
        Data.isOnFloor = false;
        UpgradeProgress.KeepFound();
        SaveGame.Save();
    }

    //After FinishFloor, when the next floor has started. The lift also filled up the energy.
    public static void RestorePlayer(Inventory player, PlayerEnergy energy)
    {
        if (!Data.hasPlayerState)
        {
            return;
        }
        float before = Mathf.Min(Data.health, player.maxHealth);
        player.health = before + (player.maxHealth - before) * HealedByLift;
        energy.SetSpares(Data.spares);
    }

    public static void End(RunEnd end)
    {
        //Several things can kill the player in the same frame.
        if (!IsUnderway)
        {
            return;
        }
        UpdateShop();
        Data.isUnderway = false;
        Data.isOnFloor = false;
        LastEnd = end;
        UpgradeProgress.EndRun();
        SaveGame.Save();
    }

    private static void UpdateShop()
    {
        ShopLevel = Mathf.Min(Floor + 1, UpgradeProgress.MaxLevel);
    }

    //--- The tutorial ---

    public static bool NeedsTutorial => Data.needsTutorial && !IsUnderway;

    //Always without gold, so starting it again and again doesn't pay off.
    public static void BeginTutorial()
    {
        Data.floor = 0;
        Data.gold = 0;
        SaveGame.Save();
    }

    public static void FinishTutorial()
    {
        Data.needsTutorial = false;
        ShopLevel = 1;
        LastEnd = RunEnd.Learned;
        UpgradeProgress.EndRun();
        SaveGame.Save();
    }

    //For CreativeMode.
    public static void JumpTo(int floor)
    {
        Data.needsTutorial = false;
        Data.floor = floor;
    }

    //--- Gold ---

    //Saving is slow, so that waits until the next floor, the end of the run or leaving the game.
    public static void AddGold(int amount)
    {
        Data.gold += amount;
    }

    //Returns false if there isn't enough.
    public static bool TrySpend(int amount)
    {
        if (amount > Gold)
        {
            return false;
        }
        Data.gold -= amount;
        SaveGame.Save();
        return true;
    }

    public static void ForgetGold()
    {
        Data.gold = 0;
        SaveGame.Save();
    }
}