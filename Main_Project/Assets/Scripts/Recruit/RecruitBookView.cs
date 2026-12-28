using System;
using System.Collections.Generic;
using BattleK.Scripts.Data.ClassInfo;
using BattleK.Scripts.Data.Stat;
using BattleK.Scripts.Manager;
using BattleK.UI.Book;
using Colosseum.Character;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 주점 페이지 (전체 화면)
/// - 영입 전: 왼쪽 도감 · 가운데 계약서 · 오른쪽 등급 확률과 천장
/// - 1회 결과: 왼쪽 도감 · 가운데 용병과 결과 띠 · 오른쪽 능력치
/// - 10회 결과: 카드 10장 + 오른쪽 선택한 결과
/// - 교체 / 대체품: 왼쪽 기존 용병 9명 · 오른쪽 기존 ↔ 새 용병 비교. 보유 한도를 넘은 결과를 1명씩 처리
/// - 뽑기와 천장은 RecruitManager.RecruitMany, 교체는 ConfirmReplacement / CancelReplacement를 부른다
/// - 교체 대기가 남은 채 화면을 떠나면 남은 결과는 모두 강화석으로 받는다
/// - 카드 하위 이름으로 자동 탐색: Portrait, Name, Level, Stars, Tag, New, Unknown, Frame, Glow, Selected, View
/// </summary>
public class RecruitBookView : MonoBehaviour
{
    private static readonly Color Ink = new Color32(0x59, 0x2A, 0x16, 0xFF);
    private static readonly Color Gray = Colosseum.Character.CharacterBookFormat.Gray;
    private static readonly Color Win = new Color32(0x2E, 0x5E, 0x22, 0xFF);
    private static readonly Color Lose = new Color32(0x7E, 0x20, 0x20, 0xFF);
    private static readonly Color Pale = new Color32(0xF5, 0xE6, 0xC8, 0xFF);
    private static readonly Color Warn = new Color32(0xFF, 0x8F, 0x7A, 0xFF);
    private static readonly Color Silhouette = new Color32(0x2A, 0x18, 0x0E, 0xFF);
    private static readonly Color Released = new Color(1f, 1f, 1f, .4f);
    private static readonly Color Star5 = new Color32(0xE8, 0xB2, 0x3A, 0xFF);
    private static readonly Color Star4 = new Color32(0x9A, 0x6A, 0xD8, 0xFF);
    private static readonly Color Star3 = new Color32(0x5D, 0x8F, 0xC4, 0xFF);

    private const int TenCount = 10;
    private const float MaxBaseStat = 5f; // Stat_Distribution 막대 한 줄의 최댓값

    // 가문 깃발 번호 (Resources/TeamImages/team_N)
    private static readonly string[] FlagOrder =
        { "Caelus", "Flora", "Ignis", "Lumen", "Nox", "Mors", "Fulger", "Mare", "Terra", "Astra" };

    [Serializable]
    private class StaticLabel
    {
        public TMP_Text text;
        public string key;
    }

    private enum State { New, Duplicate, Full }

    private class Entry
    {
        public RecruitResult Result;
        public State State;
        public string Id => Result.Character.Unit_ID;
    }

    [Header("데이터")]
    [SerializeField] private RecruitManager manager;
    [SerializeField] private StatCorrectionTable statTable;
    [SerializeField] private ClassBaseStatTable classTable;
    [SerializeField] private int recruitCost = 100;

    [Header("공통")]
    [SerializeField] private StaticLabel[] labels;
    [SerializeField] private Button backButton;
    [SerializeField] private TMP_Text rosterText;
    [SerializeField] private Sprite frameNormal;
    [SerializeField] private Sprite frameSelected;
    [SerializeField] private Sprite viewNormal;
    [SerializeField] private Sprite viewSelected;

    [Header("도감 (영입 전 · 1회 결과)")]
    [SerializeField] private GameObject codexRoot;
    [SerializeField] private TMP_Text codexFamily;
    [SerializeField] private TMP_Text codexCount;
    [SerializeField] private RectTransform codexLine;
    [SerializeField] private TMP_Text codexDuplicate;
    [SerializeField] private RectTransform codexStone;
    [SerializeField] private TMP_Text codexReward;
    [SerializeField] private Transform[] codexCells;

    [Header("영입 전")]
    [SerializeField] private GameObject idleRoot;
    [SerializeField] private Image flagImage;
    [SerializeField] private TMP_Text contractText;
    [SerializeField] private TMP_Text[] rateTexts;      // ★5 · ★4 · ★3
    [SerializeField] private RectTransform[] rateFills;
    [SerializeField] private TMP_Text pityText;
    [SerializeField] private RectTransform pityFill;
    [SerializeField] private Button oneButton;
    [SerializeField] private Button tenButton;
    [SerializeField] private TMP_Text idleShortText;

    [Header("1회 결과")]
    [SerializeField] private GameObject resultRoot;
    [SerializeField] private RawImage resultPortrait;
    [SerializeField] private Graphic[] resultLights;
    [SerializeField] private Image bandImage;
    [SerializeField] private TMP_Text bandText;
    [SerializeField] private TMP_Text resultName;
    [SerializeField] private TMP_Text resultClass;
    [SerializeField] private TMP_Text resultStars;
    [SerializeField] private TMP_Text[] resultStats;    // 공격 · 방어 · 민첩 · 체력
    [SerializeField] private RectTransform[] resultFills;
    [SerializeField] private TMP_Text resultNote;
    [SerializeField] private Button againButton;
    [SerializeField] private Button resultOkButton;
    [SerializeField] private Button resultHandleButton;
    [SerializeField] private TMP_Text resultShortText;

    [Header("10회 결과")]
    [SerializeField] private GameObject tenRoot;
    [SerializeField] private Transform[] tenCards;
    [SerializeField] private TMP_Text pickIndex;
    [SerializeField] private TMP_Text pickName;
    [SerializeField] private TMP_Text pickStars;
    [SerializeField] private TMP_Text[] pickValues;     // 직업/레벨 · 공격력 · 방어력 · 체력 · 민첩
    [SerializeField] private TMP_Text pickStateTitle;
    [SerializeField] private TMP_Text pickStateText;
    [SerializeField] private GameObject pickStateStone;
    [SerializeField] private TMP_Text tenHint;
    [SerializeField] private Button tenHandleButton;
    [SerializeField] private Button tenOkButton;
    [SerializeField] private Button tenAgainButton;

    [Header("교체 / 대체품")]
    [SerializeField] private GameObject replaceRoot;
    [SerializeField] private TMP_Text replaceRoster;
    [SerializeField] private Transform[] replaceCards;
    [SerializeField] private TMP_Text replacePending;
    [SerializeField] private TMP_Text replaceIndex;
    [SerializeField] private RawImage oldPortrait;
    [SerializeField] private GameObject oldEmpty;
    [SerializeField] private TMP_Text oldName;
    [SerializeField] private RawImage newPortrait;
    [SerializeField] private TMP_Text newName;
    [SerializeField] private TMP_Text[] oldValues;      // 레벨 · 성급 · 공격력 · 방어력 · 체력 · 민첩
    [SerializeField] private TMP_Text[] newValues;
    [SerializeField] private RectTransform replaceStone;
    [SerializeField] private TMP_Text replaceReward;
    [SerializeField] private TMP_Text replaceHint;
    [SerializeField] private TMP_Text replaceWarn;
    [SerializeField] private TMP_Text replaceWarnNote;
    [SerializeField] private Button toResultsButton;
    [SerializeField] private Button takeStoneButton;
    [SerializeField] private Button replaceButton;

    [Header("교체 확인 창 (되돌릴 수 없어서 한 번 더 묻는다)")]
    [SerializeField] private GameObject confirmRoot;
    [SerializeField] private TMP_Text confirmLine;
    [SerializeField] private Button confirmYesButton;
    [SerializeField] private Button confirmNoButton;

    private readonly List<Entry> entries = new List<Entry>();
    private readonly Dictionary<RawImage, string> portraitIds = new Dictionary<RawImage, string>();
    private readonly AddressableAssetLoader<Sprite> portraitLoader = new AddressableAssetLoader<Sprite>();
    private bool replacing;
    private bool confirming;
    private bool rolling;
    private int selected;
    private string replaceTarget;
    private BookPage page;
    private BookPageController pageController;
    private UserManager hookedUser;

    public int RecruitCost => recruitCost;

    private User CurrentUser => UserManager.Instance != null ? UserManager.Instance.user : null;
    private Entry Current => selected >= 0 && selected < entries.Count ? entries[selected] : null;

    private void Awake()
    {
        page = GetComponent<BookPage>();

        Hook(backButton, OnBack);
        Hook(oneButton, () => Roll(1));
        Hook(tenButton, () => Roll(TenCount));
        Hook(againButton, () => Roll(1));
        Hook(tenAgainButton, () => Roll(TenCount));
        Hook(resultOkButton, ResetView);
        Hook(tenOkButton, ResetView);
        Hook(resultHandleButton, OpenReplace);
        Hook(tenHandleButton, OpenReplace);
        Hook(toResultsButton, () => { replacing = false; Refresh(); });
        Hook(takeStoneButton, OnTakeStone);
        Hook(replaceButton, () => { confirming = true; Refresh(); });
        Hook(confirmYesButton, OnReplace);
        Hook(confirmNoButton, () => { confirming = false; Refresh(); });

        for (int i = 0; i < tenCards.Length; i++)
        {
            int index = i;
            Hook(tenCards[i].GetComponent<Button>(), () => { selected = index; Refresh(); });
        }

        for (int i = 0; i < replaceCards.Length; i++)
        {
            int index = i;
            Hook(replaceCards[i].GetComponent<Button>(), () => OnPickOld(index));
        }
    }

    private void OnEnable()
    {
        Loc.Changed += Refresh;
        if (page != null)
        {
            page.Opened += ResetView;
            page.Closed += OnClosed;
        }
        ResetView();
    }

    private void OnDisable()
    {
        Loc.Changed -= Refresh;
        if (page != null)
        {
            page.Opened -= ResetView;
            page.Closed -= OnClosed;
        }
        HookMoney(null);
        OnClosed();
    }

    private void OnDestroy()
    {
        portraitLoader.ReleaseAll();
    }

    private static void Hook(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button != null) button.onClick.AddListener(action);
    }

    private void HookMoney(UserManager target)
    {
        if (hookedUser == target) return;
        if (hookedUser != null) hookedUser.OnMoneyChanged -= OnMoneyChanged;
        hookedUser = target;
        if (hookedUser != null) hookedUser.OnMoneyChanged += OnMoneyChanged;
    }

    private void OnMoneyChanged(int money)
    {
        if (!rolling) Refresh();
    }

    // ---------------------------------------------------------------- 동작

    private void ResetView()
    {
        TakeStoneForAll();
        entries.Clear();
        selected = 0;
        replacing = false;
        confirming = false;
        replaceTarget = null;
        HookMoney(UserManager.Instance);
        Refresh();
    }

    private void OnClosed()
    {
        TakeStoneForAll();
        entries.Clear();

        foreach (RawImage image in portraitIds.Keys)
        {
            if (image == null) continue;
            image.texture = null;
            image.enabled = false;
        }
        portraitIds.Clear();
        portraitLoader.ReleaseAll();
    }

    private void OnBack()
    {
        if (PendingCount() > 0) return;
        if (pageController == null) pageController = GetComponentInParent<BookPageController>();
        if (pageController != null) pageController.GoBack();
    }

    private void Roll(int count)
    {
        if (manager == null || PendingCount() > 0) return;

        rolling = true;
        List<RecruitResult> results = manager.RecruitMany(recruitCost * count, count, out RecruitStatus status);
        rolling = false;

        if (status == RecruitStatus.Success)
        {
            entries.Clear();
            foreach (RecruitResult result in results)
            {
                entries.Add(new Entry
                {
                    Result = result,
                    State = result.RequiresReplacement ? State.Full : result.IsDuplicate ? State.Duplicate : State.New
                });
            }
            selected = 0;
            replacing = false;
            replaceTarget = null;
        }
        Refresh();
    }

    private void OpenReplace()
    {
        if (!SelectPending(true)) return;
        replaceTarget = null;
        replacing = true;
        Refresh();
    }

    private void OnPickOld(int index)
    {
        User user = CurrentUser;
        if (user == null || user.myUnits == null || index >= user.myUnits.Count) return;
        string id = user.myUnits[index].Id;
        replaceTarget = replaceTarget == id ? null : id;
        Refresh();
    }

    private void OnTakeStone()
    {
        Entry entry = Current;
        if (entry == null || entry.State != State.Full) return;
        manager.CancelReplacement(entry.Result);
        entry.State = State.Duplicate;
        NextPending();
    }

    private void OnReplace()
    {
        confirming = false;
        Entry entry = Current;
        if (entry == null || entry.State != State.Full || string.IsNullOrEmpty(replaceTarget)) return;
        if (!manager.ConfirmReplacement(entry.Result, replaceTarget)) return;
        entry.State = State.New;

        // 같은 새 용병이 한 번 더 나와 있으면 이제 보유 중이므로 중복 보상으로 바꾼다.
        foreach (Entry other in entries)
        {
            if (other.State != State.Full || other.Id != entry.Id) continue;
            manager.CancelReplacement(other.Result);
            other.State = State.Duplicate;
        }
        NextPending();
    }

    private void NextPending()
    {
        replaceTarget = null;
        if (!SelectPending(false)) replacing = false;
        Refresh();
    }

    private bool SelectPending(bool keepCurrent)
    {
        if (keepCurrent && Current != null && Current.State == State.Full) return true;
        int index = entries.FindIndex(e => e.State == State.Full);
        if (index < 0) return false;
        selected = index;
        return true;
    }

    private int PendingCount()
    {
        int count = 0;
        foreach (Entry entry in entries)
        {
            if (entry.State == State.Full) count++;
        }
        return count;
    }

    private void TakeStoneForAll()
    {
        if (manager == null || CurrentUser == null) return;
        foreach (Entry entry in entries)
        {
            if (entry.State != State.Full) continue;
            manager.CancelReplacement(entry.Result);
            entry.State = State.Duplicate;
        }
    }

    // ---------------------------------------------------------------- 그리기

    private void Refresh()
    {
        User user = CurrentUser;
        if (user == null || user.myUnits == null || manager == null) return;

        foreach (StaticLabel label in labels)
        {
            if (label.text != null) label.text.text = Loc.Get(label.key);
        }

        bool ten = entries.Count > 1;
        bool one = entries.Count == 1;
        codexRoot.SetActive(!replacing && !ten);
        idleRoot.SetActive(!replacing && entries.Count == 0);
        resultRoot.SetActive(!replacing && one);
        tenRoot.SetActive(!replacing && ten);
        replaceRoot.SetActive(replacing);
        confirmRoot.SetActive(replacing && confirming && !string.IsNullOrEmpty(replaceTarget));

        int owned = user.myUnits.Count;
        rosterText.text = owned + " / " + UserManager.MaxOwnedUnits;
        rosterText.color = owned >= UserManager.MaxOwnedUnits ? Warn : Pale;
        backButton.interactable = PendingCount() == 0;

        if (replacing) RefreshReplace(user);
        else if (ten) RefreshTen(user);
        else
        {
            RefreshCodex(user);
            if (one) RefreshResult(user);
            else RefreshIdle(user);
        }
    }

    private void RefreshCodex(User user)
    {
        string familyId = FamilyId(user);
        List<CharacterData> family = UnitDataManager.Instance != null && UnitDataManager.Instance.IsLoaded && familyId != null
            ? UnitDataManager.Instance.GetFamilyUnits(familyId)
            : null;
        int total = family != null ? family.Count : 0;
        int found = 0;
        RecruitManager.SyncCodex(user);

        for (int i = 0; i < codexCells.Length; i++)
        {
            Transform cell = codexCells[i];
            cell.gameObject.SetActive(i < total);
            if (i >= total) continue;

            CharacterData data = family[i];
            bool has = Owned(user, data.Unit_ID) != null;
            bool isNew = entries.Exists(e => e.State == State.New && e.Id == data.Unit_ID);
            bool known = has || user.codexIds.Contains(data.Unit_ID); // 얻은 적이 있으면 내보낸 뒤에도 도감에 남는다
            if (known) found++;

            cell.GetComponent<Image>().sprite = isNew ? frameSelected : frameNormal;
            FindIn<Transform>(cell, "Unknown").gameObject.SetActive(!known);
            FindIn<Transform>(cell, "New").gameObject.SetActive(isNew);
            SetPortrait(FindIn<RawImage>(cell, "Portrait"), data.Unit_ID, has ? Color.white : known ? Released : Silhouette);
            TMP_Text nameText = FindIn<TMP_Text>(cell, "Name");
            nameText.color = has ? Ink : Gray;
            if (known) SetName(nameText, data);
            else nameText.text = "???";
        }

        codexFamily.text = Loc.Get("bar_family", FamilyWord(familyId));
        codexCount.text = Loc.Get("bar_codex", found, total);
        codexReward.text = Loc.Get("bar_duplicate_reward", RewardName(), manager.DuplicateRewardStone);

        // 중복 → 강화석 그림 → 보상 순서로 이어 붙인다
        PlaceAfter(codexStone, codexDuplicate, 14f);
        codexReward.rectTransform.anchoredPosition = new Vector2(
            codexStone.anchoredPosition.x + codexStone.sizeDelta.x + 8f, codexReward.rectTransform.anchoredPosition.y);

        // 제목과 도감 수 사이를 잇는 선
        float left = codexFamily.rectTransform.anchoredPosition.x + codexFamily.preferredWidth + 14f;
        float right = codexCount.rectTransform.anchoredPosition.x - codexCount.preferredWidth - 14f;
        codexLine.gameObject.SetActive(right - left > 8f);
        codexLine.anchoredPosition = new Vector2(left, codexLine.anchoredPosition.y);
        codexLine.sizeDelta = new Vector2(Mathf.Max(0f, right - left), codexLine.sizeDelta.y);
    }

    private void RefreshIdle(User user)
    {
        string familyId = FamilyId(user);
        int flag = Array.IndexOf(FlagOrder, familyId) + 1;
        Sprite flagSprite = flag > 0 ? Resources.Load<Sprite>("TeamImages/team_" + flag) : null;
        flagImage.enabled = flagSprite != null;
        flagImage.sprite = flagSprite;
        contractText.text = Loc.Get("bar_contract", FamilyWord(familyId));

        for (int i = 0; i < rateTexts.Length; i++)
        {
            float rate = manager.RateOf(5 - i);
            rateTexts[i].text = rate.ToString("0.##") + "%";
            SetFill(rateFills[i], Mathf.Max(rate / 100f, .015f));
        }

        int left = RecruitManager.PityLeft(user);
        pityText.text = Loc.Get("bar_pity_left", left);
        SetFill(pityFill, (RecruitManager.PityLimit - left) / (float)RecruitManager.PityLimit);

        SetCostButton(oneButton, 1, user);
        SetCostButton(tenButton, TenCount, user);
        idleShortText.text = user.money < recruitCost
            ? Loc.Get("bar_short", Number(recruitCost - user.money))
            : user.money < recruitCost * TenCount ? Loc.Get("bar_short_ten", Number(recruitCost * TenCount - user.money)) : "";
    }

    private void RefreshResult(User user)
    {
        Entry entry = Current;
        if (entry == null) return;
        CharacterData data = entry.Result.Character;
        int tier = entry.Result.AcquiredRarity;
        Color color = StarColor(tier);

        SetPortrait(resultPortrait, data.Unit_ID, Color.white);
        foreach (Graphic light in resultLights) light.color = new Color(color.r, color.g, color.b, light.color.a);

        string band;
        if (entry.State == State.Duplicate)
        {
            band = Loc.Get("bar_band_duplicate", RewardName(), manager.DuplicateRewardStone);
            bandImage.color = new Color32(0x5A, 0x4A, 0x3A, 0xFF);
            resultNote.text = Loc.Get("bar_note_duplicate", RewardName(), manager.DuplicateRewardStone);
        }
        else if (entry.State == State.Full)
        {
            band = Loc.Get("bar_band_full");
            bandImage.color = Lose;
            resultNote.text = Loc.Get("bar_note_full");
        }
        else
        {
            band = Loc.Get("bar_band_new");
            bandImage.color = tier >= 5 ? new Color32(0x8A, 0x5A, 0x12, 0xFF) : tier == 4 ? new Color32(0x4B, 0x2A, 0x7A, 0xFF) : new Color32(0x2C, 0x4A, 0x6E, 0xFF);
            resultNote.text = Loc.Get("bar_note_new");
        }
        bandText.text = Stars(tier) + "  " + band;

        SetName(resultName, data);
        resultClass.text = Loc.Get("bar_class_line", FamilyWord(data.Family_ID), ClassName(data));
        SetStars(resultStars, tier);

        int[] stats = StatsOf(data, NewUnit(entry)); // 공격 · 방어 · 체력 · 민첩
        int[] order = { 0, 1, 3, 2 };
        Stat_Distribution dist = data.Stat_Distribution;
        float[] shares = dist != null ? new float[] { dist.ATK, dist.DEF, dist.AGI, dist.HP } : new float[4];
        for (int i = 0; i < resultStats.Length; i++)
        {
            resultStats[i].text = stats[order[i]].ToString();
            SetFill(resultFills[i], shares[i] / MaxBaseStat);
        }

        bool full = entry.State == State.Full;
        againButton.gameObject.SetActive(!full);
        resultOkButton.gameObject.SetActive(!full);
        resultHandleButton.gameObject.SetActive(full);
        SetCostButton(againButton, 1, user);
        resultShortText.text = !full && user.money < recruitCost ? Loc.Get("bar_short", Number(recruitCost - user.money)) : "";
    }

    private void RefreshTen(User user)
    {
        for (int i = 0; i < tenCards.Length; i++)
        {
            Transform card = tenCards[i];
            card.gameObject.SetActive(i < entries.Count);
            if (i >= entries.Count) continue;

            Entry entry = entries[i];
            int tier = entry.Result.AcquiredRarity;
            SetName(FindIn<TMP_Text>(card, "Name"), entry.Result.Character);
            SetPortrait(FindIn<RawImage>(card, "Portrait"), entry.Id, Color.white);
            SetStars(FindIn<TMP_Text>(card, "Stars"), tier);
            Image glow = FindIn<Image>(card, "Glow");
            Color color = StarColor(tier);
            glow.enabled = tier >= 4;
            glow.color = new Color(color.r, color.g, color.b, .4f);
            TMP_Text tag = FindIn<TMP_Text>(card, "Tag");
            tag.text = Loc.Get(entry.State == State.New ? "bar_tag_new" : entry.State == State.Duplicate ? "bar_tag_duplicate" : "bar_tag_full");
            tag.color = entry.State == State.New ? Win : entry.State == State.Duplicate ? Gray : Lose;
            FindIn<Image>(card, "View").sprite = i == selected ? viewSelected : viewNormal;
            TMP_Text viewLabel = FindIn<TMP_Text>(card, "View/Label");
            viewLabel.text = Loc.Get("bar_view_stats");
            viewLabel.color = i == selected ? Pale : Ink;
            FindIn<Transform>(card, "Selected").gameObject.SetActive(i == selected);
        }

        Entry pick = Current;
        if (pick == null) return;
        CharacterData data = pick.Result.Character;
        pickIndex.text = (selected + 1) + " / " + entries.Count;
        SetName(pickName, data);
        SetStars(pickStars, pick.Result.AcquiredRarity);
        int[] stats = StatsOf(data, NewUnit(pick));
        pickValues[0].text = ClassName(data) + " / Lv.1";
        for (int i = 0; i < stats.Length; i++) pickValues[i + 1].text = stats[i].ToString();

        bool duplicate = pick.State == State.Duplicate;
        pickStateStone.SetActive(duplicate);
        pickStateTitle.text = Loc.Get(duplicate ? "bar_state_duplicate" : pick.State == State.Full ? "bar_band_full" : "bar_state_new");
        pickStateTitle.color = pick.State == State.Full ? Lose : Ink;
        pickStateText.text = duplicate
            ? RewardName() + " x" + manager.DuplicateRewardStone
            : Loc.Get(pick.State == State.Full ? "bar_state_full_desc" : "bar_state_new_desc");
        pickStateText.margin = new Vector4(duplicate ? 44f : 0f, 0f, 0f, 0f);

        int pending = PendingCount();
        tenHandleButton.interactable = pending > 0;
        tenOkButton.interactable = pending == 0;
        SetCostButton(tenAgainButton, TenCount, user);
        tenAgainButton.interactable &= pending == 0;
        bool shortTen = pending == 0 && user.money < recruitCost * TenCount;
        tenHint.text = pending > 0 ? Loc.Get("bar_pending_hint", pending)
            : shortTen ? Loc.Get("bar_short_ten", Number(recruitCost * TenCount - user.money)) : "";
        tenHint.color = shortTen ? Warn : Pale;
    }

    private void RefreshReplace(User user)
    {
        Entry entry = Current;
        if (entry == null) return;

        replaceRoster.text = Loc.Get("bar_roster_count", user.myUnits.Count, UserManager.MaxOwnedUnits);
        for (int i = 0; i < replaceCards.Length; i++)
        {
            Transform card = replaceCards[i];
            bool has = i < user.myUnits.Count;
            card.gameObject.SetActive(has);
            if (!has) continue;

            Unit unit = user.myUnits[i];
            bool picked = unit.Id == replaceTarget;
            card.GetComponent<Image>().sprite = picked ? frameSelected : frameNormal;
            SetPortrait(FindIn<RawImage>(card, "Portrait"), unit.Id, Color.white);
            TMP_Text nameText = FindIn<TMP_Text>(card, "Name");
            SetName(nameText, CharacterOf(unit.Id), unit.UnitName);
            nameText.color = picked ? Lose : Ink;
            FindIn<TMP_Text>(card, "Level").text = "Lv." + unit.Level;
            SetStars(FindIn<TMP_Text>(card, "Stars"), unit.Tier);
        }

        CharacterData incoming = entry.Result.Character;
        Unit newUnit = NewUnit(entry);
        Unit old = string.IsNullOrEmpty(replaceTarget) ? null : Owned(user, replaceTarget);
        CharacterData oldData = old != null ? CharacterOf(old.Id) : null;

        replacePending.text = Loc.Get("bar_pending", PendingCount());
        replaceIndex.text = (selected + 1) + " / " + entries.Count;
        oldEmpty.SetActive(old == null);
        oldPortrait.gameObject.SetActive(old != null);
        if (old != null)
        {
            SetPortrait(oldPortrait, old.Id, Color.white);
            SetName(oldName, oldData, old.UnitName);
        }
        else oldName.text = Loc.Get("bar_pick");
        oldName.color = old != null ? Ink : Gray;
        SetPortrait(newPortrait, incoming.Unit_ID, Color.white);
        SetName(newName, incoming);

        int[] oldRow = old != null ? CompareRow(oldData, old) : null;
        int[] newRow = CompareRow(incoming, newUnit);
        for (int i = 0; i < newRow.Length; i++)
        {
            string prefix = i == 1 ? "★" : "";
            oldValues[i].text = oldRow != null ? prefix + oldRow[i] : "-";
            newValues[i].text = prefix + newRow[i];
            newValues[i].color = oldRow == null || newRow[i] == oldRow[i] ? Ink : newRow[i] > oldRow[i] ? Win : Lose;
        }

        replaceReward.text = RewardName() + " x" + manager.DuplicateRewardStone;
        replaceStone.anchoredPosition = new Vector2(
            replaceReward.rectTransform.anchoredPosition.x - replaceReward.preferredWidth - 8f - replaceStone.sizeDelta.x, replaceStone.anchoredPosition.y);
        replaceHint.gameObject.SetActive(old == null);
        replaceWarn.gameObject.SetActive(old != null);
        replaceWarnNote.gameObject.SetActive(old != null);
        if (old != null) replaceWarn.text = Loc.Get("bar_warn", ShortName(oldData, old.UnitName), old.Level);
        replaceButton.interactable = old != null;
        if (old != null)
            confirmLine.text = Loc.Get("bar_confirm_line", ShortName(oldData, old.UnitName), old.Level, ShortName(incoming), newUnit.Tier);
    }

    // ---------------------------------------------------------------- 값

    private static string FamilyId(User user)
    {
        return user.myUnits.Count > 0 && UnitDataManager.Instance != null && UnitDataManager.Instance.IsLoaded
            ? FamilyUtility.GetCurrentFamilyId()
            : null;
    }

    private static string FamilyWord(string familyId) => Loc.FamilyName(familyId, familyId ?? "");

    private static CharacterData CharacterOf(string unitId) =>
        UnitDataManager.Instance != null && UnitDataManager.Instance.IsLoaded ? UnitDataManager.Instance.GetCharacterData(unitId) : null;

    private static Unit Owned(User user, string unitId) => user.myUnits.Find(u => u != null && u.Id == unitId);

    private static Unit NewUnit(Entry entry)
    {
        CharacterData data = entry.Result.Character;
        return new Unit(data.Unit_ID, entry.Result.AcquiredRarity, data.Unit_Name, data.Class);
    }

    // 전투와 같은 계산식 (공격력 · 방어력 · 체력 · 민첩)
    private int[] StatsOf(CharacterData data, Unit unit)
    {
        return BattleStats.TryGet(data, unit, statTable, classTable, out BattleStats s)
            ? new[] { s.Attack, s.Defense, s.Hp, s.Agility }
            : new int[4];
    }

    private int[] CompareRow(CharacterData data, Unit unit)
    {
        int[] stats = StatsOf(data, unit);
        return new[] { unit.Level, unit.Tier, stats[0], stats[1], stats[2], stats[3] };
    }

    // 가문 데이터의 직업 번호(1 검투사 · 2 척후병 · 3 주술사 · 6 암살자 · 7 사제 · 8 군단병)는 UnitClass 순서와 달라 번호로 이름을 찾는다.
    private static string ClassName(CharacterData data) => Loc.GetOr("bar_class_" + (int)data.Class, "-");

    private string RewardName() => Loc.Get("bar_stone");

    // 화면에 가문이 이미 나오므로 이름에서는 가문 이름을 뺀다 (제피로스 카이루스 → 제피로스)
    private static string ShortName(CharacterData data, string fallback = "")
    {
        if (data == null) return fallback;
        string full = Loc.UnitName(data.Unit_ID, data.Unit_Name);
        string family = FamilyWord(data.Family_ID);
        var words = new List<string>(full.Split(' '));
        if (words.Count > 1) words.Remove(family);
        return string.Join(" ", words);
    }

    // 그래도 칸보다 길면 마지막 낱말만 (Recruit Assassin → Assassin). 자동 크기 글자는 줄여서 다 보여 준다.
    private static void SetName(TMP_Text text, CharacterData data, string fallback = "")
    {
        string value = ShortName(data, fallback);
        text.text = value;
        if (text.enableAutoSizing || value.IndexOf(' ') < 0) return;
        if (text.GetPreferredValues(value).x > text.rectTransform.rect.width)
            text.text = value.Substring(value.LastIndexOf(' ') + 1);
    }

    private static string Number(int value) => value.ToString("N0");

    private static string Stars(int tier) => new string('★', Mathf.Clamp(tier, 1, 5));

    private static Color StarColor(int tier) => tier >= 5 ? Star5 : tier == 4 ? Star4 : Star3;

    private static void SetStars(TMP_Text text, int tier)
    {
        text.text = Stars(tier);
        text.color = StarColor(tier);
    }

    private void SetCostButton(Button button, int count, User user)
    {
        bool can = user.money >= recruitCost * count;
        button.interactable = can;
        TMP_Text cost = FindIn<TMP_Text>(button.transform, "Cost/Text");
        cost.text = Number(recruitCost * count);
        cost.alpha = can ? 1f : .55f;
    }

    private static void SetFill(RectTransform fill, float value)
    {
        fill.anchorMax = new Vector2(Mathf.Clamp01(value), fill.anchorMax.y);
        fill.gameObject.SetActive(value > 0f);
    }

    private static void PlaceAfter(RectTransform target, TMP_Text text, float gap)
    {
        target.anchoredPosition = new Vector2(text.rectTransform.anchoredPosition.x + text.preferredWidth + gap, target.anchoredPosition.y);
    }

    private static T FindIn<T>(Transform root, string path) where T : Component
    {
        Transform t = root.Find(path);
        return t != null ? t.GetComponent<T>() : null;
    }

    private void SetPortrait(RawImage image, string unitId, Color color)
    {
        if (image == null) return;
        image.color = color;
        if (portraitIds.TryGetValue(image, out string shown) && shown == unitId && image.texture != null) return;

        portraitIds[image] = unitId;
        image.enabled = false;
        if (!Application.isPlaying || !isActiveAndEnabled) return;

        StartCoroutine(CharacterInfoProvider.LoadPortraitByUnitIdAsync(portraitLoader, unitId, sprite =>
        {
            // 불러오는 사이 다른 용병으로 바뀌었으면 무시한다.
            if (image == null || sprite == null || !portraitIds.TryGetValue(image, out string current) || current != unitId) return;
            image.texture = sprite.texture;
            image.enabled = true;
        }));
    }
}
