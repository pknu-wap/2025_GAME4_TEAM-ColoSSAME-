using System.Collections.Generic;
using BattleK.UI.Book;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 시설 강화 페이지 (책 화면)
/// - 왼쪽 시설 대장: 시설 카드(facilitySlots) + 빈 터(emptyLots)
/// - 오른쪽 공사 기록지: 머리 · ① 단계별 효과 · ② 공사 · 아래 한 줄
/// - 카드 하위 이름으로 자동 탐색: Icon, Name, Pips/Pip0.., Effect, CostRow/CostText, ReadyTag, MaxTag, Selected, SelectButton
/// - 단계표 줄 하위: Level, Effect, Highlight, NowTag, NextTag
/// 업그레이드 규칙은 BuildingUpgradeManager 그대로 사용
/// </summary>
public class BuildingUpgradePageUI : MonoBehaviour
{
    private static readonly Color Ink = new Color32(0x59, 0x2A, 0x16, 0xFF);
    private static readonly Color Ink2 = new Color32(0x75, 0x4B, 0x22, 0xFF);
    private static readonly Color Gray = Colosseum.Character.CharacterBookFormat.Gray;
    private static readonly Color Win = new Color32(0x2E, 0x5E, 0x22, 0xFF);
    private static readonly Color Lose = new Color32(0x7E, 0x20, 0x20, 0xFF);
    private const string GoldHex = "#843C0C";

    [Header("필수")]
    [SerializeField] private BuildingUpgradeManager upgradeManager;

    [Header("왼쪽 - 시설 카드 (F01, F02...)와 BuildingType 매핑")]
    [SerializeField] private List<Transform> facilitySlots = new List<Transform>();
    [SerializeField] private List<BuildingType> facilityTypes = new List<BuildingType>();
    [Tooltip("시설 카드가 없는 자리에 보일 빈 터 (앞에서부터 시설 수만큼 숨김)")]
    [SerializeField] private GameObject[] emptyLots;
    [SerializeField] private TMP_Text summaryText;

    [Header("오른쪽 - 공사 기록지 머리")]
    [SerializeField] private Image headerIcon;
    [SerializeField] private TMP_Text headerName;
    [SerializeField] private TMP_Text headerLevel;

    [Header("① 단계별 효과")]
    [SerializeField] private Transform[] levelRows;
    [SerializeField] private TMP_Text whereText;

    [Header("② 공사")]
    [SerializeField] private TMP_Text levelArrowText;
    [SerializeField] private GameObject costRow;
    [SerializeField] private TMP_Text costText;
    [SerializeField] private Button upgradeButton;
    [SerializeField] private GameObject maxText;

    [Header("아래 한 줄")]
    [SerializeField] private TMP_Text noteText;

    private readonly List<SlotCache> slotCaches = new List<SlotCache>();
    private int selectedIndex;
    private string resultNote;
    private Color resultColor;
    private BookPage bookPage;

    private void Awake()
    {
        CacheSlots();
        bookPage = GetComponentInParent<BookPage>();
        if (bookPage != null) bookPage.Opened += ResetView;
        if (upgradeButton != null)
        {
            upgradeButton.onClick.RemoveListener(OnClickUpgrade);
            upgradeButton.onClick.AddListener(OnClickUpgrade);
        }
    }

    private void OnDestroy()
    {
        if (bookPage != null) bookPage.Opened -= ResetView;
    }

    private void OnEnable()
    {
        Loc.Changed += RefreshAll;
        if (upgradeManager != null)
        {
            upgradeManager.OnBuildingUpgraded -= OnBuildingUpgraded;
            upgradeManager.OnBuildingUpgraded += OnBuildingUpgraded;
        }
        if (UserManager.Instance != null)
        {
            UserManager.Instance.OnMoneyChanged -= OnMoneyChanged;
            UserManager.Instance.OnMoneyChanged += OnMoneyChanged;
        }

        ResetView();
    }

    // 들어올 때마다 첫 시설이 골라져 있고 지난 결과 글은 지운다
    private void ResetView()
    {
        selectedIndex = 0;
        resultNote = null;
        RefreshAll();
    }

    private void OnDisable()
    {
        Loc.Changed -= RefreshAll;
        if (upgradeManager != null)
            upgradeManager.OnBuildingUpgraded -= OnBuildingUpgraded;
        if (UserManager.Instance != null)
            UserManager.Instance.OnMoneyChanged -= OnMoneyChanged;
    }

    private void OnMoneyChanged(int _) => RefreshAll();

    private void OnBuildingUpgraded(BuildingType type, int level) => RefreshAll();

    // =============================
    // 슬롯 캐싱
    // =============================

    private void CacheSlots()
    {
        slotCaches.Clear();
        for (int i = 0; i < facilitySlots.Count; i++)
        {
            var root = facilitySlots[i];
            var c = new SlotCache();
            if (root != null)
            {
                c.icon = Find<Image>(root, "Icon");
                c.name = Find<TMP_Text>(root, "Name");
                c.effect = Find<TMP_Text>(root, "Effect");
                c.costRow = FindGO(root, "CostRow");
                c.costText = Find<TMP_Text>(root, "CostRow/CostText");
                c.readyTag = FindGO(root, "ReadyTag");
                c.maxTag = FindGO(root, "MaxTag");
                c.selected = FindGO(root, "Selected");
                var pips = root.Find("Pips");
                if (pips != null)
                    foreach (Transform p in pips) c.pips.Add(p.GetComponent<Image>());
                var btn = Find<Button>(root, "SelectButton");
                if (btn != null)
                {
                    int idx = i;
                    btn.onClick.AddListener(() => Select(idx));
                }
            }
            slotCaches.Add(c);
        }
    }

    private static T Find<T>(Transform root, string path) where T : Component
    {
        var t = root.Find(path);
        return t != null ? t.GetComponent<T>() : null;
    }

    private static GameObject FindGO(Transform root, string path)
    {
        var t = root.Find(path);
        return t != null ? t.gameObject : null;
    }

    // =============================
    // 선택/갱신
    // =============================

    private void Select(int index)
    {
        selectedIndex = index;
        resultNote = null;
        RefreshAll();
    }

    private BuildingType GetTypeByIndex(int index)
    {
        if (facilityTypes != null && index >= 0 && index < facilityTypes.Count)
            return facilityTypes[index];
        return BuildingType.Shop;
    }

    private int Gold => UserManager.Instance != null && UserManager.Instance.user != null ? UserManager.Instance.user.money : 0;

    private void RefreshAll()
    {
        if (upgradeManager == null) return;
        RefreshLeft();
        RefreshDetail();
    }

    private void RefreshLeft()
    {
        int gold = Gold, ready = 0;
        bool allMax = true;

        for (int i = 0; i < slotCaches.Count; i++)
        {
            var c = slotCaches[i];
            var t = GetTypeByIndex(i);
            int lv = upgradeManager.GetCurrentLevel(t);
            bool hasNext = upgradeManager.TryGetNextUpgradeInfo(t, out _, out int cost, out _);
            if (hasNext) allMax = false;
            if (hasNext && gold >= cost) ready++;

            if (c.name != null) c.name.text = GetDisplayName(t);
            if (c.effect != null) c.effect.text = EffectText(t, upgradeManager.GetCurrentDiscountRate(t));
            for (int p = 0; p < c.pips.Count; p++)
            {
                if (c.pips[p] == null) continue;
                c.pips[p].gameObject.SetActive(p < upgradeManager.GetMaxLevel(t));
                c.pips[p].color = p < lv ? Color.white : new Color(1f, 1f, 1f, .3f);
            }
            if (c.maxTag != null) c.maxTag.SetActive(!hasNext);
            if (c.readyTag != null) c.readyTag.SetActive(hasNext && gold >= cost);
            if (c.costRow != null) c.costRow.SetActive(hasNext && gold < cost);
            if (c.costText != null) c.costText.text = $"{cost:N0} G";
            if (c.selected != null) c.selected.SetActive(i == selectedIndex);
        }

        if (emptyLots != null)
            for (int i = 0; i < emptyLots.Length; i++)
                if (emptyLots[i] != null) emptyLots[i].SetActive(i >= slotCaches.Count);

        if (summaryText == null) return;
        if (allMax)
        {
            summaryText.text = Loc.Get("upgrade_summary_max");
            summaryText.color = Gray;
            return;
        }
        string all = Loc.Get("upgrade_summary_count", slotCaches.Count);
        summaryText.text = ready > 0 ? $"<color=#2E5E22>{Loc.Get("upgrade_summary_ready", ready)}</color> · {all}" : all;
        summaryText.color = Ink2;
    }

    private void RefreshDetail()
    {
        var t = GetTypeByIndex(selectedIndex);
        int lv = upgradeManager.GetCurrentLevel(t);
        int maxLv = upgradeManager.GetMaxLevel(t);
        bool hasNext = upgradeManager.TryGetNextUpgradeInfo(t, out int nextLv, out int cost, out _);
        int gold = Gold;

        // 머리
        if (headerIcon != null && selectedIndex < slotCaches.Count && slotCaches[selectedIndex].icon != null)
            headerIcon.sprite = slotCaches[selectedIndex].icon.sprite;
        if (headerName != null) headerName.text = GetDisplayName(t);
        if (headerLevel != null) headerLevel.text = $"Lv.{lv} <color=#5E5044>/ {maxLv}</color>";

        // ① 단계별 효과
        if (levelRows != null)
        {
            for (int i = 0; i < levelRows.Length; i++)
            {
                var row = levelRows[i];
                if (row == null) continue;
                int rowLv = i + 1;
                bool show = rowLv <= maxLv;
                row.gameObject.SetActive(show);
                if (!show) continue;

                bool now = rowLv == lv, next = hasNext && rowLv == nextLv, done = rowLv < lv;
                var lvText = Find<TMP_Text>(row, "Level");
                var effText = Find<TMP_Text>(row, "Effect");
                if (lvText != null) { lvText.text = $"Lv.{rowLv}"; lvText.color = done ? Gray : Ink; }
                if (effText != null) { effText.text = EffectText(t, upgradeManager.GetDiscountRateAt(t, rowLv)); effText.color = done ? Gray : Ink; }
                var hl = FindGO(row, "Highlight"); if (hl != null) hl.SetActive(now);
                var nowTag = FindGO(row, "NowTag"); if (nowTag != null) nowTag.SetActive(now);
                var nextTag = FindGO(row, "NextTag"); if (nextTag != null) nextTag.SetActive(next);
            }
        }
        if (whereText != null) whereText.text = Loc.Get(t == BuildingType.Shop ? "upgrade_where_shop" : "upgrade_where_training");

        // ② 공사
        if (levelArrowText != null)
            levelArrowText.text = hasNext ? $"<color={GoldHex}>Lv.{lv} → Lv.{nextLv}</color>" : $"<color={GoldHex}>{Loc.Get("upgrade_max_tag")}</color>";
        if (costRow != null) costRow.SetActive(hasNext);
        if (costText != null)
        {
            costText.text = $"{cost:N0} G";
            costText.color = gold < cost ? Lose : Ink;
        }
        if (upgradeButton != null)
        {
            upgradeButton.gameObject.SetActive(hasNext);
            upgradeButton.interactable = hasNext && gold >= cost;
        }
        if (maxText != null) maxText.SetActive(!hasNext);

        // 아래 한 줄
        if (noteText == null) return;
        if (resultNote != null) { noteText.text = resultNote; noteText.color = resultColor; }
        else if (!hasNext) { noteText.text = Loc.Get("upgrade_note_now", EffectText(t, upgradeManager.GetCurrentDiscountRate(t))); noteText.color = Win; }
        else if (gold < cost) { noteText.text = Loc.Get("upgrade_note_short", $"{cost - gold:N0}"); noteText.color = Lose; }
        else { noteText.text = Loc.Get("upgrade_note_ready"); noteText.color = Win; }
    }

    private void OnClickUpgrade()
    {
        if (upgradeManager == null) return;
        var t = GetTypeByIndex(selectedIndex);
        if (!upgradeManager.Upgrade(t)) return;

        int lv = upgradeManager.GetCurrentLevel(t);
        resultNote = Loc.Get("upgrade_note_done", lv, EffectText(t, upgradeManager.GetCurrentDiscountRate(t)));
        resultColor = Win;
        RefreshAll();
    }

    private static string EffectText(BuildingType t, float rate)
    {
        int off = Mathf.RoundToInt(rate * 100f);
        if (off <= 0) return Loc.Get("upgrade_eff_none");
        return Loc.Get(t == BuildingType.Shop ? "upgrade_eff_shop" : "upgrade_eff_training", off);
    }

    private static string GetDisplayName(BuildingType t)
    {
        switch (t)
        {
            case BuildingType.Shop: return Loc.Get("facility_009");
            case BuildingType.Training: return Loc.Get("facility_001");
            default: return t.ToString();
        }
    }

    private class SlotCache
    {
        public Image icon;
        public TMP_Text name;
        public TMP_Text effect;
        public GameObject costRow;
        public TMP_Text costText;
        public GameObject readyTag;
        public GameObject maxTag;
        public GameObject selected;
        public readonly List<Image> pips = new List<Image>();
    }
}
