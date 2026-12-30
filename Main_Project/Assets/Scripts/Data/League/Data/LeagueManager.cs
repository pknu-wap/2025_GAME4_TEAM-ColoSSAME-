using UnityEngine;
using System.Linq;
using System;
using System.IO;
using System.Collections.Generic;


public class LeagueManager : MonoBehaviour
{
    public static LeagueManager Instance { get; private set; }

    public League league;

    public LeagueSaveManager saveManager;
    private LeagueSettingManager settingManager;

    [SerializeField] private SkillPoolRegistrySO skillPoolRegistry;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(this.gameObject);

            EnemyTeamService.Registry = skillPoolRegistry;

            saveManager = GetComponent<LeagueSaveManager>();
            settingManager = GetComponent<LeagueSettingManager>();

            league = saveManager.LoadLeague();

            if (league != null)
            {
                Debug.Log("기존 리그 데이터 로드 완료");
            }
            else
            {
                Debug.Log("저장된 리그 데이터가 없습니다. 게임 시작 시 생성됩니다.");
            }

            Debug.Log("LeagueManager 초기화 완료");
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }
    
    // 항상 새로운 리그 데이터를 생성 (버튼에서 호출)
    public void NewLeague()
    {
        
        // 기존 save 파일 삭제
        if (File.Exists(saveManager.SavePath))
        {
            File.Delete(saveManager.SavePath);
            Debug.Log("기존 리그 세이브 파일 삭제 완료");
        }
        
        league = settingManager.InitializeLeague();
        saveManager.SaveLeague(league);

        CalculateRanking();

        Debug.Log("새로운 리그 데이터 생성 완료");
    }

    // 리그 시작 상태를 백업
    public void BackupLeagueStart()
    {
        saveManager.SaveLeague(league);
        EnemySaveManager.Instance.Save();
        UserManager.Instance.SaveUser();

        LeagueBackup.Backup();
    }

    // 리그 시작점으로 롤백 (재도전)
    public void RollbackToLeagueStart()
    {
        if (!LeagueBackup.HasBackup())
        {
            Debug.LogWarning("백업이 없어 롤백 불가");
            return;
        }

        LeagueBackup.Restore();             

        // 메모리도 파일 기준으로 다시 로드
        league = saveManager.LoadLeague();
        EnemySaveManager.Instance.ReloadEnemy();
        UserManager.Instance.ReloadUser();

        // 예전 백업에는 시작 용병이 빠져 있을 수 있다
        if (UserManager.Instance.user.myUnits.Count == 0)
        {
            Team myTeam = league.teams.Find(t => t.id == league.settings.playerTeamId);
            UserManager.Instance.AddInitialUnitsByFamily(myTeam.fid, BackupLeagueStart);
        }

        CalculateRanking();
        RefreshCurrentMatchInfo();
    }

    // 순위 계산 (공동 랭크 반영)
    public void CalculateRanking()
    {
        var sorted = league.teams
            .OrderByDescending(t => t.points)
            .ThenByDescending(t => (t.goalsFor - t.goalsAgainst))
            .ThenByDescending(t => t.goalsFor)
            .ToList();

        int currentRank = 1;
        int sameRankCount = 1;

        for (int i = 0; i < sorted.Count; i++)
        {
            if (i == 0)
            {
                // 첫 팀은 1위
                sorted[i].rank = currentRank;
            }
            else
            {
                Team prev = sorted[i - 1];
                Team curr = sorted[i];

                if (curr.points == prev.points &&
                    (curr.goalsFor - curr.goalsAgainst) == (prev.goalsFor - prev.goalsAgainst) &&
                    curr.goalsFor == prev.goalsFor)
                {
                    // 동률 → 같은 rank 부여
                    curr.rank = prev.rank;
                    sameRankCount++;
                }
                else
                {
                    // 동률 아님 → 순위 증가
                    currentRank += sameRankCount;
                    curr.rank = currentRank;
                    sameRankCount = 1;
                }
            }
        }

        Debug.Log("순위 계산 완료 (공동 랭크 반영)");
    }
    
    // 경기 결과 반영 (예시)
    public void UpdateMatchResult(int roundNumber, string matchId, Result result)
    {
        Round round = league.schedule.Find(r => r.roundNumber == roundNumber);
        if (round == null)
        {
            Debug.LogError($"라운드 {roundNumber}를 찾을 수 없습니다.");
            return;
        }

        LeagueMatch match = round.matches.Find(m => m.matchId == matchId);
        if (match == null)
        {
            Debug.LogError($"매치 {matchId}를 찾을 수 없습니다.");
            return;
        }

        match.result = result;

        // 팀 전적 업데이트
        ApplyMatchResultToTeams(match.teamAId, match.teamBId, result);

        // 순위 계산
        CalculateRanking();

        // 저장
        saveManager.SaveLeague(league);

        Debug.Log($"경기 결과 업데이트 완료: {matchId}");
    }
    
    // 팀 전적 업데이트
    private void ApplyMatchResultToTeams(int teamAId, int teamBId, Result result)
    {
        Team teamA = league.teams.Find(t => t.id == teamAId);
        Team teamB = league.teams.Find(t => t.id == teamBId);

        if (teamA == null || teamB == null)
        {
            Debug.LogError("팀 정보를 찾을 수 없습니다.");
            return;
        }

        teamA.played++;
        teamB.played++;

        teamA.goalsFor += result.scoreA;
        teamA.goalsAgainst += result.scoreB;

        teamB.goalsFor += result.scoreB;
        teamB.goalsAgainst += result.scoreA;

        if (result.scoreA > result.scoreB)
        {
            teamA.win++;
            teamB.lose++;
            teamA.points += league.settings.pointRule.win;
            teamB.points += league.settings.pointRule.lose;
        }
        else if (result.scoreA < result.scoreB)
        {
            teamB.win++;
            teamA.lose++;
            teamB.points += league.settings.pointRule.win;
            teamA.points += league.settings.pointRule.lose;
        }
        else
        {
            teamA.draw++;
            teamB.draw++;
            teamA.points += league.settings.pointRule.draw;
            teamB.points += league.settings.pointRule.draw;
        }
    }
    
    private int GetCurrentRoundNumber()
    {
        int myTeamId = league.settings.playerTeamId;
        Team myTeam = league.teams.Find(t => t.id == myTeamId);

        if (myTeam != null)
        {
            return myTeam.played + 1; // played=0이면 1라운드
        }
        else
        {
            Debug.LogWarning("내 팀 정보를 찾을 수 없습니다.");
            return 1;
        }
    }

    public void ProcessRoundResult(bool isPlayerWin, bool isDraw = false)
    {
        int currentRound = GetCurrentRoundNumber();
        Round round = league.schedule.Find(r => r.roundNumber == currentRound);

        if (round == null)
        {
            Debug.LogWarning("현재 라운드 정보를 찾을 수 없습니다.");
            return;
        }

        int playerTeamId = league.settings.playerTeamId;

        foreach (var match in round.matches)
        {
            Team teamA = league.teams.Find(t => t.id == match.teamAId);
            Team teamB = league.teams.Find(t => t.id == match.teamBId);

            if (teamA == null || teamB == null)
            {
                Debug.LogWarning("팀 정보를 찾을 수 없습니다.");
                continue;
            }

            Result result = new Result();

            if (match.teamAId == playerTeamId || match.teamBId == playerTeamId)
            {
                // 플레이어 경기 처리
                if (isDraw)
                {
                    result.scoreA = 1;
                    result.scoreB = 1;
                    result.winner = 0;                 
                    UserManager.Instance.AddGold(70);  
                }
                else if (isPlayerWin)
                {
                    result.scoreA = match.teamAId == playerTeamId ? 1 : 0;
                    result.scoreB = match.teamBId == playerTeamId ? 1 : 0;
                    result.winner = playerTeamId;
                    
                    UserManager.Instance.AddGold(100);
                }
                else
                {
                    result.scoreA = match.teamAId == playerTeamId ? 0 : 1;
                    result.scoreB = match.teamBId == playerTeamId ? 0 : 1;
                    result.winner = match.teamAId == playerTeamId ? match.teamBId : match.teamAId;
                    
                    UserManager.Instance.AddGold(50);
                }
            }
            else
            {
                // 전력 기반
                float powA = EnemyTeamService.GetTeamPower(teamA.id);
                float powB = EnemyTeamService.GetTeamPower(teamB.id);
                float total = powA + powB;
                float pA = total > 0f ? powA / total : 0.5f;   // A 기본 승률

                float diff = Mathf.Abs(pA - 0.5f) * 2f;              // 0(동급)~1(격차)
                float drawChance = Mathf.Lerp(0.15f, 0.03f, diff);  

                if (UnityEngine.Random.value < drawChance)
                {
                    result.scoreA = 1; 
                    result.scoreB = 1;
                    result.winner = 0;                    // 무승부
                }
                else if (UnityEngine.Random.value < pA)
                {
                    result.scoreA = 2; 
                    result.scoreB = 0;
                    result.winner = teamA.id;             // A 승
                }
                else
                {
                    result.scoreA = 0; 
                    result.scoreB = 2;
                    result.winner = teamB.id;             // B 승
                }
            }

            // 결과 반영
            match.result = result;
            ApplyMatchResultToTeams(teamA.id, teamB.id, result);
        }

        // 적 유닛 레벨 랜덤 성장
        EnemyTeamService.GrowUnitsAfterRound(league, round);

        // 순위 계산 및 저장
        CalculateRanking();
        RefreshCurrentMatchInfo();

        // 소식통 승부 예측 정산 (확정한 베팅의 적중금 지급)
        new PredictionManager().Resolve(league);

        saveManager.SaveLeague(league);

        Debug.Log(" 라운드 결과 처리 완료");

        var ui = FindObjectOfType<LeagueUIManager>();
        FindObjectOfType<ArenaNewsUI>()?.RefreshNews();
        if (ui != null) ui.UpdateAllUI();

    }
    
    public void StartNextLeague()
    {
        int nextTier = Mathf.Min(league.settings.tier + 1, 6);

        // 플레이어 팀 정보 보존 
        int savedPlayerTeamId = league.settings.playerTeamId;
        string savedPlayerTeamName = league.settings.playerTeamName;

        // 적 팀 성장 (새 리그 생성 전에 처리) — 승급/영입 소문이 unitEvents에 쌓임
        EnemyTeamService.GrowTeamsForNextLeague(league, nextTier);
        var carriedUnitEvents = league.unitEvents;

        // 새 리그 생성
        league = settingManager.InitializeLeague();

        // 플레이어 팀 정보 복원
        league.settings.playerTeamId = savedPlayerTeamId;
        league.settings.playerTeamName = savedPlayerTeamName;

        // 새 리그 객체로 소문 이벤트 이관
        league.unitEvents = carriedUnitEvents ?? new List<UnitNewsEvent>();

        league.settings.tier = nextTier;
        league.settings.tierName = GetTierName(nextTier);

        saveManager.SaveLeague(league);

        Debug.Log($"{nextTier}성 {league.settings.tierName} 시작!");

        // 백업
        BackupLeagueStart();

        // 필요하면 씬 이동
        // SceneManager.LoadScene("LeagueScene");
    }
    
    
    
    public bool IsLeagueFinished()
    {
        int myTeamId = league.settings.playerTeamId;
        Team myTeam = league.teams.Find(t => t.id == myTeamId);

        if (myTeam == null) return false;

        return myTeam.played >= league.settings.totalRounds;
    }

    public bool IsPlayerChampion()
    {
        int myTeamId = league.settings.playerTeamId;
        Team myTeam = league.teams.Find(t => t.id == myTeamId);

        if (myTeam == null) return false;

        return myTeam.rank == 1;
    }


    public Sprite GetTeamSprite(int teamId)
    {
        string path = $"TeamImages/team_{teamId}";
        Sprite sprite = Resources.Load<Sprite>(path);

        if (sprite == null)
        {
            Debug.LogWarning($" 팀 스프라이트를 찾을 수 없습니다: {path}");
        }

        return sprite;
    }
    
    public string GetTierName(int tier)
    {
        switch (tier)
        {
            case 1: return Loc.Get("league_tier_1");
            case 2: return Loc.Get("league_tier_2");
            case 3: return Loc.Get("league_tier_3");
            case 4: return Loc.Get("league_tier_4");
            case 5: return Loc.Get("league_tier_5");
            case 6: return Loc.Get("league_tier_6");
            default: return Loc.Get("league_tier_unknown");
        }
    }
    
    public void RefreshCurrentMatchInfo()
    {
        if (league == null)
        {
            Debug.LogWarning(" league가 null입니다.");
            return;
        }

        int playerTeamId = league.settings.playerTeamId;

        Team playerTeam = league.teams.Find(t => t.id == playerTeamId);

        if (playerTeam == null)
        {
            Debug.LogWarning($" 플레이어 팀을 찾을 수 없습니다. id: {playerTeamId}");
            return;
        }

        int currentRoundNumber = playerTeam.played + 1;

        Round currentRound = league.schedule.Find(r => r.roundNumber == currentRoundNumber);

        if (currentRound == null)
        {
            Debug.LogWarning($" 현재 라운드를 찾을 수 없습니다. round: {currentRoundNumber}");
            return;
        }

        LeagueMatch currentMatch = currentRound.matches.Find(
            m => m.teamAId == playerTeamId || m.teamBId == playerTeamId
        );

        if (currentMatch == null)
        {
            Debug.LogWarning($" 현재 라운드에서 플레이어 경기를 찾을 수 없습니다. round: {currentRoundNumber}");
            return;
        }

        int enemyTeamId = currentMatch.teamAId == playerTeamId
            ? currentMatch.teamBId
            : currentMatch.teamAId;

        league.currentRound = currentRoundNumber;
        league.currentMatchId = currentMatch.matchId;
        league.currentEnemyTeamId = enemyTeamId;
        league.currentEnemy = EnemySaveManager.Instance?.GetTeam(enemyTeamId);

        league.currentMatchIndex = currentRound.matches.IndexOf(currentMatch);

        saveManager.SaveLeague(league);

        Debug.Log($" 현재 경기 갱신 완료 / Round: {league.currentRound}, Match: {league.currentMatchId}, Enemy: {league.currentEnemyTeamId}");
    }

}
