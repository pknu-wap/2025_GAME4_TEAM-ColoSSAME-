using System.Collections.Generic;
using BattleK.Scripts.Data.Stat;
using Colosseum.Character;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 훈련소 책 화면 표시 전용.
// 훈련·승급·스킬 동작은 기존 스크립트(GetExpButton·AddRarity·SkillTrainManager·SkillSelectUI) 그대로 두고,
// 버튼이 눌린 뒤(기존 onClick 다음 순서) 화면을 다시 그리고 결과 한 줄을 보여 준다.
public class TrainingBookView : MonoBehaviour
{
    private static readonly Color Ink = new Color32(0x59, 0x2A, 0x16, 0xFF);
    private static readonly Color Ink2 = new Color32(0x75, 0x4B, 0x22, 0xFF);
    private static readonly Color Gray = new Color32(0x6E, 0x60, 0x52, 0xFF);
    private static readonly Color Win = new Color32(0x2E, 0x5E, 0x22, 0xFF);
    private static readonly Color Lose = new Color32(0x7E, 0x20, 0x20, 0xFF);
    private const string GoldHex = "#A0521C";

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

    [Header("① 훈련")]
    [SerializeField] private TMP_Text expText;
    [SerializeField] private RectTransform expFill;
    [SerializeField] private GameObject costRow;
    [SerializeField] private TMP_Text expGainText;
    [SerializeField] private TMP_Text costText;
    [SerializeField] private TMP_Text maxLevelText;
    [SerializeField] private Button trainButton;

    [Header("② 승급")]
    [SerializeField] private TMP_Text rankArrowText;
    [SerializeField] private TMP_Text rateText;
    [SerializeField] private TMP_Text rankConditionText;
    [SerializeField] private GameObject rankButtons;
    [SerializeField] private Button rateUpButton;
    [SerializeField] private TMP_Text rateUpLabel;
    [SerializeField] private Button rankButton;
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

    private void OnTrained()
    {
        Unit u = Selected();
        if (u == null || u.Id != _before.unitId) { Refresh(); return; }
        if (u.Level > _before.level) SetNote(Loc.Get("train_note_levelup", u.Level), Win);
        else if (u.EXP != _before.exp) SetNote(Loc.Get("train_note_done", (int)UnitCostCalculator.EXP_GAIN), Ink2);
        else Refresh();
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
        int cost = TrainingCost(u);
        int gold = UserManager.Instance.user.money;
        bool shortGold = !atMax && gold < cost;

        // 머리
        if (headerName != null) headerName.text = Loc.UnitName(u.Id, u.UnitName);
        if (headerTierLevel != null)
            headerTierLevel.text = $"{CharacterBookFormat.Stars(u.Tier, true)}  Lv.{u.Level} <color=#6E6052>/ {maxLv}</color>";

        // ① 훈련
        if (expText != null) expText.text = $"EXP {u.EXP:0} / 100";
        SetFill(expFill, atMax ? 1f : u.EXP / 100f);
        if (costRow != null) costRow.SetActive(!atMax);
        if (expGainText != null) expGainText.text = Loc.Get("train_exp_gain", (int)UnitCostCalculator.EXP_GAIN);
        if (costText != null)
        {
            costText.text = $"{cost} G";
            costText.color = shortGold ? Lose : Ink;
        }
        if (maxLevelText != null) maxLevelText.gameObject.SetActive(atMax);
        if (trainButton != null) trainButton.interactable = !atMax && !shortGold;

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
        if (rankConditionText != null)
        {
            rankConditionText.gameObject.SetActive(!topRank);
            rankConditionText.text = atMax ? Loc.Get("train_rank_fail_note") : Loc.Get("train_rank_need", maxLv);
            rankConditionText.color = atMax ? Gray : Ink2;
        }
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
            else if (shortGold) { noteText.text = Loc.Get("train_note_short", cost - gold); noteText.color = Lose; }
            else if (atMax && !topRank) { noteText.text = Loc.Get("train_note_ready"); noteText.color = Win; }
            else if (atMax) { noteText.text = Loc.Get("train_note_max"); noteText.color = Gray; }
            else { noteText.text = Loc.Get("train_note_default"); noteText.color = Gray; }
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
                skillTierLabels[i].alpha = unlocked ? 1f : 0.4f;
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

    private int TrainingCost(Unit u)
    {
        int baseCost = UnitCostCalculator.CalculateGoldCost(u.Level);
        return buildingUpgradeManager != null ? buildingUpgradeManager.GetDiscountedTrainingCost(baseCost) : baseCost;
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
