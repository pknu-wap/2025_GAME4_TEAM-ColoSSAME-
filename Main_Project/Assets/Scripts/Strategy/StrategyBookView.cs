using System;
using System.Collections;
using System.Collections.Generic;
using BattleK.Scripts.Data;
using BattleK.Scripts.Data.Stat;
using BattleK.Scripts.Manager;
using BattleK.Scripts.Manager.Strategy;
using BattleK.Scripts.Manager.Strategy.Runtime.PlayerStrategy;
using BattleK.Scripts.UI;
using Colosseum.Character;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StrategyBook
{
    /// <summary>
    /// 전략씬 책 화면.
    /// - 왼쪽: 보유 용병 메모지 → 누르면 그 포스트잇이 커지고 걷히며 용병 기록이 보인다. 상대 정보도 이 자리에 보인다.
    /// - 오른쪽: 3×3 배치판, 배치 저장 1~3번, 자동 배치, 전투 시작
    /// 배치는 board가 갖고 있고, 저장과 전투 시작 직전에만 기존 Slot·UIDrag에 옮겨 담는다.
    /// 그래서 전투 쪽(UnitSpawnBootstrap)은 예전과 같은 방법으로 배치를 읽는다.
    /// </summary>
    public class StrategyBookView : MonoBehaviour
    {
        private const int SaveCount = 3;
        private const int LastFormationSlot = 100;  // 지난 전투의 배치를 넣어 두는 번호
        private const float ZoomPart = .27f;        // 커지기 : 걷기 시간 비율
        private const float OpenTime = .93f, CloseTime = .7f, FlipTime = .3f;

        private static readonly Color Orange = new Color32(0x84, 0x3C, 0x0C, 0xFF);
        private static readonly Color Cream = new Color32(0xFC, 0xD5, 0xA9, 0xFF);
        private static readonly string[] ColumnKeys = { "formation_col_back", "formation_col_mid", "formation_col_front" };

        [Header("기존 전투 연결")]
        [SerializeField] private FormationManager formationManager;
        [SerializeField] private FormationPresetManager presets;
        [SerializeField] private SlotManager slotManager;
        [SerializeField] private FormationAsset gridFormation;
        [Tooltip("전투로 넘기는 용병 (보이지 않음)")]
        [SerializeField] private UIDrag[] battleUnits;
        [Tooltip("기존 전투 시작 버튼. 숨겨 두고 눌러 준다")]
        [SerializeField] private Button battleStartButton;

        [Header("위쪽 바")]
        [SerializeField] private Image crest;
        [SerializeField] private Sprite[] crestSprites;
        [Tooltip("책상 왼쪽 상자에 놓이는 가문 소품 (책 화면과 같음)")]
        [SerializeField] private Image strategyKey;
        [SerializeField] private TMP_Text houseText;
        [SerializeField] private TMP_Text roundText;

        [Header("왼쪽")]
        [SerializeField] private TMP_Text leftTitle;
        [SerializeField] private TMP_Text leftSub;
        [SerializeField] private TMP_Text leftHint;
        [SerializeField] private GameObject listRoot;
        [SerializeField] private StrategyNoteCard[] cards;
        [SerializeField] private GameObject[] emptyCards;
        [SerializeField] private StrategyRecordPanel record;
        [SerializeField] private CanvasGroup recordGroup;
        [SerializeField] private PeelNote note;
        [SerializeField] private StrategyPointer rolledNote;
        [SerializeField] private GameObject foeRoot;
        [SerializeField] private StrategyFoeCard[] foeCards;
        [SerializeField] private Button foeBackButton;

        [Header("오른쪽")]
        [SerializeField] private TMP_Text countText;
        [SerializeField] private Button[] saveTabs;
        [SerializeField] private Image[] saveTabImages;
        [SerializeField] private TMP_Text[] saveTabNumbers;
        [SerializeField] private GameObject[] saveMaps;
        [SerializeField] private Sprite tabOnSprite;
        [SerializeField] private Sprite tabOffSprite;
        [SerializeField] private Button saveButton;
        [SerializeField] private TMP_Text saveButtonText;
        [SerializeField] private Button loadButton;
        [SerializeField] private StrategyTile[] tiles;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private Button autoButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private TMP_Text resetButtonText;
        [SerializeField] private Button startButton;
        [SerializeField] private TMP_Text startButtonText;

        [Header("책갈피")]
        [SerializeField] private Button foeTab;
        [SerializeField] private Image foeTabImage;
        [SerializeField] private Image foeTabCrest;
        [SerializeField] private Sprite tabDefaultSprite;
        [SerializeField] private Sprite tabHoverSprite;
        [SerializeField] private Button exitTab;

        [Header("끌 때 따라다니는 그림")]
        [SerializeField] private RectTransform ghost;
        [SerializeField] private RawImage ghostImage;

        [Header("바뀌지 않는 글자")]
        [SerializeField] private TMP_Text[] staticLabels;
        [SerializeField] private string[] staticKeys;

        private enum Msg { None, Full, Auto, Saved, Undone, Cleared, AskOverwrite, Injured, Missing, Last, Start, AskStart, Loaded }

        private readonly FormationBoard board = new FormationBoard();
        private readonly List<StrategyUnit> units = new List<StrategyUnit>();
        private readonly List<StrategyUnit> foes = new List<StrategyUnit>();
        private readonly Dictionary<string, Sprite> portraits = new Dictionary<string, Sprite>();
        private readonly AddressableAssetLoader<Sprite> portraitLoader = new AddressableAssetLoader<Sprite>();
        private readonly string[][] saved = new string[SaveCount][];

        private Team foeTeam;
        private string[] undo;
        private int saveIndex;
        private Msg message;
        private int messageCount;
        private bool foeOpen;
        private bool starting;

        // 포스트잇: progress 0 목록 → ZoomPart 페이지 크기 → 1 다 걷힘
        private StrategyUnit opened;
        private float progress = 1f, progressFrom, progressTo, progressTime, progressDuration;
        private bool animating;

        private StrategyUnit dragged;
        private int dragPointer; // 끌고 있는 손가락. 다른 손가락은 끝날 때까지 무시한다
        private int hover = -1;

        // =============================
        // 준비
        // =============================

        private void Awake()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                int index = i;
                cards[i].GetComponent<StrategyPointer>().Fired += (phase, e) => HandlePointer(index < units.Count ? units[index] : null, -1, phase, e);
            }
            for (int i = 0; i < tiles.Length; i++)
            {
                int index = i;
                tiles[i].Pointer.Fired += (phase, e) => HandlePointer(FindUnit(board[index]), index, phase, e);
            }
            rolledNote.Fired += (phase, e) => HandlePointer(opened, -1, phase, e);

            for (int i = 0; i < saveTabs.Length; i++)
            {
                int index = i;
                saveTabs[i].onClick.AddListener(() => SelectSave(index));
            }
            saveButton.onClick.AddListener(Save);
            loadButton.onClick.AddListener(Load);
            autoButton.onClick.AddListener(AutoPlace);
            resetButton.onClick.AddListener(ResetOrUndo);
            startButton.onClick.AddListener(StartBattle);
            foeTab.onClick.AddListener(ToggleFoe);
            foeBackButton.onClick.AddListener(ToggleFoe);
            exitTab.onClick.AddListener(Exit);

            record.CloseClicked += CloseNote;
            record.StepClicked += StepNote;
            record.PlaceClicked += PlaceOpened;
        }

        private void OnEnable() => Loc.Changed += HandleLanguageChanged;

        private void OnDisable()
        {
            Loc.Changed -= HandleLanguageChanged;
            EndDrag();
        }

        private void OnDestroy() => portraitLoader.ReleaseAll();

        private void Start()
        {
            formationManager.ApplyFormationAsset(gridFormation);
            BuildUnits();
            foreach (StrategyUnit u in units) StartCoroutine(LoadPortrait(u));
            foreach (StrategyUnit u in foes) StartCoroutine(LoadPortrait(u));

            for (int i = 0; i < SaveCount; i++) saved[i] = ReadSaved(i + 1);
            string[] last = ReadSaved(LastFormationSlot);
            if (last != null)
            {
                Apply(last);
                message = board.Count > 0 ? Msg.Last : Msg.None;
            }
            Refresh();
        }

        private void HandleLanguageChanged()
        {
            BuildUnits();
            string openedId = opened?.Id;
            opened = units.Find(u => u.Id == openedId);
            Refresh();
        }

        private void BuildUnits()
        {
            units.Clear();
            foes.Clear();
            List<Unit> owned = UserManager.Instance != null ? UserManager.Instance.user?.myUnits : null;
            if (owned != null)
                foreach (Unit unit in owned)
                {
                    if (unit == null || units.Count >= cards.Length) continue;
                    StrategyUnit view = BuildUnit(unit.Id, unit.UnitName, unit.Tier, unit.Level);
                    view.Injury = Mathf.Clamp((int)unit.currentInjury, 0, 2);
                    view.Unit = unit;
                    units.Add(view);
                }

            for (int i = 0; i < battleUnits.Length; i++)
                battleUnits[i].GetComponent<CharacterID>().characterKey = i < units.Count ? units[i].Id : null;

            foeTeam = LeagueQuery.NextOpponent();
            if (foeTeam == null) return;
            foreach (SeenEnemyData seen in EnemySaveManager.Instance.GetSeenEnemiesByTeam(foeTeam.fid))
                if (foes.Count < foeCards.Length) foes.Add(BuildUnit(seen.unitId, seen.unitName, seen.Tier, seen.level));
        }

        private StrategyUnit BuildUnit(string id, string savedName, int tier, int level)
        {
            CharacterData data = CharacterInfoProvider.GetCharacterData(id);
            string fullName = Loc.UnitName(id, savedName);
            int classId = data != null ? (int)data.Class : 0;
            portraits.TryGetValue(id, out Sprite portrait);
            return new StrategyUnit
            {
                Id = id,
                Data = data,
                FullName = fullName,
                ShortName = StrategyUnit.Shorten(id, fullName),
                ClassId = classId,
                ClassName = Loc.GetOr("bar_class_" + classId, string.Empty),
                Tier = tier,
                Level = level,
                Portrait = portrait
            };
        }

        private IEnumerator LoadPortrait(StrategyUnit unit)
        {
            if (portraits.ContainsKey(unit.Id)) yield break;
            portraits[unit.Id] = null;
            yield return CharacterInfoProvider.LoadPortraitAsync(portraitLoader, unit.Data, sprite =>
            {
                portraits[unit.Id] = sprite;
                foreach (StrategyUnit u in units) if (u.Id == unit.Id) u.Portrait = sprite;
                foreach (StrategyUnit u in foes) if (u.Id == unit.Id) u.Portrait = sprite;
                Refresh();
            });
        }

        private StrategyUnit FindUnit(string id) => string.IsNullOrEmpty(id) ? null : units.Find(u => u.Id == id);

        // =============================
        // 배치
        // =============================

        private int Capacity => Mathf.Min(FormationBoard.MaxPlaced, units.Count);
        private bool CanAdd(StrategyUnit unit) => board.Contains(unit.Id) || board.Count < FormationBoard.MaxPlaced;

        private void Place(StrategyUnit unit, int cell)
        {
            switch (board.Place(unit.Id, cell))
            {
                case FormationBoard.PlaceResult.Unchanged: return;
                case FormationBoard.PlaceResult.Full:
                    message = Msg.Full;
                    return;
                case FormationBoard.PlaceResult.Placed:
                    message = unit.Injury > 0 ? Msg.Injured : Msg.None;
                    break;
                default:
                    message = Msg.None;
                    break;
            }
            undo = null;
        }

        private void RemoveFromBoard(StrategyUnit unit)
        {
            board.Remove(unit.Id);
            undo = null;
            message = Msg.None;
        }

        private void AutoPlace()
        {
            undo = board.Copy();
            board.AutoPlace(units);
            message = Msg.Auto;
            Refresh();
        }

        private void ResetOrUndo()
        {
            if (undo != null)
            {
                board.Set(undo);
                undo = null;
                message = Msg.Undone;
            }
            else
            {
                undo = board.Copy();
                board.Clear();
                message = Msg.Cleared;
            }
            Refresh();
        }

        /// <summary>저장된 배치를 놓는다. 지금 없는 용병의 칸은 비우고, 비운 수를 돌려준다.</summary>
        private int Apply(string[] keys)
        {
            var kept = new string[FormationBoard.CellCount];
            int missing = 0, count = 0;
            for (int i = 0; i < kept.Length && i < keys.Length; i++)
            {
                if (string.IsNullOrEmpty(keys[i])) continue;
                if (FindUnit(keys[i]) == null) missing++;
                else if (count < FormationBoard.MaxPlaced)
                {
                    kept[i] = keys[i];
                    count++;
                }
            }
            board.Set(kept);
            return missing;
        }

        private string[] ReadSaved(int number) => presets.TryGetSavedKeys(number, out string[] keys) ? (string[])keys.Clone() : null;

        // 배치를 기존 Slot에 옮긴다 (저장·전투가 읽는 곳)
        private void PushToSlots()
        {
            slotManager.ClearAllSlots();
            for (int i = 0; i < FormationBoard.CellCount; i++)
            {
                int index = units.FindIndex(u => u.Id == board[i]);
                if (index >= 0 && slotManager.TryGetSlot(i, out Slot slot)) battleUnits[index].TryPlaceInSlot(slot);
            }
        }

        private void SelectSave(int index)
        {
            saveIndex = index;
            message = Msg.None;
            Refresh();
        }

        private void Save()
        {
            if (saved[saveIndex] != null && !board.SameAs(saved[saveIndex]) && message != Msg.AskOverwrite)
            {
                message = Msg.AskOverwrite;
                Refresh();
                return;
            }
            PushToSlots();
            presets.SaveToSlot(saveIndex + 1);
            saved[saveIndex] = ReadSaved(saveIndex + 1);
            message = Msg.Saved;
            Refresh();
        }

        private void Load()
        {
            undo = board.Copy();
            messageCount = Apply(saved[saveIndex]);
            message = messageCount > 0 ? Msg.Missing : Msg.Loaded;
            Refresh();
        }

        private int InjuredCount
        {
            get
            {
                int n = 0;
                foreach (StrategyUnit u in units) if (u.Injury > 0 && board.Contains(u.Id)) n++;
                return n;
            }
        }

        private int EmptyCount => Capacity - board.Count;

        private void StartBattle()
        {
            if (starting || board.Count == 0) return;
            if ((InjuredCount > 0 || EmptyCount > 0) && message != Msg.AskStart)
            {
                message = Msg.AskStart;
                Refresh();
                return;
            }
            starting = true;
            message = Msg.Start;
            Refresh();
            PushToSlots();
            presets.SaveToSlot(LastFormationSlot);
            battleStartButton.onClick.Invoke();
            // 전투로 넘어가면 이 화면이 꺼진다. 켜져 있으면 시작하지 못한 것이므로 다시 누를 수 있게 한다.
            if (!isActiveAndEnabled) return;
            starting = false;
            message = Msg.None;
            Refresh();
        }

        private void Exit()
        {
            if (starting) return;
            if (SceneTransition.Instance != null) SceneTransition.Instance.Load("Book");
            else SceneManager.LoadScene("Book");
        }

        private void ToggleFoe()
        {
            foeOpen = !foeOpen;
            opened = null;
            animating = false;
            message = Msg.None;
            Refresh();
        }

        // =============================
        // 누르기·끌기
        // =============================

        private void HandlePointer(StrategyUnit unit, int cell, PointerPhase phase, PointerEventData e)
        {
            if (starting) return;
            switch (phase)
            {
                case PointerPhase.Click:
                    if (dragged != null) return;
                    Click(unit, cell);
                    break;
                case PointerPhase.Begin:
                    if (unit == null || dragged != null) return;
                    dragged = unit;
                    dragPointer = e.pointerId;
                    message = Msg.None;
                    StrategyUnit.ApplyPortrait(ghostImage, unit.Portrait);
                    ghost.gameObject.SetActive(true);
                    MoveDrag(e);
                    Refresh();
                    break;
                case PointerPhase.Move:
                    if (dragged == null || e.pointerId != dragPointer) return;
                    int before = hover;
                    MoveDrag(e);
                    if (before != hover) Refresh();
                    break;
                case PointerPhase.End:
                    if (dragged == null || e.pointerId != dragPointer) return;
                    MoveDrag(e);
                    StrategyUnit dropped = dragged;
                    int target = hover;
                    EndDrag();
                    if (target >= 0) Place(dropped, target);
                    else if (cell >= 0) RemoveFromBoard(dropped);
                    Refresh();
                    break;
            }
        }

        private void MoveDrag(PointerEventData e)
        {
            var parent = (RectTransform)ghost.parent;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, e.pressEventCamera, out Vector2 local))
                ghost.localPosition = local;

            hover = -1;
            for (int i = 0; i < tiles.Length; i++)
                if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)tiles[i].transform, e.position, e.pressEventCamera)) hover = i;
        }

        private void EndDrag()
        {
            dragged = null;
            hover = -1;
            if (ghost != null) ghost.gameObject.SetActive(false);
        }

        private void Click(StrategyUnit unit, int cell)
        {
            if (unit != null)
            {
                message = Msg.None;
                OpenNote(unit);
                return;
            }
            if (cell < 0 || opened == null) return;
            Place(opened, cell);
            Refresh();
        }

        // =============================
        // 포스트잇
        // =============================

        private void OpenNote(StrategyUnit unit)
        {
            if (opened == unit)
            {
                CloseNote();
                return;
            }
            bool wasOpen = opened != null;
            foeOpen = false;
            opened = unit;
            progress = wasOpen ? ZoomPart : 0f;
            Animate(1f, wasOpen ? FlipTime : OpenTime);
            Refresh();
        }

        private void CloseNote()
        {
            if (opened == null) return;
            Animate(0f, CloseTime * progress);
            Refresh();
        }

        private void StepNote(int direction)
        {
            if (opened == null || units.Count < 2) return;
            message = Msg.None;
            OpenNote(units[(units.IndexOf(opened) + direction + units.Count) % units.Count]);
        }

        private void PlaceOpened()
        {
            if (opened == null) return;
            if (board.Contains(opened.Id)) RemoveFromBoard(opened);
            else Place(opened, board.BestCell(opened.ClassId));
            Refresh();
        }

        private void Animate(float to, float duration)
        {
            progressFrom = progress;
            progressTo = to;
            progressTime = 0f;
            progressDuration = Mathf.Max(.01f, duration);
            animating = true;
        }

        private void Update()
        {
            if (!animating) return;
            // 그림을 찍느라 한 프레임이 길어져도 동작이 건너뛰지 않게 한다
            progressTime += Mathf.Min(Time.unscaledDeltaTime, .034f);
            float t = Mathf.Clamp01(progressTime / progressDuration);
            progress = Mathf.Lerp(progressFrom, progressTo, t);
            if (t >= 1f)
            {
                animating = false;
                if (progressTo <= 0f)
                {
                    opened = null;
                    progress = 1f;
                    Refresh();
                    return;
                }
            }
            RefreshNotePose();
        }

        private void RefreshNotePose()
        {
            bool open = opened != null;
            bool covered = open && progress >= ZoomPart;
            listRoot.SetActive(!foeOpen && !covered);
            recordGroup.gameObject.SetActive(covered);
            recordGroup.blocksRaycasts = !animating;
            note.gameObject.SetActive(open);
            rolledNote.gameObject.SetActive(open && !animating);
            if (!open) return;

            int index = units.IndexOf(opened);
            var card = (RectTransform)cards[index].transform;
            for (int i = 0; i < units.Count; i++) cards[i].gameObject.SetActive(i != index);
            var noteRect = (RectTransform)note.transform;
            Vector2 center = noteRect.InverseTransformPoint(card.TransformPoint(new Vector3(card.rect.center.x, card.rect.yMax)));
            var corner = new Vector2(center.x - card.rect.width * .5f - noteRect.rect.xMin, noteRect.rect.yMax - center.y);
            float zoom = Mathf.Clamp01(progress / ZoomPart);
            note.SetPose(corner, -Mathf.DeltaAngle(0f, card.localEulerAngles.z), 1f - (1f - zoom) * (1f - zoom), Mathf.Clamp01((progress - ZoomPart) / (1f - ZoomPart)));
        }

        // =============================
        // 갱신
        // =============================

        private void Refresh()
        {
            for (int i = 0; i < staticLabels.Length; i++) staticLabels[i].text = Loc.Get(staticKeys[i]);
            RefreshBar();
            RefreshLeft();
            RefreshBoard();
            RefreshButtons();
            RefreshMessage();
        }

        private void RefreshBar()
        {
            Team mine = LeagueQuery.PlayerTeam;
            houseText.text = mine != null ? Loc.Get("home_team", Loc.TeamName(mine)) : string.Empty;
            SetCrest(crest, mine);
            StrategyRoomKey.Display(strategyKey, mine?.fid);
            SetCrest(foeTabCrest, foeTeam);
            roundText.text = foeTeam != null
                ? Loc.Get("formation_versus", LeagueQuery.CurrentRound, Loc.Get("home_team", Loc.TeamName(foeTeam)))
                : string.Empty;
        }

        private void SetCrest(Image image, Team team)
        {
            bool has = team != null && team.id >= 1 && team.id <= crestSprites.Length;
            image.enabled = has;
            if (has) image.sprite = crestSprites[team.id - 1];
        }

        private void RefreshLeft()
        {
            foeRoot.SetActive(foeOpen);
            leftHint.gameObject.SetActive(!foeOpen);
            foeTabImage.sprite = foeOpen ? tabHoverSprite : tabDefaultSprite;

            if (foeOpen)
            {
                leftTitle.text = foeTeam != null ? Loc.Get("home_team", Loc.TeamName(foeTeam)) : Loc.Get("formation_foe_tab");
                leftSub.text = foes.Count > 0 ? Loc.Get("formation_foe_known", foes.Count, FormationBoard.MaxPlaced) : Loc.Get("formation_foe_none");
                for (int i = 0; i < foeCards.Length; i++) foeCards[i].Show(i < foes.Count ? foes[i] : null);
            }
            else
            {
                leftTitle.text = Loc.Get("formation_mercs");
                leftSub.text = Loc.Get("formation_count", units.Count, UserManager.MaxOwnedUnits);
                leftHint.text = Loc.Get(units.Count == 0 ? "formation_hint_none" : opened != null ? "formation_hint_record" : "formation_hint_list");
            }

            for (int i = 0; i < cards.Length; i++)
            {
                bool has = i < units.Count;
                cards[i].gameObject.SetActive(has);
                emptyCards[i].SetActive(!has);
                if (!has) continue;
                StrategyUnit unit = units[i];
                bool placed = board.Contains(unit.Id);
                cards[i].Show(unit, placed, listRoot.activeInHierarchy && !foeOpen && opened == null);
                cards[i].GetComponent<CanvasGroup>().alpha = dragged == unit && !placed ? .4f : 1f;
            }

            if (opened != null)
            {
                int cell = board.IndexOf(opened.Id);
                record.Show(opened, units.IndexOf(opened), units.Count, cell >= 0 ? Loc.Get(ColumnKeys[cell % 3]) : null, board.Count >= FormationBoard.MaxPlaced);
                note.gameObject.SetActive(true);
                note.Capture(opened, cell >= 0);
            }
            RefreshNotePose();
        }

        private void RefreshBoard()
        {
            StrategyUnit subject = dragged ?? opened;
            int[] good = subject != null && CanAdd(subject) ? FormationBoard.GoodCells(subject.ClassId) : null;
            for (int i = 0; i < tiles.Length; i++)
            {
                StrategyUnit unit = FindUnit(board[i]);
                bool origin = dragged != null && unit == dragged;
                bool over = dragged != null && hover == i && !origin;
                bool refused = over && unit == null && !CanAdd(dragged);
                tiles[i].Show(new StrategyTile.Look
                {
                    Unit = unit,
                    Dragged = origin,
                    GoodFit = good != null && Array.IndexOf(good, i) >= 0,
                    CanPlace = dragged == null && opened != null && CanAdd(opened),
                    HoverOk = over && !refused,
                    HoverNo = refused,
                    Picked = dragged == null && opened != null && unit == opened
                });
            }
            countText.text = Loc.Get("formation_count", board.Count, FormationBoard.MaxPlaced);
            countText.color = board.Count > 0 ? CharacterBookFormat.Ink2 : CharacterBookFormat.Lose;
        }

        private void RefreshButtons()
        {
            for (int i = 0; i < saveTabs.Length; i++)
            {
                bool on = i == saveIndex, has = saved[i] != null;
                saveTabImages[i].sprite = on ? tabOnSprite : tabOffSprite;
                saveTabImages[i].color = new Color(1f, 1f, 1f, on || has ? 1f : .6f);
                saveTabNumbers[i].color = on ? Cream : CharacterBookFormat.Ink;
                var number = saveTabNumbers[i].rectTransform;
                number.anchoredPosition = new Vector2(has ? 9f : 15.5f, number.anchoredPosition.y);
                saveMaps[i].SetActive(has);
                if (!has) continue;
                Transform dots = saveMaps[i].transform;
                for (int k = 0; k < dots.childCount; k++)
                    dots.GetChild(k).GetComponent<Image>().color = string.IsNullOrEmpty(saved[i][k]) ? new Color32(0xE2, 0xB1, 0x7A, 0xFF) : (Color32)CharacterBookFormat.Ink;
            }

            bool any = board.Count > 0;
            saveButton.interactable = any;
            saveButtonText.text = Loc.Get(message == Msg.AskOverwrite ? "formation_sure" : "formation_save");
            loadButton.interactable = saved[saveIndex] != null;
            autoButton.interactable = units.Count > 0;
            resetButton.interactable = any || undo != null;
            resetButtonText.text = Loc.Get(undo != null ? "formation_undo" : "formation_reset");
            startButton.interactable = any && !starting;
            startButtonText.text = Loc.Get(message == Msg.AskStart ? "formation_start_sure" : "formation_start");
        }

        private void Say(string key, Color color, params object[] args)
        {
            messageText.text = Loc.Get(key, args);
            messageText.color = color;
        }

        private void RefreshMessage()
        {
            Color good = CharacterBookFormat.Win, bad = CharacterBookFormat.Lose, plain = CharacterBookFormat.Ink2;
            switch (message)
            {
                case Msg.Full: Say("formation_msg_max", bad, FormationBoard.MaxPlaced); return;
                case Msg.Auto: Say("formation_msg_auto", good); return;
                case Msg.Saved: Say("formation_msg_saved", good, saveIndex + 1); return;
                case Msg.Undone: Say("formation_msg_undone", good); return;
                case Msg.Cleared: Say("formation_msg_cleared", plain); return;
                case Msg.AskOverwrite: Say("formation_msg_overwrite", bad, saveIndex + 1); return;
                case Msg.Injured: Say("formation_msg_injured", Orange); return;
                case Msg.Missing: Say("formation_msg_missing", Orange, messageCount); return;
                case Msg.Last: Say("formation_msg_last", good); return;
                case Msg.Start: Say("formation_msg_start", good); return;
                case Msg.Loaded: Say("formation_msg_loaded", good, saveIndex + 1); return;
                case Msg.AskStart:
                    var parts = new List<string>();
                    if (InjuredCount > 0) parts.Add(Loc.Get("formation_ask_injured", InjuredCount));
                    if (EmptyCount > 0) parts.Add(Loc.Get("formation_ask_empty", EmptyCount));
                    Say("formation_msg_ask_start", bad, string.Join(", ", parts));
                    return;
            }

            if (units.Count == 0) Say("formation_msg_recruit", plain);
            else if (dragged != null) SayDrag(good, bad, plain);
            else if (opened != null && board.Contains(opened.Id)) Say("formation_msg_tap_move", plain);
            else if (opened != null && CanAdd(opened)) Say("formation_msg_tap_place", plain);
            else if (foeOpen) Say("formation_msg_foe", plain);
            else if (board.Count == 0) Say("formation_msg_empty", plain);
            else if (EmptyCount > 0) Say("formation_msg_more", Orange, EmptyCount);
            else Say("formation_msg_ready", plain);
        }

        private void SayDrag(Color good, Color bad, Color plain)
        {
            bool placed = board.Contains(dragged.Id);
            if (placed) Say(hover < 0 ? "formation_drag_remove" : "formation_drag_move", hover < 0 ? bad : good);
            else if (hover < 0) Say("formation_drag_start", plain);
            else if (board[hover] != null) Say("formation_drag_swap", good);
            else if (!CanAdd(dragged)) Say("formation_drag_full", bad);
            else Say("formation_drag_place", good);
        }
    }
}
