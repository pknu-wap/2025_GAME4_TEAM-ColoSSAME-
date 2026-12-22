using System.Collections.Generic;
using BattleK.Scripts.Data.Stat;
using Colosseum.Character;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 훈련소 책 화면 표시 전용.
// 훈련·승급·스킬 동작은 기존 스크립트(GetExpButton·AddRarity·SkillTrainManager·SkillSelectUI) 그대로 두고,
// 버튼이 눌린 뒤(기존 onClick 다음 순서) 화면을 다시 그리고 결과 한 줄을 보여 준다.
// 훈련 횟수: 훈련하기를 누르면 GetExpButton.OnClickGetExp()를 고른 횟수만큼 부른다(회당 비용·할인 계산은 기존 그대로).
public class TrainingBookView : MonoBehaviour
{
    private static readonly Color Ink = new Color32(0x59, 0x2A, 0x16, 0xFF);
    private static readonly Color Ink2 = new Color32(0x75, 0x4B, 0x22, 0xFF);
    private static readonly Color TierLabelText = new Color32(0xFC, 0xD5, 0xA9, 0xFF);
    private static readonly Color Gray = CharacterBookFormat.Gray;
    private static readonly Color Win = new Color32(0x2E, 0x5E, 0x22, 0xFF);
    private static readonly Color Lose = new Color32(0x7E, 0x20, 0x20, 0xFF);
    private const string GoldHex = "#843C0C";

    [Header("기존 스크립트")]
    [SerializeField] private GetExpButton getExpButton;
    [SerializeField] private AddRarity addRarity;
    [SerializeField] private SkillTrainManager skillTrainManager;
    [SerializeField] private BuildingUpgradeManager buildingUpgradeManager;

    [Header("왼쪽 · 카드 9장 (fighterList 자식 순서)")]
    [SerializeField] private Transform fighterListParent;
    [SerializeField] private GameObject[] emptyCards;
    [SerializeField] private string portraitPath = "FaceMask/playerImage";
    [SerializeField] private TMP_Text summaryText;

    [Header("오른쪽 · 머리")]
    [SerializeField] private GameObject logContent;
    [SerializeField] private GameObject emptyLog;
    [SerializeField] private Image headerPortrait;
    [SerializeField] private TMP_Text headerName;
    [SerializeField] private TMP_Text headerTierLevel;
    [SerializeField] private TMP_Text[] statTexts; // HP · ATK · DEF · AGI
    [SerializeField] private StatCorrectionTable statTable;
    [SerializeField] private ClassBaseStatTable classTable;

    [Header("① 훈련")]
    [SerializeField] private TMP_Text expText;
    [SerializeField] private RectTransform expFill;
    [SerializeField] private RectTransform expPreview;
    [SerializeField] private GameObject costRow;     // 횟수 줄 + 금액 줄
    [SerializeField] private TMP_Text costText;      // 🪙 n G 사용 · 훈련 후 n G
    [SerializeField] private GameObject maxLevelText; // 최고 레벨 안내 2줄
    [SerializeField] private Button trainButton;
    [SerializeField] private TMP_Text trainLabel;
    [SerializeField] private Button countZeroButton;
    [SerializeField] private Button countDownButton;
    [SerializeField] private Button countUpButton;
    [SerializeField] private Button countMaxButton;
    [SerializeField] private TMP_InputField countInput;
    [SerializeField] private NumberDrag countDrag;

    [Header("② 승급")]
    [SerializeField] private TMP_Text rankArrowText;
    [SerializeField] private TMP_Text rateText;
    [SerializeField] private TMP_Text rankConditionText;
    [SerializeField] private GameObject rankButtons;
    [SerializeField] private Button rateUpButton;
    [SerializeField] private TMP_Text rateUpLabel;
    [SerializeField] private Button rankButton;
    [SerializeField] private TMP_Text rankLabel;
    [SerializeField] private TMP_Text topRankText;

    [Header("③ 스킬 (티어 2 · 티어 3 · 궁극기)")]
    [SerializeField] private CanvasGroup[] skillTierLabels;
    [SerializeField] private TMP_Text[] skillLockTexts;
    [SerializeField] private Button[] skillSwapButtons;
    [SerializeField] private Button[] skillUpButtons;
    [SerializeField] private Button[] skillSelectButtons;

    [Header("아래 한 줄")]
    [SerializeField] private TMP_Text noteText;

    private struct Snapshot
    {
        public string unitId;
        public int level, tier, gold;
        public float exp, bonus;
    }

    private Snapshot _before;
    private string _note;
    private Color _noteColor;
    private string _noteUnitId;
    private bool _hooked;
    private int _count = 1;
    private string _countUnitId;

    private void OnEnable()
    {
        Hook();
        Loc.Changed += Refresh;
        EnsureSelection();
        Refresh();
    }

    private void OnDisable() => Loc.Changed -= Refresh;

    // 초상화는 기존 슬롯이 비동기로 불러오므로, 불러온 뒤 머리 그림에 옮긴다.
    private void LateUpdate()
    {
        if (headerPortrait == null) return;
        Image src = FindPortrait(SelectedIndex());
        Sprite s = src != null && src.enabled ? src.sprite : null;
        if (headerPortrait.sprite != s)
        {
            headerPortrait.sprite = s;
            headerPortrait.enabled = s != null;
        }
    }

    private void Hook()
    {
        if (_hooked) return;
        _hooked = true;
        if (fighterListParent != null)
            foreach (Transform card in fighterListParent)
            {
                Button b = card.GetComponent<Button>();
                if (b != null) b.onClick.AddListener(OnCardClicked);
            }
        if (trainButton != null) trainButton.onClick.AddListener(OnTrained);
        if (countZeroButton != null) countZeroButton.onClick.AddListener(() => SetCount(0));
        if (countDownButton != null) countDownButton.onClick.AddListener(() => SetCount(_count - 1));
        if (countUpButton != null) countUpButton.onClick.AddListener(() => SetCount(_count + 1));
        if (countMaxButton != null) countMaxButton.onClick.AddListener(() => SetCount(MaxCount(Selected())));
        if (countDrag != null) countDrag.Bind(() => _count, SetCount);
        if (countInput != null)
        {
            countInput.contentType = TMP_InputField.ContentType.IntegerNumber;
            countInput.onEndEdit.AddListener(v => { int n; SetCount(int.TryParse(v, out n) ? n : _count); });
        }
        if (rateUpButton != null) rateUpButton.onClick.AddListener(OnRateUp);
        if (rankButton != null) rankButton.onClick.AddListener(OnRankUp);
        if (skillUpButtons != null)
            foreach (Button b in skillUpButtons)
                if (b != null) b.onClick.AddListener(() => SetNote(Loc.Get("train_note_skill_up"), Ink2));
        if (skillSelectButtons != null)
            foreach (Button b in skillSelectButtons)
                if (b != null) b.onClick.AddListener(() => SetNote(Loc.Get("train_note_skill_learn"), Win));
    }

    // 들어왔을 때 고른 용병이 없으면 첫 용병을 고른다.
    private void EnsureSelection()
    {
        List<Unit> units = Units();
        if (units == null || units.Count == 0) return;
        UserManager um = UserManager.Instance;
        if (!string.IsNullOrEmpty(um.selectedUnitId) && um.GetMyUnitById(um.selectedUnitId) != null) return;

        um.SetSelectedUnit(units[0].Id);
        if (getExpButton != null) getExpButton.RefreshSelectedUnitUI();
        if (addRarity != null && addRarity.isActiveAndEnabled) addRarity.RefreshSelectedUnitUI();
        if (skillTrainManager != null && skillTrainManager.isActiveAndEnabled) skillTrainManager.RefreshUnit();
    }

    private void OnCardClicked()
    {
        _note = null;
        Refresh();
    }

    private void SetCount(int n)
    {
        _note = null; // 횟수를 바꾸면 지난 결과 대신 새 계획을 보여 준다
        _count = Mathf.Clamp(n, 0, Mathf.Max(MaxCount(Selected()), 0));
        Refresh();
    }

    // 고른 횟수만큼 기존 훈련을 부른다. 한 번마다 그때 레벨 비용으로 골드를 쓰므로 미리 보인 합계와 같다.
    private void OnTrained()
    {
        Unit u = Selected();
        if (u == null || u.Id != _before.unitId || getExpButton == null) { Refresh(); return; }
        int done = 0;
        for (int i = 0; i < _count; i++)
        {
            int maxLv = UnitCostCalculator.GetMaxLevelByRarity(u.Tier);
            if (u.Level >= maxLv || UserManager.Instance.user.money < CostAt(u.Level)) break;
            float exp = u.EXP; int lv = u.Level;
            getExpButton.OnClickGetExp();
            u = Selected();
            if (u == null || (u.EXP == exp && u.Level == lv)) break;
            done++;
        }
        // 고른 횟수는 그대로 둔다. 골드나 최고 레벨을 넘으면 Refresh가 맞춘다.
        if (u == null || done == 0) { Refresh(); return; }
        if (u.Level > _before.level) SetNote(Loc.Get("train_note_levelup", u.Level), Win);
        else SetNote(Loc.Get("train_note_done", done * (int)UnitCostCalculator.EXP_GAIN), Ink2);
    }

    private void OnRateUp()
    {
        Unit u = Selected();
        if (u != null && u.bonusSuccessRarity > _before.bonus)
            SetNote(Loc.Get("train_note_rate", (u.bonusSuccessRarity - _before.bonus).ToString("0")), Ink2);
        else Refresh();
    }

    private void OnRankUp()
    {
        Unit u = Selected();
        if (u == null || u.Id != _before.unitId) { Refresh(); return; }
        if (u.Tier > _before.tier) SetNote(Loc.Get("train_note_rank_ok", u.Tier), Win);
        else SetNote(Loc.Get("train_note_rank_fail"), Lose);
    }

    private void SetNote(string text, Color color)
    {
        _note = text;
        _noteColor = color;
        _noteUnitId = UserManager.Instance != null ? UserManager.Instance.selectedUnitId : null;
        Refresh();
    }

    public void Refresh()
    {
        List<Unit> units = Units();
        int count = units != null ? units.Count : 0;
        RefreshCards(units, count);
        RefreshSummary(units, count);

        Unit u = Selected();
        if (logContent != null) logContent.SetActive(u != null);
        if (emptyLog != null) emptyLog.SetActive(u == null);
        if (u == null) return;

        int maxLv = UnitCostCalculator.GetMaxLevelByRarity(u.Tier);
        bool atMax = u.Level >= maxLv;
        bool topRank = u.Tier >= 5;
        int gold = UserManager.Instance.user.money;
        if (_countUnitId != u.Id) { _countUnitId = u.Id; _count = 1; }
        int maxCount = MaxCount(u);
        _count = Mathf.Clamp(_count, 0, atMax ? 0 : Mathf.Max(maxCount, 1));
        int planLv, planCount; float planExp;
        int cost = Plan(u, _count, out planLv, out planExp, out planCount);
        bool shortGold = !atMax && _count > 0 && gold < cost;

        // 머리
        if (headerName != null) headerName.text = Loc.UnitName(u.Id, u.UnitName);
        if (headerTierLevel != null)
            headerTierLevel.text = $"{CharacterBookFormat.Stars(u.Tier, true)}  Lv.{u.Level} <color=#5E5044>/ {maxLv}</color>";
        RefreshStats(u);

        // ① 훈련
        bool preview = !atMax && _count > 0;
        if (expText != null)
            expText.text = $"EXP {u.EXP:0} / 100" + (preview
                ? $" <color={GoldHex}>→ {(planLv > u.Level ? $"Lv.{planLv} · " : "")}{planExp:0}</color>" : "");
        SetFill(expFill, atMax ? 1f : u.EXP / 100f);
        if (expPreview != null)
        {
            float from = u.EXP / 100f, to = planLv > u.Level ? 1f : planExp / 100f;
            expPreview.gameObject.SetActive(preview && to > from);
            expPreview.anchorMin = new Vector2(from, expPreview.anchorMin.y);
            expPreview.anchorMax = new Vector2(to, expPreview.anchorMax.y);
        }
        if (costRow != null) costRow.SetActive(!atMax);
        if (countInput != null && !countInput.isFocused) countInput.SetTextWithoutNotify(_count.ToString());
        if (countZeroButton != null) countZeroButton.interactable = _count > 0;
        if (countDownButton != null) countDownButton.interactable = _count > 0;
        if (countUpButton != null) countUpButton.interactable = _count < maxCount;
        if (countMaxButton != null) countMaxButton.interactable = _count < maxCount;
        if (costText != null)
        {
            string used = Loc.Get("train_cost_spent", shortGold ? $"<color=#7E2020>{cost} G</color>" : $"<color=#592A16>{cost} G</color>");
            string after = shortGold
                ? $"<color=#7E2020>{Loc.Get("train_cost_short", cost - gold)}</color>"
                : Loc.Get("train_cost_after", $"<color=#592A16>{gold - cost:N0} G</color>");
            costText.text = $"{used}  ·  {after}"; // 앞의 동전 아이콘은 같은 줄의 Image
            costText.color = Ink2;
        }
        if (maxLevelText != null) maxLevelText.SetActive(atMax);
        if (trainButton != null)
        {
            trainButton.gameObject.SetActive(!atMax);
            trainButton.interactable = _count > 0 && !shortGold;
        }
        if (trainLabel != null) trainLabel.text = _count > 1 ? Loc.Get("train_button_n", _count) : Loc.Get("playertrain_007");

        // ② 승급
        float rate = addRarity != null ? addRarity.GetSuccessRateFor(u) : 0f;
        if (rankArrowText != null)
        {
            rankArrowText.gameObject.SetActive(!topRank);
            rankArrowText.text = $"<color={GoldHex}>★{u.Tier} → ★{u.Tier + 1}</color>";
        }
        if (rateText != null)
        {
            rateText.text = topRank
                ? $"<color={GoldHex}>★5</color>"
                : Loc.Get("train_success", rate.ToString("0"))
                  + (u.bonusSuccessRarity > 0 ? $" <color=#2E5E22>(+{u.bonusSuccessRarity:0})</color>" : "");
        }
        if (rankConditionText != null) rankConditionText.gameObject.SetActive(false);
        if (rankLabel != null) rankLabel.text = atMax ? Loc.Get("train_rank_button") : Loc.Get("train_rank_need_short", maxLv);
        if (rankButtons != null) rankButtons.SetActive(!topRank);
        if (topRankText != null) topRankText.gameObject.SetActive(topRank);
        if (rateUpButton != null) rateUpButton.interactable = !topRank && rate < 100f;
        if (rateUpLabel != null) rateUpLabel.text = Loc.Get("train_rate_up", addRarity != null ? addRarity.IncreaseAmount : 5);
        if (rankButton != null) rankButton.interactable = !topRank && atMax;

        // ③ 스킬
        RefreshSkills(u);

        // 아래 한 줄
        if (noteText != null)
        {
            if (_note != null && _noteUnitId == u.Id) { noteText.text = _note; noteText.color = _noteColor; }
            else if (shortGold) { noteText.text = Loc.Get("train_note_short_count"); noteText.color = Gray; }
            else if (atMax && !topRank) { noteText.text = Loc.Get("train_note_ready_fail"); noteText.color = Win; }
            else if (atMax) { noteText.text = Loc.Get("train_note_max"); noteText.color = Gray; }
            else
            {
                string plan = _count > 0 ? PlanNote(u, planLv) : null;
                noteText.text = plan ?? Loc.Get("train_note_default");
                noteText.color = plan != null ? Win : Gray;
            }
        }

        _before = new Snapshot
        {
            unitId = u.Id, level = u.Level, exp = u.EXP, tier = u.Tier,
            bonus = u.bonusSuccessRarity, gold = gold
        };
    }

    private void RefreshCards(List<Unit> units, int count)
    {
        if (fighterListParent == null) return;
        string selectedId = UserManager.Instance != null ? UserManager.Instance.selectedUnitId : null;
        for (int i = 0; i < fighterListParent.childCount; i++)
        {
            Transform card = fighterListParent.GetChild(i);
            Unit u = i < count ? units[i] : null;
            if (emptyCards != null && i < emptyCards.Length && emptyCards[i] != null)
                emptyCards[i].SetActive(u == null);
            if (card.gameObject.activeSelf != (u != null)) card.gameObject.SetActive(u != null);
            if (u == null) continue;

            int maxLv = UnitCostCalculator.GetMaxLevelByRarity(u.Tier);
            bool atMax = u.Level >= maxLv;
            bool ready = atMax && u.Tier < 5;

            SetText(card, "Name", Loc.UnitName(u.Id, u.UnitName));
            SetText(card, "TierLevel", $"{CharacterBookFormat.Stars(u.Tier)} Lv.{u.Level}");
            Transform bar = card.Find("ExpBar");
            if (bar != null)
            {
                bar.gameObject.SetActive(!ready);
                SetFill(bar.Find("Fill") as RectTransform, atMax ? 1f : u.EXP / 100f);
            }
            Transform tag = card.Find("ReadyTag");
            if (tag != null) tag.gameObject.SetActive(ready);
            Transform sel = card.Find("Selected");
            if (sel != null) sel.gameObject.SetActive(u.Id == selectedId);
        }
    }

    private void RefreshSummary(List<Unit> units, int count)
    {
        if (summaryText == null) return;
        if (count == 0)
        {
            summaryText.text = Loc.Get("train_summary_empty");
            summaryText.color = Gray;
            return;
        }
        int ready = 0;
        foreach (Unit u in units)
            if (u != null && u.Tier < 5 && u.Level >= UnitCostCalculator.GetMaxLevelByRarity(u.Tier)) ready++;
        string all = Loc.Get("train_summary_count", count);
        summaryText.text = ready > 0 ? $"<color=#2E5E22>{Loc.Get("train_summary_ready", ready)}</color> · {all}" : all;
        summaryText.color = Ink2;
    }

    private void RefreshSkills(Unit u)
    {
        TMP_Text[] names = skillTrainManager != null ? skillTrainManager.skillTexts : null;
        for (int i = 0; i < 3; i++)
        {
            int need = i + 3;
            bool unlocked = u.Tier >= need;
            bool has = unlocked && names != null && i < names.Length && names[i] != null && !string.IsNullOrEmpty(names[i].text);

            if (skillTierLabels != null && i < skillTierLabels.Length && skillTierLabels[i] != null)
                SetTierLabel(skillTierLabels[i], unlocked);
            if (names != null && i < names.Length && names[i] != null)
                names[i].gameObject.SetActive(has);
            if (skillLockTexts != null && i < skillLockTexts.Length && skillLockTexts[i] != null)
            {
                skillLockTexts[i].gameObject.SetActive(!has);
                skillLockTexts[i].text = unlocked ? Loc.Get("train_skill_empty") : Loc.Get("train_skill_locked", need);
            }
            if (skillSwapButtons != null && i < skillSwapButtons.Length && skillSwapButtons[i] != null)
                skillSwapButtons[i].gameObject.SetActive(unlocked);
            if (skillUpButtons != null && i < skillUpButtons.Length && skillUpButtons[i] != null)
                skillUpButtons[i].gameObject.SetActive(has);
        }
    }

    // 못 여는 티어는 바탕만 흐리게 하고 글자는 어둡게 해서 읽히게 한다
    private static void SetTierLabel(CanvasGroup label, bool unlocked)
    {
        label.alpha = 1f;
        var plate = label.GetComponentInChildren<Image>(true);
        if (plate != null) plate.color = new Color(1f, 1f, 1f, unlocked ? 1f : 0.4f);
        var text = label.GetComponentInChildren<TMP_Text>(true);
        if (text != null) text.color = unlocked ? TierLabelText : Ink;
    }

    private int CostAt(int level)
    {
        int baseCost = UnitCostCalculator.CalculateGoldCost(level);
        return buildingUpgradeManager != null ? buildingUpgradeManager.GetDiscountedTrainingCost(baseCost) : baseCost;
    }

    // n회 훈련 결과(AddUnitExp와 같은 규칙: 100마다 레벨 업, 최고 레벨에서 멈춤)와 총비용.
    private int Plan(Unit u, int n, out int lv, out float exp, out int done)
    {
        lv = u.Level; exp = u.EXP; done = 0;
        int maxLv = UnitCostCalculator.GetMaxLevelByRarity(u.Tier), cost = 0;
        while (done < n && lv < maxLv)
        {
            cost += CostAt(lv);
            exp += UnitCostCalculator.EXP_GAIN;
            while (exp >= 100f) { exp -= 100f; lv++; }
            done++;
        }
        if (lv >= maxLv) exp = 0f;
        return cost;
    }

    // 가진 골드로 할 수 있는 최대 횟수.
    private int MaxCount(Unit u)
    {
        if (u == null || UserManager.Instance == null || UserManager.Instance.user == null) return 0;
        int lv = u.Level, gold = UserManager.Instance.user.money, k = 0;
        float exp = u.EXP;
        int maxLv = UnitCostCalculator.GetMaxLevelByRarity(u.Tier);
        while (lv < maxLv && gold >= CostAt(lv) && k < 999)
        {
            gold -= CostAt(lv);
            exp += UnitCostCalculator.EXP_GAIN;
            while (exp >= 100f) { exp -= 100f; lv++; }
            k++;
        }
        return k;
    }

    private bool TryStats(Unit u, int level, out BattleStats stats)
    {
        CharacterData data = UnitDataManager.Instance != null && UnitDataManager.Instance.IsLoaded
            ? UnitDataManager.Instance.GetCharacterData(u.Id) : null;
        return BattleStats.TryGet(data, u, statTable, classTable, out stats, level);
    }

    // 전투와 같은 능력치
    private void RefreshStats(Unit u)
    {
        if (statTexts == null) return;
        bool ok = TryStats(u, u.Level, out BattleStats s);
        int[] v = { s.Hp, s.Attack, s.Defense, s.Agility };
        for (int i = 0; i < statTexts.Length && i < v.Length; i++)
            if (statTexts[i] != null) statTexts[i].text = ok ? v[i].ToString() : "-";
    }

    // 고른 횟수로 레벨이 오르면 그때 오르는 능력치 한 줄 (안 오르면 null)
    private string PlanNote(Unit u, int planLevel)
    {
        if (planLevel <= u.Level || !TryStats(u, u.Level, out BattleStats now) || !TryStats(u, planLevel, out BattleStats plan)) return null;
        return Loc.Get("train_note_plan", planLevel, plan.Hp - now.Hp, plan.Attack - now.Attack, plan.Defense - now.Defense);
    }

    private static void SetFill(RectTransform fill, float value)
    {
        if (fill == null) return;
        fill.anchorMax = new Vector2(Mathf.Clamp01(value), fill.anchorMax.y);
        fill.gameObject.SetActive(value > 0f);
    }

    private static void SetText(Transform root, string path, string text)
    {
        Transform t = root.Find(path);
        TMP_Text tmp = t != null ? t.GetComponent<TMP_Text>() : null;
        if (tmp != null) tmp.text = text;
    }

    private Image FindPortrait(int index)
    {
        if (fighterListParent == null || index < 0 || index >= fighterListParent.childCount) return null;
        Transform t = fighterListParent.GetChild(index).Find(portraitPath);
        return t != null ? t.GetComponent<Image>() : null;
    }

    private int SelectedIndex()
    {
        List<Unit> units = Units();
        if (units == null || UserManager.Instance == null) return -1;
        string id = UserManager.Instance.selectedUnitId;
        return string.IsNullOrEmpty(id) ? -1 : units.FindIndex(x => x != null && x.Id == id);
    }

    private static List<Unit> Units()
    {
        UserManager um = UserManager.Instance;
        return um != null && um.user != null ? um.user.myUnits : null;
    }

    private static Unit Selected()
    {
        UserManager um = UserManager.Instance;
        if (um == null || um.user == null || string.IsNullOrEmpty(um.selectedUnitId)) return null;
        return um.GetMyUnitById(um.selectedUnitId);
    }
}
