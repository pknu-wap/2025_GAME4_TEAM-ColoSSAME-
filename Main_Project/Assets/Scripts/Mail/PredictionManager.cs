using System.Collections.Generic;
using UnityEngine;

public class PredictionManager
{
    public const int Draw = -1;                 // pickedTeamId: 무승부 선택

    private readonly int baseReward;
    private readonly float maxOdds;
    private readonly int roundLimit;

    public PredictionManager(int baseReward = 10, float maxOdds = 5f, int roundLimit = 500)
    {
        this.baseReward = baseReward;
        this.maxOdds = maxOdds;
        this.roundLimit = roundLimit;
    }

    public int RoundLimit => roundLimit;

    private void Save(League league) => LeagueManager.Instance.saveManager.SaveLeague(league);

    private int CurrentRound(League league)
    {
        var my = league.teams.Find(t => t.id == league.settings.playerTeamId);
        return (my != null ? my.played : 0) + 1;
    }

    // 이번 라운드 우리 경기를 뺀 모든 경기 (예전 저장의 1경기는 그대로 두고 빠진 경기를 채움)
    public List<Prediction> GetOrCreate(League league)
    {
        int round = CurrentRound(league);
        var r = league.schedule.Find(x => x.roundNumber == round);
        if (r == null) return league.predictions.FindAll(p => p.round == round);

        int playerId = league.settings.playerTeamId;
        bool added = false;
        foreach (var m in r.matches)
        {
            if (m.teamAId == playerId || m.teamBId == playerId) continue;
            if (league.predictions.Exists(p => p.matchId == m.matchId)) continue;
            league.predictions.Add(new Prediction
            {
                round = round,
                matchId = m.matchId,
                teamAId = m.teamAId,
                teamBId = m.teamBId,
            });
            added = true;
        }
        if (added) Save(league);

        var list = league.predictions.FindAll(p => p.round == round);
        list.Sort((a, b) => r.matches.FindIndex(m => m.matchId == a.matchId)
                     .CompareTo(r.matches.FindIndex(m => m.matchId == b.matchId)));
        return list;
    }

    // ===== 확률·배당 (LeagueManager.ProcessRoundResult 의 경기 계산과 같은 식)
    // 무승부 d = 15%→3% (전력 차이), A 승 = (1−d)×전력비, B 승 = (1−d)×(1−전력비)
    public float Probability(Prediction p, int pick)
    {
        float powA = EnemyTeamService.GetTeamPower(p.teamAId);
        float powB = EnemyTeamService.GetTeamPower(p.teamBId);
        float total = powA + powB;
        float pA = total > 0f ? powA / total : 0.5f;
        float d = Mathf.Lerp(0.15f, 0.03f, Mathf.Abs(pA - 0.5f) * 2f);
        if (pick == Draw) return d;
        return pick == p.teamAId ? (1f - d) * pA : (1f - d) * (1f - pA);
    }

    // 배당 = 0.9 ÷ 확률, 상한 승 5배·무승부 10배 (하한 없음: 하한을 두면 확정 수익이 생김)
    public float BetOdds(Prediction p, int pick)
    {
        float prob = Probability(p, pick);
        float cap = pick == Draw ? 10f : 5f;
        return prob > 0f ? Mathf.Min(0.9f / prob, cap) : cap;
    }

    // 배당 1배 미만(확률 90% 초과)은 고를 수 없음
    public bool CanPick(Prediction p, int pick) => BetOdds(p, pick) >= 1f;

    // ===== 라운드 베팅 (전표 담기 → 일괄 확정)
    public bool IsRoundConfirmed(League league)
    {
        int round = CurrentRound(league);
        return league.predictions.Exists(p => p.round == round && p.confirmed);
    }

    public static bool IsFilled(Prediction p) => p.pickedTeamId != 0 && p.stake > 0;

    // 결과·금액 담기 (확정 전에는 골드를 빼지 않음)
    public void SetDraft(League league, Prediction p, int pick, int stake)
    {
        if (p == null || p.confirmed || IsRoundConfirmed(league)) return;
        p.pickedTeamId = pick;
        p.stake = Mathf.Max(0, stake);
        p.oddsX100 = pick != 0 ? Mathf.RoundToInt(BetOdds(p, pick) * 100f) : 0;
        Save(league);
    }

    // 담은 전표 총액 (결과·금액 둘 다 고른 것만)
    public int DraftTotal(League league, Prediction except = null)
    {
        int round = CurrentRound(league), sum = 0;
        foreach (var p in league.predictions)
            if (p.round == round && p != except && IsFilled(p)) sum += p.stake;
        return sum;
    }

    // 이 경기에 더 걸 수 있는 최대 금액 (보유 골드와 라운드 한도 중 작은 값 − 다른 경기 금액)
    public int MaxStakeFor(League league, Prediction p, int gold)
        => Mathf.Max(0, Mathf.Min(roundLimit, gold) - DraftTotal(league, p));

    // 담은 전표 전체를 한 번에 확정 (골드 차감 + 바로 저장 → 불러오기로 다시 걸 수 없음)
    public bool ConfirmRound(League league)
    {
        if (IsRoundConfirmed(league)) return false;
        int total = DraftTotal(league);
        if (total <= 0 || !UserManager.Instance.SpendGold(total)) return false;

        int round = CurrentRound(league);
        foreach (var p in league.predictions)
        {
            if (p.round != round) continue;
            if (IsFilled(p)) p.confirmed = true;
            else { p.pickedTeamId = 0; p.stake = 0; p.oddsX100 = 0; }
        }
        Save(league);
        return true;
    }

    // ===== 예전 승부 예측 (PredictionUI) 호환
    // 배당 = 1/승률 (상한 maxOdds)
    public float CalcOdds(int pickedId, int aId, int bId)
    {
        float powPicked = EnemyTeamService.GetTeamPower(pickedId);
        float powOther = EnemyTeamService.GetTeamPower(pickedId == aId ? bId : aId);
        float total = powPicked + powOther;
        float winProb = total > 0 ? powPicked / total : 0.5f;
        float odds = winProb > 0 ? 1f / winProb : maxOdds;
        return Mathf.Min(odds, maxOdds);
    }

    // 두 팀 배당 표시용
    public (float oddsA, float oddsB) GetOdds(Prediction p)
        => (CalcOdds(p.teamAId, p.teamAId, p.teamBId),
            CalcOdds(p.teamBId, p.teamAId, p.teamBId));

    // 미리보기 보상 
    public int RewardFor(Prediction p, int pickedId)
        => Mathf.RoundToInt(baseReward * CalcOdds(pickedId, p.teamAId, p.teamBId));

    // 확정 보상 (베팅 금액이 있으면 금액 × 배당, 예전 저장은 기본 보상 × 배당)
    public int RewardStored(Prediction p)
        => Mathf.RoundToInt((p.stake > 0 ? p.stake : baseReward) * (p.oddsX100 / 100f));

    public void Predict(League league, string matchId, int pickedTeamId)
    {
        var p = league.predictions.Find(x => x.matchId == matchId);
        if (p == null || p.pickedTeamId != 0) return;
        p.pickedTeamId = pickedTeamId;
        p.oddsX100 = Mathf.RoundToInt(CalcOdds(pickedTeamId, p.teamAId, p.teamBId) * 100f);
        Save(league);
    }

    // 정산: 확정한 베팅만 금액 × 배당 지급 (확정 안 한 전표는 돈을 걸지 않았으므로 보상 없이 닫음)
    // LeagueManager.ProcessRoundResult 끝에서 호출되고, 소식통을 열 때도 한 번 더 확인함
    public string Resolve(League league)
    {
        string msg = null;
        bool changed = false;
        foreach (var p in league.predictions)
        {
            if (p.resolved || p.pickedTeamId == 0) continue;
            var r = league.schedule.Find(x => x.roundNumber == p.round);
            var match = r?.matches.Find(m => m.matchId == p.matchId);
            if (match?.result == null) continue;   // 아직 경기 안 함

            p.resolved = true;
            changed = true;
            if (!p.confirmed) continue;            // 확정한 베팅만 정산 (결과만 고르고 확정 안 한 전표는 보상 없음)

            if (IsHit(league, p))
            {
                int reward = RewardStored(p);
                UserManager.Instance.AddGold(reward);
                msg = Loc.Get("prediction_hit", reward);
            }
            else msg = Loc.Get("prediction_miss");
        }
        if (changed) Save(league);
        return msg;
    }

    private static bool IsHit(League league, Prediction p)
    {
        var match = league.schedule.Find(x => x.roundNumber == p.round)?.matches.Find(m => m.matchId == p.matchId);
        if (match?.result == null) return false;
        return p.pickedTeamId == Draw ? match.result.winner == 0 : match.result.winner == p.pickedTeamId;
    }

    // 지난 라운드 정산 요약 ("지난 라운드 n건 중 n건 적중 · +n G"), 건 수 0이면 표시 안 함
    public (int bets, int hits, int payout) LastRoundSummary(League league)
    {
        int round = CurrentRound(league) - 1, bets = 0, hits = 0, payout = 0;
        foreach (var p in league.predictions)
        {
            if (p.round != round || !p.resolved || p.pickedTeamId == 0) continue;
            if (!p.confirmed) continue;            // 확정한 베팅만 정산 (결과만 고르고 확정 안 한 전표는 보상 없음)
            bets++;
            if (IsHit(league, p)) { hits++; payout += RewardStored(p); }
        }
        return (bets, hits, payout);
    }
}
