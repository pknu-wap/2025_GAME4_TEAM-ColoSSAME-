using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BattleK.Scripts.Data.Stat;
using BattleK.Scripts.Manager;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ending
{
    /// <summary>
    /// 리그가 끝난 화면. 같은 책을 두 결말이 함께 쓴다.
    /// 우승: 우승 축하 → 회상 → 이미 기록된 책장이 빠르게 넘어감 → 지난 리그의 쪽 → (누르면) 다음 리그 준비
    /// 그 외: 노을 진 경기장 → 책장 넘어감 → 지난 리그의 쪽 → (다시 도전을 누르면) 책장이 거꾸로 넘어가 빈 첫 장
    /// 건너뛰기를 누르면 지난 리그의 쪽으로 간다.
    /// 저장을 다시 불러왔을 때는 지난 리그의 쪽만 바로 보여 준다.
    /// </summary>
    public class LeagueEnding : MonoBehaviour
    {
        private const string SeenKey = "LeagueEndingSeen";
        private const int CastCount = 7;
        private const int FoeCount = 3;
        private const float SkipFade = .3f;
        private const float FloorCut = 72f;

        [Header("화면 전환 (초)")]
        [Tooltip("우승 화면과 회상이 어두워지는 시간")]
        [SerializeField, Min(0f)] private float fadeOutSeconds = 1.5f;
        [Tooltip("회상과 책이 밝아지는 시간")]
        [SerializeField, Min(0f)] private float fadeInSeconds = 1.5f;

        [Header("장면을 보여 주는 시간 (초)")]
        [SerializeField, Min(0f)] private float celebrationSeconds = 3.5f;
        [Tooltip("우승하지 못했을 때 경기장을 보여 주는 시간")]
        [SerializeField, Min(0f)] private float defeatSeconds = 1.6f;
        [SerializeField, Min(0f)] private float introSeconds = 1.2f;
        [SerializeField, Min(.3f)] private float memorySeconds = 1.3f;

        [Header("책장 넘김 (초)")]
        [Tooltip("쪽마다 멈춰 있는 시간. 처음은 느리게, 가운데는 빠르게, 끝은 다시 느리게")]
        [SerializeField] private float[] pageHold = { .5f, .15f, .1f, .1f, .1f, .2f };
        [Tooltip("쪽마다 넘어가는 그림 한 장의 시간 (한 번 넘길 때 3장)")]
        [SerializeField] private float[] pageFrame = { .1f, .05f, .05f, .05f, .05f, .1f };
        [Tooltip("앞 장·다음 장 버튼으로 넘길 때 그림 한 장의 시간")]
        [SerializeField] private float browseFrame = .13f;
        [Tooltip("다시 도전할 때 거꾸로 넘기는 그림 한 장의 시간")]
        [SerializeField] private float rewindFrame = .055f;
        [SerializeField, Range(0f, 1f)] private float pageVolume = .5f;

        [Header("화면")]
        [SerializeField] private CanvasGroup cover;
        [SerializeField] private GameObject celebration;
        [SerializeField] private RectTransform celebrationScene;
        [SerializeField] private EndingCast celebrationCast;
        [SerializeField] private Image celebrationCrest;
        [SerializeField] private RectTransform celebrationTitle;
        [SerializeField] private CanvasGroup celebrationTitleGroup;
        [SerializeField] private TMP_Text celebrationTeam;
        [SerializeField] private TMP_Text celebrationLeague;
        [SerializeField] private GameObject bookScreen;
        [SerializeField] private Button skipButton;
        [SerializeField] private TMP_Text skipText;

        [Header("우승하지 못했을 때의 화면")]
        [SerializeField] private RectTransform defeatScene;
        [SerializeField] private EndingCast defeatCast;
        [SerializeField] private Image defeatCrest;

        [Header("회상")]
        [SerializeField] private GameObject memoryScreen;
        [SerializeField] private CanvasGroup intro;
        [SerializeField] private TMP_Text introTitle;
        [SerializeField] private TMP_Text introText;
        [SerializeField] private RectTransform[] frames;
        [SerializeField] private CanvasGroup[] frameGroups;
        [SerializeField] private RawImage[] frameImages;
        [SerializeField] private Image[] frameShades;
        [SerializeField] private CanvasGroup caption;
        [SerializeField] private TMP_Text captionRound;
        [SerializeField] private TMP_Text captionTitle;
        [SerializeField] private CanvasGroup lineGroup;
        [SerializeField] private EndingRoundLine roundLine;
        [SerializeField] private TMP_Text lineFirst;
        [SerializeField] private TMP_Text lineLast;

        [Header("책")]
        [SerializeField] private EndingBook book;
        [SerializeField] private EndingPages pages;
        [SerializeField] private EndingPicture picture;
        [SerializeField] private EndingCamera shotCamera;
        [SerializeField] private CanvasGroup stamp;
        [SerializeField] private TMP_Text stampText;
        [SerializeField] private Button chapterButton;
        [SerializeField] private TMP_Text chapterText;
        [SerializeField] private Button startButton;
        [SerializeField] private TMP_Text startText;
        [SerializeField] private TMP_Text startTier;
        [SerializeField] private Button prevButton;
        [SerializeField] private TMP_Text prevText;
        [SerializeField] private Button nextButton;
        [SerializeField] private TMP_Text nextText;

        [Tooltip("리그 기록 쪽의 작은 사진 위에 놓인 투명 버튼")]
        [SerializeField] private Button[] thumbButtons;

        [Header("위쪽 버튼과 순위표")]
        [SerializeField] private GameObject corner;
        [SerializeField] private Button recordButton;
        [SerializeField] private TMP_Text recordText;
        [SerializeField] private Button rankButton;
        [SerializeField] private TMP_Text rankText;
        [SerializeField] private GameObject standings;
        [SerializeField] private TMP_Text standingsTitle;
        [SerializeField] private Button standingsClose;
        [SerializeField] private TMP_Text standingsCloseText;
        [SerializeField] private TMP_Text[] standingNames;
        [SerializeField] private TMP_Text[] standingRecords;

        [Header("그림")]
        [Tooltip("가문 문장. 팀 번호 순서")]
        [SerializeField] private Sprite[] crests;

        private static readonly Color Gold = new Color32(255, 190, 85, 255);
        private static readonly Color BadGold = new Color32(226, 150, 120, 255);
        private static readonly Color Ink = new Color32(89, 42, 22, 255);
        private static readonly Color MyTeamInk = new Color32(140, 35, 24, 255);

        private static readonly Color DefeatTitle = new Color32(233, 220, 203, 255);
        private static readonly Color UnfinishedInk = new Color32(107, 86, 72, 255);
        private const float UnfinishedStampSize = .86f, UnfinishedStampY = -655f; // 다시 도전 버튼이 커서 도장을 줄이고 올린다

        private readonly AddressableAssetLoader<Sprite> castLoader = new();
        private readonly AddressableAssetLoader<Sprite> momentLoader = new();
        private readonly List<Sprite> cast = new();
        private readonly List<string> castNames = new();
        private LeagueResultPanel owner;
        private LeagueStory story;
        private bool leaving;

        private int RecordPage => story.Moments.Count;
        private RectTransform Scene => story.Won ? celebrationScene : defeatScene;
        private float stampSize = 1f;

        public static string RoundLabel(int from, int to) => from == to ? Loc.Get("league_round", from) : Loc.Get("ending_rounds", from, to);

        public void Play(LeagueResultPanel resultPanel)
        {
            owner = resultPanel;
            story = new LeagueStory(LeagueQuery.Current);
            FillTexts();
            if (!story.Won) DressDefeat();
            HideAll();
            cover.alpha = 1f;

            skipButton.onClick.AddListener(Skip);
            prevButton.onClick.AddListener(() => Browse(-1));
            nextButton.onClick.AddListener(() => Browse(1));
            chapterButton.onClick.AddListener(() => Browse(1));
            startButton.onClick.AddListener(story.Won ? () => Leave(() => owner.OnClickNextLeague()) : Retry);
            rankButton.onClick.AddListener(() => standings.SetActive(true));
            recordButton.onClick.AddListener(() => BrowseTo(RecordPage));
            for (int i = 0; i < thumbButtons.Length; i++)
            {
                int index = i;
                thumbButtons[i].onClick.AddListener(() => BrowseTo(pages.ThumbPages[index]));
            }
            standingsClose.onClick.AddListener(() => standings.SetActive(false));

            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return Prepare();
            while (SceneTransition.Instance != null && SceneTransition.Instance.IsBusy) yield return null;

            if (PlayerPrefs.GetString(SeenKey) == story.Signature)
            {
                yield return OpenRecord(true, false);
                yield break;
            }
            skipButton.gameObject.SetActive(true);
            yield return Celebrate();
            // 여러 번 질 수 있으므로 우승했을 때만 길게 회상한다
            if (story.Won) yield return Remember();
            yield return FlipPages();
        }

        // ---------- 준비: 용병 그림을 불러와 장면과 쪽을 미리 만든다 ----------
        private IEnumerator Prepare()
        {
            List<Unit> units = (UserManager.Instance != null ? UserManager.Instance.user?.myUnits : null) ?? new List<Unit>();
            foreach (Unit unit in units.OrderByDescending(u => u.Tier).ThenByDescending(u => u.Level))
            {
                castNames.Add(ShortName(unit.Id, unit.UnitName));
                if (cast.Count < CastCount) yield return LoadUnit(castLoader, unit.Id, cast);
            }

            Sprite crest = Crest(story.Team);
            (story.Won ? celebrationCrest : defeatCrest).sprite = crest;
            (story.Won ? celebrationCast : defeatCast).Seat(cast);

            List<RenderTexture> memories = new(), pictures = new(); // 회상에 쓰는 넓은 그림, 책에 넣는 사진
            foreach (Moment moment in story.Moments)
            {
                List<EndingPicture.Actor> allies = new(), foes = new();
                foreach (string id in story.Fighters(moment.From, moment.To, true))
                    yield return LoadActor(id, story.Fell(moment.From, moment.To, true, id), allies);
                if (allies.Count == 0) allies = cast.ConvertAll(sprite => new EndingPicture.Actor(sprite));
                yield return LoadFoes(moment, foes);
                // 크게 나오는 자리에는 서 있는 용병을 먼저 세운다 (같으면 활약이 큰 순서)
                allies = allies.OrderBy(a => a.Fell == true).ToList();
                foes = foes.OrderBy(a => a.Fell == true).ToList();
                Sprite flag = moment.Kind == MomentKind.Missed ? Crest(story.Champion) : crest;
                if (story.Won)
                {
                    picture.Compose(moment.Kind, allies, foes, flag, false);
                    memories.Add(shotCamera.Shoot(picture.Root));
                }
                picture.Compose(moment.Kind, allies, foes, flag, true);
                pictures.Add(shotCamera.Shoot(picture.Root, null, EndingPicture.BookArea));
                yield return null;
            }
            momentLoader.ReleaseAll();

            for (int i = 0; i < frames.Length; i++)
            {
                frames[i].gameObject.SetActive(i < memories.Count);
                if (i < memories.Count) frameImages[i].texture = memories[i];
            }
            roundLine.SetRounds(story.Rounds, story.Moments.Select(Middle));

            Texture shot = shotCamera.Shoot(Scene);
            var mvp = new List<Sprite>();
            if (story.Mvp != null) yield return LoadUnit(castLoader, story.Mvp, mvp);
            yield return pages.Build(book, story, pictures, shot, cast, new EndingNotes(story.Signature, castNames),
                id => ShortName(id, CharacterInfoProvider.GetCharacterData(id)?.Unit_Name ?? id), mvp.FirstOrDefault());
            pictures.ForEach(shotCamera.Release); // 쪽 그림에 이미 들어갔다
        }

        private Sprite Crest(Team team) => crests[Mathf.Clamp(team.id - 1, 0, crests.Length - 1)];

        private IEnumerator LoadFoes(Moment moment, List<EndingPicture.Actor> foes)
        {
            if (moment.Kind == MomentKind.Missed)
            {
                foreach (string id in Strongest(story.Champion).Take(FoeCount).ToList()) yield return LoadActor(id, false, foes);
                yield break;
            }
            // 연속 기록은 라운드마다 한 명씩, 한 경기는 그 가문에서 세 명
            var ids = new HashSet<string>();
            int take = moment.From == moment.To ? FoeCount : 1;
            for (int r = moment.From; r <= moment.To; r++)
            {
                List<string> fought = story.Fighters(r, r, false);
                foreach (string id in (fought.Count > 0 ? fought : Strongest(story.Foe(r))).Where(id => !ids.Contains(id)).Take(take).ToList())
                {
                    if (ids.Count >= FoeCount) yield break;
                    ids.Add(id);
                    // 출전 기록이 없으면 이긴 경기의 상대는 쓰러진 것으로 본다
                    yield return LoadActor(id, fought.Count > 0 ? story.Fell(r, r, false, id) : moment.Won, foes);
                }
            }
        }

        // 출전 기록이 없을 때 쓰는, 그 가문에서 강한 순서
        private static IEnumerable<string> Strongest(Team team)
        {
            List<Unit> units = team != null ? EnemySaveManager.Instance.GetTeam(team.id)?.units : null;
            return units == null ? Enumerable.Empty<string>() : units.OrderByDescending(u => u.Tier).ThenByDescending(u => u.Level).Select(u => u.Id);
        }

        private IEnumerator LoadActor(string id, bool fell, List<EndingPicture.Actor> into)
        {
            yield return CharacterInfoProvider.LoadPortraitByUnitIdAsync(momentLoader, id, sprite => into.Add(new EndingPicture.Actor(sprite, fell)));
        }

        private static IEnumerator LoadUnit(AddressableAssetLoader<Sprite> loader, string id, List<Sprite> into)
        {
            yield return CharacterInfoProvider.LoadPortraitByUnitIdAsync(loader, id, into.Add);
        }

        // 신병은 가문 이름(앞)을, 나머지는 성(뒤)을 뺀 짧은 이름
        private static string ShortName(string id, string savedName)
        {
            string[] words = Loc.UnitName(id, savedName).Split(' ');
            if (words.Length < 2) return words[0];
            if (!id.Contains("_Recruit_")) return string.Join(" ", words, 0, words.Length - 1);
            int skip = words.Length > 2 && words[1] == "Recruit" ? 2 : 1;
            return string.Join(" ", words, skip, words.Length - skip);
        }

        private void FillTexts()
        {
            string team = Loc.TeamName(story.Team), tier = LeagueManager.Instance.GetTierName(story.Tier);
            int nextTier = Mathf.Min(story.Tier + 1, 6);
            celebrationTeam.text = Loc.Get("ending_house", team);
            celebrationLeague.text = Loc.Get("ending_title", story.Tier, tier);
            introTitle.text = Loc.Get("ending_intro");
            introText.text = Loc.Get("ending_intro_sub", team, story.Rounds);
            lineFirst.text = "1";
            lineLast.text = Loc.Get("league_round", story.Rounds);
            skipText.text = Loc.Get("ending_skip");
            stampText.text = Loc.Get("ending_stamp");
            chapterText.text = Loc.Get("ending_to_next");
            startText.text = Loc.Get("ending_start");
            startTier.text = Loc.Get("ending_league", nextTier, LeagueManager.Instance.GetTierName(nextTier));
            prevText.text = Loc.Get("ending_prev");
            nextText.text = Loc.Get("ending_next_page");
            recordText.text = Loc.Get("ending_record");
            rankText.text = Loc.Get("ending_standings");
            standingsTitle.text = Loc.Get("ending_standings");
            standingsCloseText.text = Loc.Get("ending_close");

            List<Team> teams = LeagueQuery.Standings();
            for (int i = 0; i < standingNames.Length; i++)
            {
                bool on = i < teams.Count;
                standingNames[i].text = on ? $"{Loc.Get("ending_rank_value", teams[i].rank)} {Loc.TeamName(teams[i])}" : "";
                standingRecords[i].text = on ? Loc.Get("home_record_draw", teams[i].win, teams[i].draw, teams[i].lose) : "";
                standingNames[i].color = standingRecords[i].color = on && teams[i].id == story.Team.id ? MyTeamInk : Ink;
            }
        }

        // 우승용 글과 도장을 우승하지 못했을 때의 모습으로 바꾼다
        private void DressDefeat()
        {
            celebrationLeague.text = Loc.Get("ending_title_lost", story.Tier, LeagueManager.Instance.GetTierName(story.Tier), story.Team.rank);
            celebrationLeague.color = DefeatTitle;
            startText.text = Loc.Get("ending_retry");
            startTier.text = Loc.Get("ending_retry_sub");
            stampText.text = Loc.Get("ending_stamp_lost");
            foreach (Graphic part in stamp.GetComponentsInChildren<Graphic>(true)) part.color = UnfinishedInk;
            var place = (RectTransform)stamp.transform;
            place.anchoredPosition = new Vector2(place.anchoredPosition.x, UnfinishedStampY);
            stampSize = UnfinishedStampSize;
        }

        private void HideAll()
        {
            foreach (GameObject part in new[] { celebration, memoryScreen, bookScreen, corner, standings, stamp.gameObject, skipButton.gameObject,
                chapterButton.gameObject, startButton.gameObject, prevButton.gameObject, nextButton.gameObject })
                part.SetActive(false);
            foreach (Button thumb in thumbButtons) thumb.gameObject.SetActive(false);
        }

        // ---------- 장면 ----------
        private IEnumerator Celebrate()
        {
            celebration.SetActive(true);
            celebrationScene.gameObject.SetActive(story.Won);
            defeatScene.gameObject.SetActive(!story.Won);
            FillScreen(Scene);
            celebrationTitleGroup.alpha = 0f;
            StartCoroutine(Fade(0f, story.Won ? .35f : fadeInSeconds));
            yield return EndingBook.Wait(story.Won ? .4f : 1f);
            if (!story.Won) yield return Animate(.7f, t => celebrationTitleGroup.alpha = t);
            else yield return Animate(.35f, t =>
            {
                celebrationTitleGroup.alpha = Mathf.Clamp01(t * 1.8f);
                celebrationTitle.localScale = Vector3.one * (1f + 2.7f * Mathf.Pow(t - 1f, 3f) + 1.7f * (t - 1f) * (t - 1f));
            });
            yield return EndingBook.Wait(story.Won ? celebrationSeconds : defeatSeconds);
            yield return Fade(1f, fadeOutSeconds);
            celebration.SetActive(false);
        }

        private IEnumerator Remember()
        {
            memoryScreen.SetActive(true);
            foreach (CanvasGroup frame in frameGroups) frame.alpha = 0f;
            intro.alpha = 1f;
            caption.alpha = lineGroup.alpha = 0f;
            yield return Fade(0f, fadeInSeconds);
            yield return EndingBook.Wait(introSeconds);

            int count = story.Moments.Count;
            float fadeAt = count * memorySeconds - .2f;
            bool closing = false;
            for (float time = 0f; time < fadeAt + fadeOutSeconds; time += Step())
            {
                float u = time / memorySeconds;
                int turn = Mathf.Min((int)u, count - 1);
                // 장면마다 앞의 40% 동안 돌고, 나머지 시간은 멈춰 보여 준다
                float place = turn - 1 + EaseInOut(Mathf.Clamp01((u - turn) / .4f));
                float appear = Mathf.Clamp01(time / .35f);
                intro.alpha = 1f - appear;
                ShowLantern(place, appear);
                if (!closing && time >= fadeAt)
                {
                    closing = true;
                    StartCoroutine(Fade(1f, fadeOutSeconds));
                }
                yield return null;
            }
            yield return Fade(1f, 0f);
            memoryScreen.SetActive(false);
        }

        // 주마등처럼 원을 그리며 도는 장면. place는 지금 가운데에 있는 장면의 번호
        private void ShowLantern(float place, float appear)
        {
            int count = story.Moments.Count;
            for (int i = 0; i < count; i++)
            {
                float angle = (i - place) * 1.02f, near = Mathf.Cos(angle);
                bool visible = Mathf.Abs(angle) < 2f && near > -.1f;
                frameGroups[i].alpha = visible ? Mathf.Clamp01(.12f + near) * appear : 0f;
                if (!visible) continue;
                float size = .62f + .38f * Mathf.Max(0f, near);
                frames[i].anchoredPosition = new Vector2(Mathf.Sin(angle) * 860f, frames[i].anchoredPosition.y);
                frames[i].localScale = new Vector3(size * Mathf.Max(.18f, .25f + .75f * near), size, 1f);
                frameShades[i].color = new Color(.07f, .03f, .016f, .75f * (1f - Mathf.Pow(Mathf.Max(0f, near), 3f)));
            }
            int middle = Mathf.Clamp(Mathf.RoundToInt(place), 0, count - 1);
            frames[middle].SetAsLastSibling();

            Moment moment = story.Moments[middle];
            captionRound.text = RoundLabel(moment.From, moment.To);
            captionTitle.text = moment.Title;
            captionTitle.color = moment.Bad ? BadGold : Gold;
            caption.alpha = Mathf.Clamp01(1f - Mathf.Abs(place - middle) * 3.2f) * appear;

            int low = Mathf.Clamp(Mathf.FloorToInt(place), 0, count - 1), high = Mathf.Min(low + 1, count - 1);
            roundLine.SetNow(Mathf.Lerp(Middle(story.Moments[low]), Middle(story.Moments[high]), place - low));
            lineGroup.alpha = appear;
        }

        private static float Middle(Moment moment) => (moment.From + moment.To) / 2f;

        private IEnumerator FlipPages()
        {
            bookScreen.SetActive(true);
            book.Show(0);
            yield return Fade(0f, fadeInSeconds);
            for (int i = 0; i < RecordPage; i++)
            {
                yield return EndingBook.Wait(At(pageHold, i));
                // 빠르게 넘길 때 소리가 겹치지 않게 한 장 걸러 낸다
                yield return book.Turn(1, At(pageFrame, i), i % 2 == 0 ? pageVolume : 0f);
            }
            yield return OpenRecord(false, true);
        }

        private static float At(float[] values, int i) => values.Length == 0 ? .1f : values[Mathf.Min(i, values.Length - 1)];

        // 지난 리그의 쪽. 처음 볼 때는 건너뛰었어도 도장을 찍는다
        private IEnumerator OpenRecord(bool fade, bool first)
        {
            PlayerPrefs.SetString(SeenKey, story.Signature);
            PlayerPrefs.Save();
            skipButton.gameObject.SetActive(false);
            celebration.SetActive(false);
            memoryScreen.SetActive(false);
            bookScreen.SetActive(true);
            book.Show(RecordPage);
            if (!first) ShowControls();
            if (fade) yield return Fade(0f, .35f);
            if (first)
            {
                yield return EndingBook.Wait(.35f);
                stamp.gameObject.SetActive(true);
                yield return Animate(.18f, t =>
                {
                    stamp.alpha = .9f * t;
                    stamp.transform.localScale = Vector3.one * (stampSize * Mathf.Lerp(2.4f, 1f, t * t));
                });
                yield return EndingBook.Wait(.3f);
                ShowControls();
            }
        }

        // 화면 비율이 16:9가 아니면 장면을 키워 빈 곳이 없게 한다. 잘리는 곳은 하늘 쪽이지만, 문장이 제목에 닿지 않게 발밑의 바닥도 조금 자른다
        private static void FillScreen(RectTransform scene)
        {
            Rect screen = ((RectTransform)scene.parent).rect;
            float scale = Mathf.Max(screen.width / scene.rect.width, screen.height / scene.rect.height);
            float cut = scene.rect.height * scale - screen.height;
            scene.localScale = Vector3.one * scale;
            scene.anchoredPosition = Vector2.down * Mathf.Min(cut, FloorCut * scale);
        }

        private void Skip()
        {
            skipButton.gameObject.SetActive(false);
            StopAllCoroutines();
            StartCoroutine(SkipToRecord());
        }

        private IEnumerator SkipToRecord()
        {
            yield return Fade(1f, SkipFade);
            yield return OpenRecord(true, true);
        }

        private void Browse(int dir) => BrowseTo(book.Page + dir);

        private void BrowseTo(int page)
        {
            if (book.Turning || leaving || page == book.Page) return;
            HideControls();
            StartCoroutine(BrowseTurns(page));
        }

        // 한 장이면 천천히, 여러 장이면 빠르게 넘긴다
        private IEnumerator BrowseTurns(int page)
        {
            int dir = page > book.Page ? 1 : -1;
            float frame = Mathf.Abs(page - book.Page) > 1 ? rewindFrame : browseFrame;
            while (book.Page != page) yield return book.Turn(dir, frame, (page - book.Page) % 2 != 0 ? pageVolume : 0f);
            ShowControls();
        }

        private void HideControls()
        {
            foreach (Component part in new Component[] { stamp, chapterButton, startButton, prevButton, nextButton, recordButton }) part.gameObject.SetActive(false);
            foreach (Button thumb in thumbButtons) thumb.gameObject.SetActive(false);
        }

        private void ShowControls()
        {
            bool record = book.Page == RecordPage;
            corner.SetActive(true);
            recordButton.gameObject.SetActive(book.Page < RecordPage);
            for (int i = 0; i < thumbButtons.Length; i++) thumbButtons[i].gameObject.SetActive(record && i < pages.ThumbPages.Count);
            stamp.gameObject.SetActive(record);
            stamp.alpha = .9f;
            stamp.transform.localScale = Vector3.one * stampSize;
            chapterButton.gameObject.SetActive(record && story.Won);
            startButton.gameObject.SetActive(story.Won ? book.Page == RecordPage + 1 : record);
            prevButton.gameObject.SetActive(book.Page > 0);
            nextButton.gameObject.SetActive(book.Page < RecordPage);
        }

        private bool CanLeave => !leaving && !book.Turning && (SceneTransition.Instance == null || !SceneTransition.Instance.IsBusy);

        // 리그가 처음으로 되돌아가는 것에 맞춰 책장도 거꾸로 넘어가 빈 첫 장에서 멈춘다
        private void Retry()
        {
            if (!CanLeave) return;
            leaving = true;
            HideControls();
            corner.SetActive(false);
            StartCoroutine(Rewind());
        }

        private IEnumerator Rewind()
        {
            book.Replace(0, RecordPage + 1);
            while (book.Page > 0) yield return book.Turn(-1, rewindFrame, book.Page % 2 == 0 ? pageVolume : 0f);
            yield return EndingBook.Wait(.8f);
            yield return FadeAndLeave(owner.OnClickRetry);
        }

        private void Leave(System.Action then)
        {
            if (!CanLeave) return;
            leaving = true;
            StartCoroutine(FadeAndLeave(then));
        }

        private IEnumerator FadeAndLeave(System.Action then)
        {
            yield return Fade(1f, .35f);
            then();
        }

        // ---------- 공통 ----------
        private IEnumerator Fade(float to, float seconds)
        {
            float from = cover.alpha;
            cover.blocksRaycasts = leaving;
            yield return Animate(seconds, t => cover.alpha = Mathf.Lerp(from, to, t));
        }

        private static IEnumerator Animate(float seconds, System.Action<float> apply)
        {
            for (float t = 0f; t < seconds; t += Step())
            {
                apply(t / seconds);
                yield return null;
            }
            apply(1f);
        }

        // 화면이 잠깐 멈춰도 장면을 건너뛰지 않게 한다
        private static float Step() => Mathf.Min(Time.unscaledDeltaTime, .05f);

        private static float EaseInOut(float k) => k < .5f ? 4f * k * k * k : 1f - Mathf.Pow(-2f * k + 2f, 3f) / 2f;

        private void OnDestroy()
        {
            castLoader.ReleaseAll();
            momentLoader.ReleaseAll();
        }
    }
}
