using System;
using BattleK.Scripts.Data.Stat;
using TMPro;
using UnityEngine;

/// <summary>
/// 시설 메인 페이지의 담당자 쪽지 6장에 현재 상태를 문장으로 채운다. (표시 전용)
/// 이동은 각 쪽지의 BookPageButton이 맡는다.
/// </summary>
public class FacilityNotesView : MonoBehaviour
{
    [Serializable]
    public class Note
    {
        public TMP_Text title;
        public TMP_Text message;
        public TMP_Text signer;
        public GameObject pin;
        public GameObject seal;
        public TMP_Text sealLabel;
    }

    [Header("쪽지 (훈련소, 시설 강화, 치유소, 창고, 상점, 주점 순)")]
    [SerializeField] private Note training;
    [SerializeField] private Note upgrade;
    [SerializeField] private Note healing;
    [SerializeField] private Note storage;
    [SerializeField] private Note shop;
    [SerializeField] private Note bar;

    [Header("데이터")]
    [SerializeField] private BuildingUpgradeManager upgradeManager;
    [SerializeField] private RecruitBookView recruitView;

    private const string Gold = "#843C0C";
    private const string Warn = "#7E2020";

    private static string Hi(object v) => $"<color={Gold}>{v}</color>";
    private static string Bad(object v) => $"<color={Warn}>{v}</color>";

    private void OnEnable()
    {
        Loc.Changed += Refresh;
        if (upgradeManager != null) upgradeManager.OnBuildingUpgraded += OnUpgraded;
        Refresh();
    }

    private void OnDisable()
    {
        Loc.Changed -= Refresh;
        if (upgradeManager != null) upgradeManager.OnBuildingUpgraded -= OnUpgraded;
    }

    private void OnUpgraded(BuildingType type, int level) => Refresh();

    public void Refresh()
    {
        var user = UserManager.Instance != null ? UserManager.Instance.user : null;
        int gold = user != null ? user.money : 0;
        int unitCount = user != null && user.myUnits != null ? user.myUnits.Count : 0;

        // 훈련소: 보유 용병 수 + 훈련비 할인
        int trainOff = DiscountPercent(BuildingType.Training);
        Fill(training, "facility_001",
            trainOff > 0
                ? Loc.Get("facility_note_training", Hi(unitCount), Hi(trainOff))
                : Loc.Get("facility_note_training_nodisc", Hi(unitCount)),
            "facility_note_training_by");

        // 시설 강화: 지금 강화할 수 있는 곳 / 모자란 골드 / 모두 최고 단계
        int ready = 0, minShort = int.MaxValue;
        bool anyNext = false;
        foreach (BuildingType type in Enum.GetValues(typeof(BuildingType)))
        {
            if (upgradeManager == null || !upgradeManager.TryGetNextUpgradeInfo(type, out _, out int cost, out _)) continue;
            anyNext = true;
            if (gold >= cost) ready++;
            else minShort = Mathf.Min(minShort, cost - gold);
        }
        string upgradeMsg = !anyNext ? Loc.Get("facility_note_upgrade_max")
            : ready > 0 ? Loc.Get("facility_note_upgrade_ready", Hi(ready))
            : Loc.Get("facility_note_upgrade_short", Bad(minShort));
        Fill(upgrade, "facility_note_upgrade_title", upgradeMsg, "facility_note_upgrade_by");

        // 치유소: 부상 용병 수와 치료비 합계 (부상자가 있으면 빨간 봉랍)
        int injured = 0, healCost = 0;
        if (user != null && user.myUnits != null)
        {
            foreach (var unit in user.myUnits)
            {
                if (unit == null || unit.currentInjury == InjuryStatus.Healthy) continue;
                injured++;
                healCost += Heal.GetCost(unit.currentInjury);
            }
        }
        Fill(healing, "facility_005",
            injured > 0
                ? Loc.Get("facility_note_healing", Bad(injured), Hi(healCost))
                : Loc.Get("facility_note_healing_none"),
            "facility_note_healing_by");
        SetUrgent(healing, injured > 0);

        // 창고: 보유 아이템 종류 수
        int kinds = 0;
        if (user != null && user.inventory != null)
            foreach (var pair in user.inventory) if (pair.Value > 0) kinds++;
        Fill(storage, "facility_007",
            kinds > 0 ? Loc.Get("facility_note_storage", Hi(kinds)) : Loc.Get("facility_note_storage_empty"),
            "facility_note_storage_by");

        // 상점: 가격 할인
        int shopOff = DiscountPercent(BuildingType.Shop);
        Fill(shop, "facility_009",
            shopOff > 0 ? Loc.Get("facility_note_shop", Hi(shopOff)) : Loc.Get("facility_note_shop_nodisc"),
            "facility_note_shop_by");

        // 주점: 영입 비용 + 숙소 남은 칸
        int free = Mathf.Max(0, UserManager.MaxOwnedUnits - unitCount);
        int recruitCost = recruitView != null ? recruitView.RecruitCost : 0;
        string costText = gold >= recruitCost ? Hi(recruitCost) : Bad(recruitCost);
        Fill(bar, "facility_011",
            free > 0
                ? Loc.Get("facility_note_bar", costText, Hi(free))
                : Loc.Get("facility_note_bar_full", Bad(Loc.Get("facility_note_full"))),
            "facility_note_bar_by");
    }

    private int DiscountPercent(BuildingType type) =>
        upgradeManager != null ? Mathf.RoundToInt(upgradeManager.GetCurrentDiscountRate(type) * 100f) : 0;

    private static void Fill(Note note, string titleKey, string message, string signerKey)
    {
        if (note == null) return;
        if (note.title != null) note.title.text = Loc.Get(titleKey);
        if (note.message != null) note.message.text = message;
        if (note.signer != null) note.signer.text = Loc.Get(signerKey);
    }

    private static void SetUrgent(Note note, bool urgent)
    {
        if (note == null) return;
        if (note.seal != null) note.seal.SetActive(urgent);
        if (note.pin != null) note.pin.SetActive(!urgent);
        if (note.sealLabel != null) note.sealLabel.text = Loc.Get("facility_note_urgent");
    }
}
