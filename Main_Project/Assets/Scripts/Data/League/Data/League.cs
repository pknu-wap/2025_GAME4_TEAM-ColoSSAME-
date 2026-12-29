using UnityEngine;
using System.Collections.Generic;


    [System.Serializable]
    public class League
    {
        public Settings settings;
        public List<Team> teams;
        public List<Round> schedule;
        
        public int currentRound;
        public int currentMatchIndex;
        public int currentEnemyTeamId;
        public string currentMatchId;
        public List<Prediction> predictions = new();

        public List<UnitNewsEvent> unitEvents = new();  

    [Newtonsoft.Json.JsonIgnore] public EnemyTeam currentEnemy;
    }

    [System.Serializable]
    public class Prediction
    {
        public int round;          
        public string matchId;
        public int teamAId;
        public int teamBId;
        public int pickedTeamId;   // 0 = 고르지 않음, -1 = 무승부
        public int oddsX100;       
        public bool resolved;      
        public int stake;          // 베팅 금액 (0 = 예전 저장: 기본 보상 × 배당)
        public bool confirmed;     // 라운드 일괄 확정 여부 (확정 시 골드 차감)
    }



[System.Serializable]
    public class Settings
    {
        public string name;
        public int totalRounds;
        public PointRule pointRule;
        public int playerTeamId; // 내 팀 id
        public string playerTeamName; // 내 팀 이름
        public int tier;          // ★1~★6
        public string tierName;
    }

    [System.Serializable]
    public class PointRule
    {
        public int win;
        public int draw;
        public int lose;
    }

    [System.Serializable]
    public class Team
    {
        public int id;
        public string fid;
        public string name;
        public string explanation;
        public int played;
        public int win;
        public int draw;
        public int lose;
        public int goalsFor;
        public int goalsAgainst;
        public int points;
        public int rank; // 팀 순위

    }

    [System.Serializable]
    public class Round
    {
        public int roundNumber;
        public List<LeagueMatch> matches;
    }

    [System.Serializable]
    public class LeagueMatch
    {
        public string matchId;
        public int teamAId;
        public int teamBId;
        public Result result;

        // 플레이어 경기에 출전한 양 팀 용병. 전투로 치르지 않은 경기와 예전 저장에는 없다
        [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
        public List<FighterRecord> fighters;
    }

    [System.Serializable]
    public class FighterRecord
    {
        public string id;
        public bool ally;
        public long dealt;
        public long heal;
        public int kills;
        public bool down;

        /// <summary>활약 점수. 전투 결과 창과 엔딩의 MVP를 같은 기준으로 고른다.</summary>
        [Newtonsoft.Json.JsonIgnore] public long Score => dealt + heal;
    }

    [System.Serializable]
    public class Result
    {
        public int winner;
        public int scoreA;
        public int scoreB;
    }
