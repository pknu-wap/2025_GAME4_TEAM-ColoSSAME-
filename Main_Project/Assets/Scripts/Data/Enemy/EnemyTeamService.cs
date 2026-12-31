using BattleK.Scripts.AI.Skill.Base;
using System.Collections.Generic;
using System.Linq;
using BattleK.Scripts.Data.Stat;
using UnityEngine;

public static class EnemyTeamService
{
    private const int StartEnemyUnitCount = 4;
    private const int MaxEquippedSkills = 3;

    // 최초 생성
    public static void InitializeFromLeague(League league)
    {
        if (league == null) { Debug.LogError("[EnemyTeamService] league가 null입니다."); return; }
        if (league.teams == null) { Debug.LogError("[EnemyTeamService] league.teams가 null입니다."); return; }
        if (UnitDataManager.Instance == null) { Debug.LogError("[EnemyTeamService] UnitDataManager.Instance가 없습니다."); return; }
        if (!UnitDataManager.Instance.IsLoaded) { Debug.LogError("[EnemyTeamService] UnitDataManager 로드가 아직 완료되지 않았습니다."); return; }

        foreach (Team leagueTeam in league.teams)
        {
            if (leagueTeam.id == league.settings.playerTeamId) continue;
            if (EnemySaveManager.Instance.HasTeam(leagueTeam.id)) continue;

            EnemyTeam enemyTeam = CreateEnemyTeamFromLeagueTeam(leagueTeam);
            if (enemyTeam == null) continue;

            EnemySaveManager.Instance.AddTeam(enemyTeam);
        }

        EnemySaveManager.Instance.Save();
        Debug.Log("[EnemyTeamService] 상대팀 초기화 완료");
    }

    private static EnemyTeam CreateEnemyTeamFromLeagueTeam(Team leagueTeam)
    {
        List<CharacterData> familyUnits = UnitDataManager.Instance.GetFamilyUnits(leagueTeam.fid);
        if (familyUnits == null || familyUnits.Count == 0)
        {
            Debug.LogError($"[EnemyTeamService] 가문 유닛을 찾을 수 없습니다. fid: {leagueTeam.fid}");
            return null;
        }

        EnemyTeam enemyTeam = new EnemyTeam(leagueTeam.id, leagueTeam.fid, leagueTeam.name);

        List<CharacterData> recruits = familyUnits
            .Where(character => character.Tier == 1)
            .Take(StartEnemyUnitCount)
            .ToList();

        if (recruits.Count == 0)
            Debug.LogWarning($"[EnemyTeamService] 1성 훈련병이 없습니다. fid: {leagueTeam.fid}");

        foreach (CharacterData character in recruits)
        {
            var unit = new Unit(character.Unit_ID, character.Tier, character.Unit_Name, character.Class)
            {
                Level = 1,
                EXP = 0f
            };
            enemyTeam.units.Add(unit);
        }

        return enemyTeam;
    }

    // 라운드 종료 성장
    public static void GrowUnitsAfterRound(League league, Round playedRound)
    {
        int playerTeamId = league.settings.playerTeamId;
        int cap = league.settings.tier * 10;

        foreach (Team leagueTeam in league.teams)
        {
            if (leagueTeam.id == playerTeamId) continue;

            EnemyTeam team = EnemySaveManager.Instance.GetTeam(leagueTeam.id);
            if (team == null) continue;

            int result = GetTeamResult(playedRound, leagueTeam.id);

            bool changed = false;
            foreach (Unit unit in team.units)
            {
                if (unit.Level >= cap) continue;
                int grow = GrowAmount(result);           
                if (grow > 0)
                {
                    int before = unit.Level;
                    unit.Level = Mathf.Min(unit.Level + grow, cap);
                    changed = true;

                    int gained = unit.Level - before;
                    if (gained >= 2)
                        UnitNewsRecorder.Record(league, playedRound.roundNumber, team, unit, UnitNewsType.LevelJump, gained);
                }
            }
            if (changed) EnemySaveManager.Instance.SaveTeam(team);
        }
    }

    private static int GetTeamResult(Round round, int teamId)
    {
        var match = round.matches.Find(m => m.teamAId == teamId || m.teamBId == teamId);
        if (match?.result == null) return -1;              
        if (match.result.winner == 0) return 0;             
        return match.result.winner == teamId ? 1 : -1;       
    }

    private static int GrowAmount(int result)
    {
        switch (result)
        {
            case 1: return UnityEngine.Random.Range(0, 3);              // 승: 0,1,2
            case 0: return UnityEngine.Random.Range(0, 2);              // 무: 0,1
            default: return UnityEngine.Random.value < 0.25f ? 1 : 0;    // 패: 25% +1
        }
    }

    // 리그 승급 성장
    public static void GrowTeamsForNextLeague(League league, int nextTier)
    {
        if (UnitDataManager.Instance == null) return;

        int playerTeamId = league.settings.playerTeamId;
        int resetLevel = (nextTier - 1) * 10;

        foreach (Team leagueTeam in league.teams)
        {
            if (leagueTeam.id == playerTeamId) continue;

            EnemyTeam team = EnemySaveManager.Instance.GetTeam(leagueTeam.id);
            if (team == null) continue;

            int rankBonus = Mathf.Max(0, 4 - leagueTeam.rank);

            foreach (Unit unit in team.units)
            {
                unit.Tier = Mathf.Min(unit.Tier + 1, 5);
                unit.Level = resetLevel + rankBonus;
                unit.EXP = 0f;

                string gainedSkill = GrantSkillByRarity(unit);
                if (gainedSkill != null)
                    UnitNewsRecorder.Record(league, 0, team, unit, UnitNewsType.NewSkill, unit.Tier, gainedSkill);
            }

            AddNewLowestRarityUnit(league, team, leagueTeam.fid, resetLevel);

            team.growthStage = nextTier;
            EnemySaveManager.Instance.SaveTeam(team);
        }

        Debug.Log($"적 팀 성장 완료 (tier {nextTier}, resetLevel {resetLevel})");
    }

    private static void AddNewLowestRarityUnit(League league, EnemyTeam team, string fid, int startLevel)
    {
        var familyUnits = UnitDataManager.Instance.GetFamilyUnits(fid);
        if (familyUnits == null || familyUnits.Count == 0) return;

        var existingIds = new HashSet<string>(team.units.Select(u => u.Id));

        var remaining = familyUnits
            .Where(c => c.Tier > 1 && !existingIds.Contains(c.Unit_ID))
            .ToList();

        if (remaining.Count == 0)
        {
            Debug.Log($"[EnemyGrowth] {fid} 가문에 추가할 유닛 없음");
            return;
        }

        int minRarity = remaining.Min(c => c.Tier);
        var candidates = remaining.Where(c => c.Tier == minRarity).ToList();

        var picked = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        var newUnit = new Unit(picked.Unit_ID, picked.Tier, picked.Unit_Name, picked.Class)
        {
            Level = startLevel,
            EXP = 0f
        };
        GrantSkillsUpToRarity(newUnit);
        team.units.Add(newUnit);
        UnitNewsRecorder.Record(league, 0, team, newUnit, UnitNewsType.Recruited, newUnit.Tier);

        Debug.Log($"[EnemyGrowth] {team.name}에 {picked.Unit_Name} 추가 (level {startLevel})");
    }

    public static SkillPoolRegistrySO Registry;

    // 등급에 맞는 스킬 자동 부여
    // 실제로 새로 부여된 스킬 이름을 반환 (없으면 null) — 뉴스 기록용
    private static string GrantSkillByRarity(Unit unit)
    {
        var pool = Registry?.GetPool(unit.UnitClass);
        if (pool == null) return null;
        int r = unit.Tier;

        if (r == 3 || r == 4)
        {
            var choices = pool.GetSkillChoices(r);
            if (choices.Count == 0) return null;
            string name = choices[Random.Range(0, choices.Count)].skillName;
            return AddSkill(unit, name) ? name : null;
        }
        if (r == 5)
        {
            var ult = pool.GetUltimate();
            if (ult != null && AddSkill(unit, ult.skillName)) return ult.skillName;
        }
        return null;
    }

    private static bool AddSkill(Unit unit, string skillName)
    {
        if (unit == null || string.IsNullOrEmpty(skillName)) return false;
        unit.OwnedSkills ??= new List<UnitSkill>();
        var added = false;
        if (!unit.OwnedSkills.Exists(s => s != null && s.skillName == skillName))
        {
            unit.OwnedSkills.Add(new UnitSkill(skillName, 1));
            added = true;
        }
        EnsureEquippedSkills(unit);
        return added;
    }

    // 보유 중인 스킬을 빈 장착 슬롯(최대 3개)에 자동 장착
    public static void EnsureEquippedSkills(Unit unit)
    {
        if (unit == null || unit.OwnedSkills == null || unit.OwnedSkills.Count == 0) return;
        unit.EquippedSkills ??= new List<UnitSkill>();

        foreach (var owned in unit.OwnedSkills)
        {
            if (unit.EquippedSkills.Count >= MaxEquippedSkills) break;
            if (owned == null || string.IsNullOrEmpty(owned.skillName)) continue;
            if (unit.EquippedSkills.Exists(e => e != null && e.skillName == owned.skillName)) continue;
            unit.EquippedSkills.Add(new UnitSkill(owned.skillName, Mathf.Max(1, owned.level)));
        }
    }

    // 획득 유닛 스킬 소급 부여
    private static void GrantSkillsUpToRarity(Unit unit)
    {
        var pool = Registry?.GetPool(unit.UnitClass);
        if (pool == null) return;

        for (int r = 3; r <= Mathf.Min(unit.Tier, 4); r++)
        {
            var choices = pool.GetSkillChoices(r);
            if (choices.Count == 0) continue;
            AddSkill(unit, choices[Random.Range(0, choices.Count)].skillName);
        }
        if (unit.Tier >= 5)
        {
            var ult = pool.GetUltimate();
            if (ult != null) AddSkill(unit, ult.skillName);
        }
    }

    // 팀 전력 점수
    public static float GetTeamPower(int teamId)
    {
        EnemyTeam team = EnemySaveManager.Instance.GetTeam(teamId);
        if (team == null || team.units == null) return 0f;

        float power = 0f;
        foreach (var u in team.units)
        {
            power += u.Level * 4f;                          // 레벨 
            //power += u.rarity * 3f;                         // 등급 
            //power += (u.selectedSkills?.Count ?? 0) * 3f;   // 장착 스킬
        }
        return power;
    }
}

