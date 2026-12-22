using System;
using System.Collections.Generic;
using BattleK.Scripts.Data.Stat;
using BattleK.Scripts.Data.Type;
using UnityEngine;

[Serializable]
public class User
{
    public string userName;
    public int level = 1;
    public float exp = 0;
    public int money = 100;

    public Dictionary<string, int> inventory;
    public List<Unit> myUnits;

    public List<BuildingLevelSave> buildingLevels = new();
    public List<FormationPresetData> formationPresets = new();

    // 영입 천장: ★4 이상 없이 연속으로 뽑은 횟수 (RecruitManager가 관리)
    public int recruitPity;

    // 도감: 한 번이라도 얻은 용병 ID (RecruitManager가 관리)
    public List<string> codexIds = new();

    [Serializable]
    public class BuildingLevelSave
    {
        public BuildingType type;
        public int level;
    }

    public User()
    {
    }

    public User(string nickname)
    {
        userName = nickname;
        level = 1;
        exp = 0;
        money = 0;
        inventory = new Dictionary<string, int>();
    }

    public void AddGold(int amount)
    {
        money += amount;
        if (money < 0) money = 0;
        Debug.Log($"골드 +{amount}, 총 골드: {money}");
    }

    public bool SpendGold(int amount)
    {
        if (money >= amount)
        {
            money -= amount;
            Debug.Log($"골드 -{amount}, 남은 골드: {money}");
            return true;
        }

        Debug.LogWarning($"골드 부족: {money} / {amount}");
        return false;
    }
}