using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 소식통 페이지: 왼쪽 경기 조각 2×2 + 오른쪽 베팅 전표 + 라운드 일괄 확정.
// 계산·저장은 PredictionManager, 투기장 소식 3줄은 기존 ArenaNewsUI 그대로.
public class MailBetView : MonoBehaviour
{
    [Serializable]
    public class Scrap
    {
        public Button button;
        public RectTransform body;      // 기울기·크기 변경 대상
        public GameObject outline;      // 고른 조각 진한 테두리
        public TMP_Text title;          // 경기 n
        public Image teamA, teamB;
        public TMP_Text nameA, nameB;
        public TMP_Text stake;          // 100 G / 베팅 안 함
        [HideInInspector] public float tilt;
    }

    [Serializable]
    public class ResultCell
    {
        public Button button;
        public Image bg;
        public TMP_Text label;          // 플로라 승 / 무승부
        public TMP_Text odds;           // ×1.65
    }

    [Serializable]
    public class AmountButton
    {
        public Button button;
        public Image bg;
        public TMP_Text label;
    }

    [Header("설정")]
    [SerializeField] private int roundLimit = 500;

    [Header("왼쪽 · 경기 조각 (경기 1~4)")]
    [SerializeField] private Scrap[] scraps = new Scrap[4];
    [SerializeField] private TMP_Text leftTitle;
    [SerializeField] private TMP_Text newsTitle;
    [SerializeField] private TMP_Text[] newsLabels = new TMP_Text[3];   // 리그 / 소문 / 여론 (본문은 ArenaNewsUI)
    [SerializeField] private RectTransform[] newsBodies = new RectTransform[3]; // 라벨 길이(한·영)에 맞춰 본문 시작 위치 조정
    private float[] newsRight;
    [SerializeField] private TMP_Text leagueButtonLabel;

    [Header("오른쪽 · 안내 / 지난 라운드 결과")]
    [SerializeField] private TMP_Text rightTitle;
    [SerializeField] private TMP_Text guide;
    [SerializeField] private Image guideBg;          // 지난 라운드 결과일 때만 켜는 연두 바탕

    [Header("베팅 전표")]
    [SerializeField] private TMP_Text slipTitle;
    [SerializeField] private Image slipTeamA, slipTeamB;
    [SerializeField] private TMP_Text pickLabel, amountLabel;
    [SerializeField] private ResultCell[] cells = new ResultCell[3];   // A 승, 무승부, B 승
    [SerializeField] private AmountButton[] amounts = new AmountButton[5]; // +10 +50 +100 최대 초기화
    [SerializeField] private GameObject summaryGroup;
    [SerializeField] private TMP_Text stakeKey, stakeValue, payoutKey, payoutValue;
    [SerializeField] private TMP_Text slipEmpty;

    [Header("라운드 합계 · 확정")]
    [SerializeField] private TMP_Text totalKey, totalValue, allHitKey, allHitValue;
    [SerializeField] private TMP_Text shortWarning;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Image confirmBg;
    [SerializeField] private TMP_Text confirmLabel;
    [SerializeField] private Sprite primaryDefault, primaryDisabled;
    [SerializeField] private Sprite secondaryDefault, secondaryDisabled;

    [Header("확정 확인창")]
    [SerializeField] private GameObject dialog;
    [SerializeField] private TMP_Text dialogTitle, dialogBody, dialogNote;
    [SerializeField] private Button dialogCancel, dialogOk;
    [SerializeField] private TMP_Text dialogCancelLabel, dialogOkLabel;

    static readonly Color Ink = Hex("#592A16"), Ink2 = Hex("#754B22"), Gray = Colosseum.Character.CharacterBookFormat.Gray,
                          Win = Hex("#2E5E22"), Lose = Hex("#7E2020"), Cream = Hex("#FCD5A9"), OddsInk = Hex("#7A4A12"),
                          OddsSel = Hex("#FFD98A"), CellBg = new Color(0.988f, 0.835f, 0.663f, 0.55f), CellSel = Hex("#7A4A12");
    static readonly int[] Adds = { 10, 50, 100 };

    private PredictionManager manager;
    private List<Prediction> preds = new();
    private int selected;

    private void Awake()
    {
        manager = new PredictionManager(roundLimit: roundLimit);
        newsRight = new float[newsBodies.Length];
        for (int i = 0; i < newsBodies.Length; i++)
            if (newsBodies[i] != null) newsRight[i] = newsBodies[i].anchoredPosition.x + newsBodies[i].sizeDelta.x;

        for (int i = 0; i < scraps.Length; i++)
        {
            int k = i;
            if (scraps[i].body != null) scraps[i].tilt = scraps[i].body.localEulerAngles.z;
            scraps[i].button?.onClick.AddListener(() => { selected = k; Refresh(); });
        }
        for (int i = 0; i < cells.Length; i++) { int k = i; cells[i].button?.onClick.AddListener(() => OnPick(k)); }
        for (int i = 0; i < amounts.Length; i++) { int k = i; amounts[i].button?.onClick.AddListener(() => OnAmount(k)); }
        confirmButton?.onClick.AddListener(OpenDialog);
        dialogCancel?.onClick.AddListener(() => dialog.SetActive(false));
        dialogOk?.onClick.AddListener(OnConfirm);
    }

    private void OnEnable()
    {
        Loc.Changed += Refresh;
        if (UserManager.Instance != null) UserManager.Instance.OnMoneyChanged += OnMoney;
        if (dialog != null) dialog.SetActive(false);

        var league = LeagueManager.Instance?.league;
        if (league != null) manager.Resolve(league);   // 지난 라운드 정산 (적중금 지급)
        Refresh();
    }

    private void OnDisable()
    {
        Loc.Changed -= Refresh;
        if (UserManager.Instance != null) UserManager.Instance.OnMoneyChanged -= OnMoney;
    }

    private void OnMoney(int _) => Refresh();

    private static int Gold => UserManager.Instance?.user?.money ?? 0;
    private Prediction Current => selected >= 0 && selected < preds.Count ? preds[selected] : null;

    // 결과 칸 순서 → pickedTeamId
    private int PickOf(Prediction p, int cell) => cell == 0 ? p.teamAId : cell == 1 ? PredictionManager.Draw : p.teamBId;
    private int CellOf(Prediction p) => p.pickedTeamId == 0 ? -1 : p.pickedTeamId == p.teamAId ? 0 : p.pickedTeamId == PredictionManager.Draw ? 1 : 2;

    public void Refresh()
    {
        SetStaticTexts();
        var league = LeagueManager.Instance?.league;
        preds = league != null ? manager.GetOrCreate(league) : new List<Prediction>();
        selected = Mathf.Clamp(selected, 0, Mathf.Max(0, preds.Count - 1));
        bool locked = league != null && manager.IsRoundConfirmed(league);

        DrawScraps(league, locked);
        DrawGuide(league);
        DrawSlip(league, locked);
        DrawTotals(league, locked);
    }

    private void SetStaticTexts()
    {
        Set(leftTitle, Loc.Get("mailbet_title_left"));
        Set(newsTitle, Loc.Get("mailbet_news_title"));
        Set(leagueButtonLabel, Loc.Get("mailbet_more_league"));
        string[] newsKeys = { "mailbet_news_league", "mailbet_news_rumor", "mailbet_news_crowd" };
        for (int i = 0; i < newsLabels.Length && i < newsKeys.Length; i++)
        {
            Set(newsLabels[i], Loc.Get(newsKeys[i]));
            if (newsLabels[i] == null || i >= newsBodies.Length || newsBodies[i] == null) continue;
            var lr = newsLabels[i].rectTransform;
            float x = lr.anchoredPosition.x + newsLabels[i].preferredWidth + 6f;
            newsBodies[i].anchoredPosition = new Vector2(x, newsBodies[i].anchoredPosition.y);
            newsBodies[i].sizeDelta = new Vector2(newsRight[i] - x, newsBodies[i].sizeDelta.y);
        }
        Set(rightTitle, Loc.Get("mailbet_title_right"));
        Set(slipTitle, Loc.Get("mailbet_slip"));
        Set(pickLabel, Loc.Get("mailbet_step_pick"));
        Set(amountLabel, Loc.Get("mailbet_step_amount"));
        Set(stakeKey, Loc.Get("mailbet_bet_amount"));
        Set(payoutKey, Loc.Get("mailbet_payout"));
        Set(totalKey, Loc.Get("mailbet_total"));
        Set(allHitKey, Loc.Get("mailbet_all_hit"));
        Set(dialogTitle, Loc.Get("mailbet_dialog_title"));
        Set(dialogNote, Loc.Get("mailbet_dialog_note"));
        Set(dialogCancelLabel, Loc.Get("mailbet_cancel"));
        Set(dialogOkLabel, Loc.Get("mailbet_ok"));
        string[] amountKeys = { null, null, null, "mailbet_max", "mailbet_reset" };
        for (int i = 0; i < amounts.Length; i++)
            Set(amounts[i].label, i < 3 ? "+" + Adds[i] : Loc.Get(amountKeys[i]));
    }

    private void DrawScraps(League league, bool locked)
    {
        for (int i = 0; i < scraps.Length; i++)
        {
            var s = scraps[i];
            var p = i < preds.Count ? preds[i] : null;
            if (s.button != null) s.button.gameObject.SetActive(p != null);
            if (p == null) continue;

            bool cur = i == selected;
            if (s.body != null)
            {
                s.body.localEulerAngles = new Vector3(0, 0, cur ? 0 : s.tilt);
                s.body.localScale = Vector3.one * (cur ? 1.04f : 1f);
            }
            if (s.outline != null) s.outline.SetActive(cur);

            Set(s.title, Loc.Get("mailbet_match_n", i + 1));
            SetTeam(league, p.teamAId, s.teamA, s.nameA);
            SetTeam(league, p.teamBId, s.teamB, s.nameB);
            bool filled = PredictionManager.IsFilled(p);
            Set(s.stake, filled ? $"{p.stake} G" : Loc.Get("mailbet_no_bet"),
                filled ? (locked ? Win : Ink) : Gray);
        }
    }

    private void DrawGuide(League league)
    {
        var (bets, hits, payout) = league != null ? manager.LastRoundSummary(league) : (0, 0, 0);
        bool settle = bets > 0;
        if (guideBg != null) guideBg.enabled = settle;
        if (settle)
            Set(guide, Loc.Get("mailbet_last_round", bets, hits, payout), Win);
        else
            Set(guide, Loc.Get("mailbet_guide"), Ink2);
        if (settle && guideBg != null && guide != null)   // 연두 바탕은 글자 길이에 맞춤
        {
            var r = guideBg.rectTransform;
            float w = guide.preferredWidth + 24f, cx = guide.rectTransform.anchoredPosition.x;
            r.sizeDelta = new Vector2(w, r.sizeDelta.y);
            r.anchoredPosition = new Vector2(cx + w * (r.pivot.x - 0.5f), r.anchoredPosition.y);
        }
    }

    private void DrawSlip(League league, bool locked)
    {
        var p = Current;
        if (p == null)
        {
            if (slipTeamA != null) slipTeamA.enabled = false;
            if (slipTeamB != null) slipTeamB.enabled = false;
            foreach (var c in cells) c.button.gameObject.SetActive(false);
            foreach (var a in amounts) a.button.gameObject.SetActive(false);
            if (summaryGroup != null) summaryGroup.SetActive(false);
            Set(slipEmpty, Loc.Get("mailbet_no_match"), Gray);
            if (slipEmpty != null) slipEmpty.gameObject.SetActive(true);
            return;
        }

        SetTeam(league, p.teamAId, slipTeamA, null);
        SetTeam(league, p.teamBId, slipTeamB, null);

        int sel = CellOf(p);
        for (int i = 0; i < cells.Length; i++)
        {
            var c = cells[i];
            c.button.gameObject.SetActive(true);
            int pick = PickOf(p, i);
            bool on = sel == i, can = manager.CanPick(p, pick);
            c.button.interactable = !locked && can;
            c.bg.color = on ? CellSel : CellBg;
            var g = c.button.GetComponent<CanvasGroup>();
            if (g != null) g.alpha = (locked && !on) || !can ? 0.5f : 1f;
            Set(c.label, i == 1 ? Loc.Get("mailbet_draw") : Loc.Get("mailbet_win", TeamName(league, pick)), on ? Cream : Ink);
            float odds = on && p.oddsX100 > 0 ? p.oddsX100 / 100f : manager.BetOdds(p, pick);
            Set(c.odds, "x" + odds.ToString("0.00"), on ? OddsSel : OddsInk);
        }

        int room = manager.MaxStakeFor(league, p, Gold);
        for (int i = 0; i < amounts.Length; i++)
        {
            var a = amounts[i];
            a.button.gameObject.SetActive(true);
            bool dis = locked || (i < 3 ? p.stake + Adds[i] > room : i == 3 ? p.stake >= room : p.stake <= 0);
            a.button.interactable = !dis;
            if (a.bg != null && secondaryDefault != null) a.bg.sprite = dis ? secondaryDisabled : secondaryDefault;
            if (a.label != null) a.label.color = dis ? Gray : i == 4 ? Lose : Ink;
        }

        int pay = sel >= 0 && p.stake > 0 ? manager.RewardStored(p) : 0;
        bool show = p.stake > 0 || pay > 0;
        if (summaryGroup != null) summaryGroup.SetActive(show);
        if (slipEmpty != null) slipEmpty.gameObject.SetActive(!show);
        if (show)
        {
            Set(stakeValue, $"{p.stake} G", locked ? Win : Ink);
            Set(payoutValue, pay > 0 ? $"{pay} G" : Loc.Get("mailbet_pick_result"), pay > 0 ? (locked ? Win : Ink) : Gray);
        }
        else Set(slipEmpty, Loc.Get(locked ? "mailbet_not_bet" : "mailbet_pick_both"), Gray);
    }

    private void DrawTotals(League league, bool locked)
    {
        int total = league != null ? manager.DraftTotal(league) : 0;
        int allHit = 0, count = 0;
        foreach (var p in preds)
            if (PredictionManager.IsFilled(p)) { allHit += manager.RewardStored(p); count++; }

        Set(totalValue, Loc.Get("mailbet_total_value", total, roundLimit));
        Set(allHitValue, $"{allHit} G", Win);

        bool shortGold = !locked && total > Gold;
        if (shortWarning != null) shortWarning.gameObject.SetActive(shortGold);
        if (shortGold) Set(shortWarning, Loc.Get("mailbet_short", total - Gold), Lose);

        bool can = !locked && !shortGold && count > 0;
        if (confirmButton != null) confirmButton.interactable = can;
        if (confirmBg != null && primaryDefault != null) confirmBg.sprite = locked ? primaryDisabled : primaryDefault;
        var g = confirmButton != null ? confirmButton.GetComponent<CanvasGroup>() : null;
        if (g != null) g.alpha = can || locked ? 1f : 0.55f;
        Set(confirmLabel, Loc.Get(locked ? "mailbet_confirmed" : "mailbet_confirm"), Cream);
    }

    // ===== 입력
    private void OnPick(int cell)
    {
        var league = LeagueManager.Instance?.league;
        var p = Current;
        if (league == null || p == null) return;
        manager.SetDraft(league, p, PickOf(p, cell), p.stake);
        Refresh();
    }

    private void OnAmount(int i)
    {
        var league = LeagueManager.Instance?.league;
        var p = Current;
        if (league == null || p == null) return;
        int room = manager.MaxStakeFor(league, p, Gold);
        int stake = i < 3 ? Mathf.Min(room, p.stake + Adds[i]) : i == 3 ? room : 0;
        manager.SetDraft(league, p, p.pickedTeamId, stake);
        Refresh();
    }

    private void OpenDialog()
    {
        var league = LeagueManager.Instance?.league;
        if (league == null || dialog == null) return;
        int count = preds.FindAll(PredictionManager.IsFilled).Count;
        Set(dialogBody, Loc.Get("mailbet_dialog_body", count, manager.DraftTotal(league)));
        dialog.SetActive(true);
    }

    private void OnConfirm()
    {
        var league = LeagueManager.Instance?.league;
        if (league != null) manager.ConfirmRound(league);
        if (dialog != null) dialog.SetActive(false);
        Refresh();
    }

    // ===== 도우미
    private static string TeamName(League league, int teamId) => Loc.TeamName(league?.teams.Find(t => t.id == teamId));

    private static void SetTeam(League league, int teamId, Image img, TMP_Text name)
    {
        if (img != null)
        {
            img.sprite = LeagueManager.Instance != null ? LeagueManager.Instance.GetTeamSprite(teamId) : null;
            img.enabled = img.sprite != null;
        }
        Set(name, TeamName(league, teamId));
    }

    private static void Set(TMP_Text t, string text) { if (t != null) t.text = text ?? ""; }
    private static void Set(TMP_Text t, string text, Color c) { if (t == null) return; t.text = text ?? ""; t.color = c; }

    private static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
}
