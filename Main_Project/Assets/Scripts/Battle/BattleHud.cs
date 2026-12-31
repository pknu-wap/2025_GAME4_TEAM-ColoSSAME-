using System;
using System.Collections;
using System.Collections.Generic;
using BattleK.Scripts.AI;
using BattleK.Scripts.Combat.Damage;
using BattleK.Scripts.Manager;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BattleScreen
{
    /// <summary>
    /// 전투 화면. 시작 연출 → 전투(위쪽 용병 칸, 발밑 막대, 정보창) → 결과 창.
    /// 전투 계산은 건드리지 않고 값과 사건만 읽는다. 시작 대기·일시정지·배속은 Time.timeScale로 한다.
    /// </summary>
    public class BattleHud : MonoBehaviour
    {
        private const float BigHit = .25f; // 최대 체력의 이만큼을 한 번에 잃으면 큰 타격
        private const float ReadyTimeout = 20f;
        private const float HintFade = .3f;
        private const string HintSeenKey = "BattleTapHintSeen"; // 이 기기에서 용병을 눌러 본 적이 있는지

        [Serializable]
        public class Flag
        {
            public RectTransform root;
            public Image crest;
            public TMP_Text nameText;
        }

        [SerializeField] private LeagueSceneManager league;
        [SerializeField] private RectTransform area;
        [SerializeField] private BattleTapArea tapArea;
        [SerializeField] private BattleUnitCard[] allyCards;
        [SerializeField] private BattleUnitCard[] foeCards;
        [SerializeField] private BattleUnitMark[] marks;
        [SerializeField] private BattleSparks sparks;
        [SerializeField] private CanvasGroup tapHint; // 용병을 눌러 본 적이 없을 때만 나오는 한 줄 안내
        [SerializeField] private BattleInfoPanel infoPanel;
        [SerializeField] private BattleResultView resultView;

        [Header("위쪽 판·버튼")]
        [SerializeField] private RectTransform topBar;
        [SerializeField] private RectTransform buttons;
        [SerializeField] private TMP_Text roundText;
        [SerializeField] private TMP_Text allyCount;
        [SerializeField] private TMP_Text foeCount;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button speedButton;
        [SerializeField] private TMP_Text speedText;

        [Header("시작 연출")]
        [SerializeField] private CanvasGroup shade;
        [SerializeField] private Flag myFlag;
        [SerializeField] private Flag foeFlag;
        [SerializeField] private Sprite[] crestSprites;
        [SerializeField] private TMP_Text startText;

        [Header("일시정지")]
        [SerializeField] private GameObject pauseRoot;
        [SerializeField] private Slider soundSlider;
        [SerializeField] private Button resumeButton;

        [Header("바뀌지 않는 글자")]
        [SerializeField] private TMP_Text[] labels;
        [SerializeField] private string[] labelKeys;

        private readonly List<BattleUnit> units = new List<BattleUnit>();
        private Transform ringRoot;
        private AI_Manager ai;
        private Camera cam;
        private bool ready;
        private bool holding;
        private bool paused;
        private bool fast;
        private bool finished;
        private bool hintSeen;

        private void Awake()
        {
            pauseButton.onClick.AddListener(() => SetPaused(true));
            resumeButton.onClick.AddListener(() => SetPaused(false));
            speedButton.onClick.AddListener(() =>
            {
                fast = !fast;
                speedText.text = fast ? "x2" : "x1";
                ApplyTime();
            });
            soundSlider.onValueChanged.AddListener(value => SettingsManager.Instance?.SetMasterVolume(value));
            tapArea.Tapped += HandleTap;
        }

        private void OnEnable()
        {
            Loc.Changed += RefreshText;
            SetSlide(0f);
            foreach (BattleUnitMark mark in marks) mark.gameObject.SetActive(false);
            infoPanel.gameObject.SetActive(false);
            hintSeen = PlayerPrefs.GetInt(HintSeenKey, 0) == 1;
            tapHint.gameObject.SetActive(!hintSeen);
            tapHint.alpha = 0f;
            resultView.gameObject.SetActive(false);
            pauseRoot.SetActive(false);
            myFlag.root.gameObject.SetActive(false);
            foeFlag.root.gameObject.SetActive(false);
            startText.gameObject.SetActive(false);
            shade.alpha = 0f;
            if (AI_Manager.Instance != null) AI_Manager.Instance.HoldAI = true;
            StartCoroutine(Begin());
        }

        private void OnDisable()
        {
            Loc.Changed -= RefreshText;
            if (ai != null) ai.HoldAI = false;
            else if (AI_Manager.Instance != null) AI_Manager.Instance.HoldAI = false;
            if (ai != null && ai.Combat != null) ai.Combat.Events.Damaged -= HandleDamaged;
            if (ringRoot != null) Destroy(ringRoot.gameObject);
            Time.timeScale = 1f;
        }

        // =============================
        // 시작
        // =============================

        private IEnumerator Begin()
        {
            float waited = 0f;
            while (!IsReady())
            {
                waited += Time.unscaledDeltaTime;
                if (waited > ReadyTimeout)
                {
                    Debug.LogError("[BattleHud] 용병 준비가 끝나지 않아 전투 화면을 시작하지 못했습니다.");
                    yield return LeaveBattle();
                    yield break;
                }
                yield return null;
            }

            holding = true;
            ApplyTime();
            cam = Camera.main;
            ai.Combat.Events.Damaged += HandleDamaged;
            ringRoot = new GameObject("BattleRings").transform;
            Collect(ai.playerUnits, true, allyCards);
            Collect(ai.enemyUnits, false, foeCards);
            for (int i = 0; i < marks.Length; i++) marks[i].Bind(i < units.Count ? units[i] : null, area, ringRoot);
            RefreshText();
            ready = true;

            yield return PlayIntro();
            holding = false;
            if (ai != null) ai.HoldAI = false;
            ApplyTime();
        }

        /// <summary>전투를 시작할 수 없을 때. 안내를 보여 주고 책 화면으로 돌아간다. 결과는 저장하지 않아 다시 도전할 수 있다.</summary>
        private IEnumerator LeaveBattle()
        {
            shade.alpha = .7f;
            startText.text = Loc.Get("battle_failed");
            startText.fontSize = 48f;
            startText.alpha = 1f;
            startText.transform.localScale = Vector3.one;
            startText.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(2.5f);
            SceneTransition.Instance.Load("Book");
        }

        private bool IsReady()
        {
            ai = AI_Manager.Instance;
            if (ai == null || ai.Combat == null) return false;
            ai.HoldAI = true;
            HideOldBars(ai.playerUnits);
            HideOldBars(ai.enemyUnits);
            return IsInitialized(ai.playerUnits) && IsInitialized(ai.enemyUnits);
        }

        private static bool IsInitialized(List<StaticAICore> cores) => cores.Count > 0 && cores.TrueForAll(c => c != null && c.IsInitialized);

        /// <summary>용병 프리팹에 붙은 예전 체력 막대. 새 발밑 막대와 겹치므로 그리지 않는다.</summary>
        private static void HideOldBars(List<StaticAICore> cores)
        {
            foreach (StaticAICore core in cores)
            {
                if (core == null || core.HPBar == null) continue;
                Canvas canvas = core.HPBar.GetComponentInParent<Canvas>(true);
                if (canvas != null) canvas.enabled = false;
            }
        }

        private void Collect(List<StaticAICore> cores, bool ally, BattleUnitCard[] cards)
        {
            for (int i = 0; i < cards.Length; i++)
            {
                BattleUnit unit = i < cores.Count ? new BattleUnit(cores[i], ally) : null;
                if (unit != null) units.Add(unit);
                cards[i].Bind(unit, Select);
            }
        }

        /// <summary>두 가문 깃발이 펼쳐지고 '전투 시작'이 찍힌 뒤 위쪽 판이 내려온다. 약 2초.</summary>
        private IEnumerator PlayIntro()
        {
            for (float t = 0f; t < 2.35f; t += Mathf.Min(Time.unscaledDeltaTime, .05f))
            {
                shade.alpha = .5f * (1f - Ease(Part(t, 1.75f, 2.25f)));
                float fold = 1f - Part(t, 1.7f, 1.95f);
                SetFlag(myFlag, Back(Part(t, .15f, .55f)) * fold);
                SetFlag(foeFlag, Back(Part(t, .3f, .7f)) * fold);

                float stamp = Part(t, .85f, 1f);
                startText.gameObject.SetActive(stamp > 0f && t < 1.95f);
                startText.alpha = stamp * (1f - Part(t, 1.75f, 1.95f));
                startText.transform.localScale = Vector3.one * (Mathf.Lerp(2.2f, 1f, Ease(stamp)) * (1f + .25f * Part(t, 1.75f, 1.95f)));

                SetSlide(Ease(Part(t, 1.95f, 2.35f)));
                yield return null;
            }
            shade.alpha = 0f;
            SetSlide(1f);
        }

        private static void SetFlag(Flag flag, float open)
        {
            flag.root.gameObject.SetActive(open > .02f);
            flag.root.localScale = new Vector3(1f, Mathf.Max(.12f, open), 1f);
        }

        /// <summary>위쪽 판과 아래 버튼이 화면 밖(0)에서 제자리(1)로 들어온다.</summary>
        private void SetSlide(float k)
        {
            topBar.anchoredPosition = new Vector2(0f, 210f * (1f - k));
            buttons.anchoredPosition = new Vector2(0f, -210f * (1f - k));
        }

        private static float Part(float t, float from, float to) => Mathf.Clamp01((t - from) / (to - from));
        private static float Ease(float x) => 1f - Mathf.Pow(1f - x, 3f);
        private static float Back(float x) => x <= 0f ? 0f : 1f + 2.7f * Mathf.Pow(x - 1f, 3f) + 1.7f * Mathf.Pow(x - 1f, 2f);

        // =============================
        // 전투 중
        // =============================

        private void LateUpdate()
        {
            if (!ready) return;
            if (!finished && league.resultPanel.activeSelf)
            {
                Finish();
                return;
            }
            if (finished) return;

            BattleUnit selected = infoPanel.Unit;
            int allies = 0, foes = 0;
            for (int i = 0; i < units.Count; i++)
            {
                BattleUnit unit = units[i];
                marks[i].Tick(cam, unit == selected);
                if (unit.IsDown) continue;
                if (unit.IsAlly) allies++;
                else foes++;
            }
            TickCards(allyCards, true, selected);
            TickCards(foeCards, false, selected);
            allyCount.text = allies.ToString();
            foeCount.text = foes.ToString();
            if (infoPanel.gameObject.activeSelf) infoPanel.Tick(IsPanelCrowded());
            TickHint();
        }

        private void TickHint()
        {
            if (!tapHint.gameObject.activeSelf) return;
            if (paused) tapHint.alpha = 0f;
            else tapHint.alpha = Mathf.MoveTowards(tapHint.alpha, hintSeen || holding ? 0f : 1f, Time.unscaledDeltaTime / HintFade);
            if (hintSeen && tapHint.alpha <= 0f) tapHint.gameObject.SetActive(false);
        }

        private void TickCards(BattleUnitCard[] cards, bool ally, BattleUnit selected)
        {
            int index = 0;
            foreach (BattleUnit unit in units)
                if (unit.IsAlly == ally) cards[index++].Tick(unit == selected);
        }

        private void HandleDamaged(DamageResult result)
        {
            if (result.Evaded || result.Blocked || result.AppliedDamage <= 0 || !result.Target) return;
            if (result.Request.Delivery == DamageDelivery.Periodic) return; // 독처럼 계속 깎이는 피해는 조용히

            bool big = result.Killed || result.AppliedDamage >= result.Target.Health.Max * BigHit;
            sparks.Burst(BattleUnitMark.ToArea(cam, area, result.Target.transform.position), big);
            if (big) PixelFxCameraShake.Play(result.Killed ? .12f : .08f, .28f);
        }

        private void Select(BattleUnit unit)
        {
            if (!ready || finished) return;
            infoPanel.Show(unit == infoPanel.Unit ? null : unit, IsPanelCrowded());
            if (hintSeen) return;
            hintSeen = true;
            PlayerPrefs.SetInt(HintSeenKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>누른 곳에서 가장 가까운 용병을 고른다. 빈 곳을 누르면 정보창을 닫는다.</summary>
        private void HandleTap(Vector2 screenPoint)
        {
            if (!ready || finished) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screenPoint, null, out Vector2 point);
            BattleUnit nearest = null;
            float best = 85f;
            foreach (BattleUnit unit in units)
            {
                if (unit.IsDown) continue;
                float distance = Vector2.Distance(point, BattleUnitMark.ToArea(cam, area, unit.Core.transform.position));
                if (distance >= best) continue;
                best = distance;
                nearest = unit;
            }
            if (nearest != null) Select(nearest);
            else infoPanel.Show(null, false);
        }

        /// <summary>아래쪽 정보창 자리에 용병이 서 있는지.</summary>
        private bool IsPanelCrowded()
        {
            foreach (BattleUnit unit in units)
            {
                if (unit.IsDown) continue;
                Vector2 p = BattleUnitMark.ToArea(cam, area, unit.Core.transform.position);
                if (p.y < -320f && Mathf.Abs(p.x) < 770f) return true;
            }
            return false;
        }

        // =============================
        // 일시정지·배속·결과
        // =============================

        private void SetPaused(bool value)
        {
            if (finished || holding) return;
            paused = value;
            pauseRoot.SetActive(paused);
            if (paused && SettingsManager.Instance != null) soundSlider.SetValueWithoutNotify(SettingsManager.Instance.MasterVolume);
            ApplyTime();
        }

        private void ApplyTime() => Time.timeScale = finished ? 1f : holding || paused ? 0f : fast ? 2f : 1f;

        private void Finish()
        {
            finished = true;
            ApplyTime();
            infoPanel.Hide();
            foreach (BattleUnitMark mark in marks) mark.gameObject.SetActive(false);
            Destroy(ringRoot.gameObject);
            topBar.gameObject.SetActive(false);
            buttons.gameObject.SetActive(false);
            tapHint.gameObject.SetActive(false);
            resultView.Show(units, league);
        }

        private void RefreshText()
        {
            for (int i = 0; i < labels.Length; i++) labels[i].text = Loc.Get(labelKeys[i]);
            roundText.text = Loc.Get("match_round", league.RoundNumber);
            ShowTeam(myFlag, league.MyTeam);
            ShowTeam(foeFlag, league.OpponentTeam);
            foreach (BattleUnitCard card in allyCards) card.RefreshText();
            foreach (BattleUnitCard card in foeCards) card.RefreshText();
            infoPanel.RefreshText();
            if (finished) resultView.Refresh();
        }

        private void ShowTeam(Flag flag, Team team)
        {
            flag.nameText.text = Loc.TeamName(team);
            bool has = team != null && team.id >= 1 && team.id <= crestSprites.Length;
            flag.crest.enabled = has;
            if (has) flag.crest.sprite = crestSprites[team.id - 1];
        }
    }
}
