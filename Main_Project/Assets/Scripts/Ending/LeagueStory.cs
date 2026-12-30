using System;
using System.Collections.Generic;
using System.Linq;

namespace Ending
{
    public enum MomentKind { FirstWin, Loss, Streak, Revenge, Top, Clinch, Calm, Missed }

    /// <summary>회상 한 장면. From~To는 그 일이 있었던 라운드.</summary>
    public class Moment
    {
        public MomentKind Kind;
        public int From, To;
        public string Title;
        public string Short;
        public Team Opponent;
        public bool Won; // 이긴 경기 (여러 라운드면 마지막 경기)
        public bool Bad => Kind is MomentKind.Loss or MomentKind.Missed;
    }

    /// <summary>
    /// 끝난 리그의 저장된 라운드 결과에서 회상 장면을 고른다. 값을 읽기만 하고 바꾸지 않는다.
    /// 장면끼리 라운드가 겹치지 않게 중요한 것부터 고르고, 모자라면 인상적인 경기로 채운다.
    /// </summary>
    public class LeagueStory
    {
        public const int MomentCount = 6;

        // LeagueManager.ProcessRoundResult가 주는 골드와 같은 값
        private const int WinGold = 100, DrawGold = 70, LoseGold = 50;

        public readonly List<Moment> Moments = new();
        public readonly int Rounds;
        public readonly Team Team;
        public readonly int Tier;
        public readonly bool FellAndRose;
        public readonly Team Champion; // 우승한 가문
        public readonly int Gap;       // 1위와의 승점 차이

        private readonly LeagueQuery.Outcome[] results; // [라운드]
        private readonly Team[] foes;
        private readonly List<FighterRecord>[] fighters;
        private readonly int[] ranks;
        private readonly bool[] used;

        public int Reward => Team.win * WinGold + Team.draw * DrawGold + Team.lose * LoseGold;

        /// <summary>같은 리그인지 구분하는 값. 다시 불러왔을 때 축하를 또 보여 주지 않는 데 쓴다.</summary>
        public string Signature => $"{Team.id}-{Tier}-" + string.Concat(Enumerable.Range(1, Rounds).Select(r => $"{foes[r]?.id}{Mark(r)}"));

        public bool Won => Champion == Team;

        public Team Foe(int round) => foes[round];

        /// <summary>그 라운드들에 출전한 용병 번호. 활약이 큰 순서이고, 출전 기록이 없으면 비어 있다.</summary>
        public List<string> Fighters(int from, int to, bool ally) =>
            Enumerable.Range(from, to - from + 1).Where(r => fighters[r] != null).SelectMany(r => fighters[r])
                .Where(f => f.ally == ally && !string.IsNullOrEmpty(f.id))
                .GroupBy(f => f.id).OrderByDescending(g => g.Sum(f => f.Score)).ThenByDescending(g => g.Count())
                .Select(g => g.Key).ToList();

        /// <summary>그 라운드들 중 마지막으로 나온 경기에서 쓰러졌는지. Fighters에 있는 용병만 묻는다.</summary>
        public bool Fell(int from, int to, bool ally, string id) =>
            Enumerable.Range(from, to - from + 1).Where(r => fighters[r] != null).SelectMany(r => fighters[r])
                .Last(f => f.ally == ally && f.id == id).down;

        /// <summary>한 리그 동안 가장 활약한 내 용병 번호. 출전 기록이 없으면 null.</summary>
        public string Mvp => Fighters(1, Rounds, true).FirstOrDefault();

        public LeagueStory(League league)
        {
            Team = league.teams.Find(t => t.id == league.settings.playerTeamId);
            Tier = league.settings.tier;
            Rounds = Team.played;
            Champion = Team.rank == 1 ? Team : league.teams.OrderBy(t => t.rank).First(t => t != Team);
            Gap = Champion.points - Team.points;
            results = new LeagueQuery.Outcome[Rounds + 1];
            foes = new Team[Rounds + 1];
            fighters = new List<FighterRecord>[Rounds + 1];
            ranks = new int[Rounds + 1];
            used = new bool[Rounds + 2];

            for (int r = 1; r <= Rounds; r++)
            {
                LeagueMatch match = league.schedule.Find(x => x.roundNumber == r)?.matches
                    .Find(m => m.teamAId == Team.id || m.teamBId == Team.id);
                if (match == null) continue;
                results[r] = LeagueQuery.GetOutcome(match, Team.id);
                fighters[r] = match.fighters;
                foes[r] = league.teams.Find(t => t.id == LeagueQuery.OpponentOf(match, Team.id));
            }

            Pick(ReplaySeason(league));
            FellAndRose = Team.lose > 0;
        }

        // 라운드마다 순위를 다시 계산하고, 우승이 정해진 첫 라운드를 돌려준다 (남은 경기를 모두 져도 1위이거나, 모두 이겨도 1위가 될 수 없을 때)
        private int ReplaySeason(League league)
        {
            PointRule rule = league.settings.pointRule;
            var points = league.teams.ToDictionary(t => t.id, t => 0);
            var goals = league.teams.ToDictionary(t => t.id, t => 0);
            var scored = league.teams.ToDictionary(t => t.id, t => 0);
            int me = Team.id, decided = 0;

            for (int r = 1; r <= Rounds; r++)
            {
                Round round = league.schedule.Find(x => x.roundNumber == r);
                if (round != null)
                    foreach (LeagueMatch m in round.matches)
                    {
                        if (m.result == null) continue;
                        Add(m.teamAId, m.result.scoreA, m.result.scoreB);
                        Add(m.teamBId, m.result.scoreB, m.result.scoreA);
                    }

                ranks[r] = 1 + points.Keys.Count(id => id != me &&
                    (points[id], goals[id], scored[id]).CompareTo((points[me], goals[me], scored[me])) > 0);
                int best = points.Where(p => p.Key != me).Select(p => p.Value).DefaultIfEmpty(0).Max();
                int left = rule.win * (Rounds - r);
                if (decided == 0 && (Won ? points[me] > best + left : points[me] + left < best)) decided = r;
            }
            return decided == 0 ? Rounds : decided;

            void Add(int id, int mine, int theirs)
            {
                if (!points.ContainsKey(id)) return;
                points[id] += mine > theirs ? rule.win : mine < theirs ? rule.lose : rule.draw;
                goals[id] += mine - theirs;
                scored[id] += mine;
            }
        }

        private void Pick(int decided)
        {
            if (Won) Take(MomentKind.Clinch, decided, decided, Loc.Get(decided == Rounds ? "ending_m_clinch_last" : "ending_m_clinch"), Loc.Get("ending_s_clinch"));
            else Take(MomentKind.Missed, decided, decided, Loc.Get(decided == Rounds ? "ending_m_missed_last" : "ending_m_missed"), Loc.Get("ending_s_missed"), Champion);

            var lose = LongestRun(LeagueQuery.Outcome.Lose);
            int losses = lose.to - lose.from + 1;
            if (losses >= 2) Take(MomentKind.Loss, lose.from, lose.to, Loc.Get("ending_m_lose_streak", losses), Loc.Get("ending_s_lose_streak", losses));
            else if (losses == 1) TakeLoss(lose.from);

            var win = LongestRun(LeagueQuery.Outcome.Win);
            int wins = win.to - win.from + 1;
            if (wins >= 3)
            {
                bool comeback = win.from > 1 && results[win.from - 1] == LeagueQuery.Outcome.Lose;
                Take(MomentKind.Streak, win.from, win.to, Loc.Get(comeback ? "ending_m_comeback" : "ending_m_streak", wins), Loc.Get("ending_s_streak", wins));
            }

            int firstWin = FirstRound(r => results[r] == LeagueQuery.Outcome.Win);
            if (firstWin > 0) Take(MomentKind.FirstWin, firstWin, firstWin, Loc.Get("ending_m_first_win"), Loc.Get("ending_s_first_win"));

            int top = FirstRound(r => ranks[r] == 1);
            if (top > 0) Take(MomentKind.Top, top, top, Loc.Get("ending_m_top"), Loc.Get("ending_s_top"));

            // 졌던 상대를 나중에 이긴 경기
            for (int r = Rounds; r > 1; r--)
            {
                if (results[r] != LeagueQuery.Outcome.Win || foes[r] == null) continue;
                if (!Enumerable.Range(1, r - 1).Any(p => foes[p] == foes[r] && results[p] == LeagueQuery.Outcome.Lose)) continue;
                if (Take(MomentKind.Revenge, r, r, Loc.Get("ending_m_revenge", Loc.TeamName(foes[r])), Loc.Get("ending_s_revenge"))) break;
            }

            // 1위를 내줬다가 마지막으로 되찾은 라운드
            int back = Rounds;
            while (back > 1 && ranks[back - 1] == 1) back--;
            if (Won && top > 0 && back > top) Take(MomentKind.Top, back, back, Loc.Get("ending_m_retake"), Loc.Get("ending_s_retake"));

            if (results[Rounds] == LeagueQuery.Outcome.Win)
                Take(Won ? MomentKind.Clinch : MomentKind.Calm, Rounds, Rounds, Loc.Get("ending_m_final"), Loc.Get("ending_s_final"));

            // 남은 자리는 다른 장면에서 가장 멀리 떨어진 경기로 채운다 (이긴 경기 먼저)
            while (Moments.Count < MomentCount)
            {
                int best = Enumerable.Range(1, Rounds).Where(r => !used[r] && foes[r] != null)
                    .OrderBy(r => results[r] == LeagueQuery.Outcome.Win ? 0 : 1).ThenByDescending(Distance).FirstOrDefault();
                if (best == 0) break;
                if (results[best] == LeagueQuery.Outcome.Win) Take(MomentKind.Calm, best, best, Loc.Get("ending_m_win", Loc.TeamName(foes[best])), Loc.Get("ending_s_win"));
                else if (results[best] == LeagueQuery.Outcome.Draw) Take(MomentKind.Calm, best, best, Loc.Get("ending_m_draw"), Loc.Get("ending_s_draw"));
                else TakeLoss(best);
            }
            Moments.Sort((a, b) => a.From.CompareTo(b.From));
        }

        private void TakeLoss(int round) =>
            Take(MomentKind.Loss, round, round, Loc.Get("ending_m_lose_one", Loc.TeamName(foes[round])), Loc.Get("ending_s_lose_one"));

        private int FirstRound(Func<int, bool> match) => Enumerable.Range(1, Rounds).FirstOrDefault(match);

        private bool Take(MomentKind kind, int from, int to, string title, string shortTitle, Team opponent = null)
        {
            if (Moments.Count >= MomentCount) return false;
            for (int r = from; r <= to; r++) if (used[r]) return false;
            for (int r = from; r <= to; r++) used[r] = true;
            Moments.Add(new Moment { Kind = kind, From = from, To = to, Title = title, Short = shortTitle, Opponent = opponent ?? foes[to], Won = results[to] == LeagueQuery.Outcome.Win });
            return true;
        }

        // 이미 고른 장면과 겹치지 않는 가장 긴 연속 기록
        private (int from, int to) LongestRun(LeagueQuery.Outcome outcome)
        {
            var best = (from: 1, to: 0);
            for (int r = 1; r <= Rounds; r++)
            {
                if (results[r] != outcome) continue;
                int start = r;
                while (r < Rounds && results[r + 1] == outcome) r++;
                bool free = true;
                for (int i = start; i <= r; i++) free &= !used[i];
                if (free && r - start > best.to - best.from) best = (start, r);
            }
            return best;
        }

        private int Distance(int round)
        {
            int near = Rounds;
            for (int r = 1; r <= Rounds; r++) if (used[r]) near = Math.Min(near, Math.Abs(r - round));
            return near;
        }

        private char Mark(int r) => results[r] == LeagueQuery.Outcome.Win ? 'W' : results[r] == LeagueQuery.Outcome.Lose ? 'L' : 'D';
    }
}
