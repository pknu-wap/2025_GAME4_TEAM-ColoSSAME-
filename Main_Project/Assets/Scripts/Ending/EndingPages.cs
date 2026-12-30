using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ending
{
    /// <summary>
    /// 책의 쪽 틀. 리그 기록을 채운 뒤 한 쪽씩 찍어 EndingBook에 넘긴다.
    /// 순서: 회상 장면마다 한 장 → 리그 기록 → 다음 리그 준비 (우승하지 못했으면 아직 쓰지 않은 첫 장)
    /// </summary>
    public class EndingPages : MonoBehaviour
    {
        private const int Thumbs = 3;
        private static readonly Color Paper = new Color32(245, 203, 155, 255); // 사진이 없는 자리
        private const int CloseGap = 10; // 승점 차이가 이보다 작으면 아쉽게 놓친 것으로 본다

        [SerializeField] private EndingCamera shotCamera;

        [Header("회상 쪽")]
        [SerializeField] private RectTransform pictureTemplate;
        [SerializeField] private RawImage pictureImage;
        [SerializeField] private TMP_Text pictureRound;
        [SerializeField] private TMP_Text pictureTitle;
        [SerializeField] private EndingNotePage noteTemplate;

        [Header("리그 기록 쪽")]
        [SerializeField] private RectTransform recordLeft;
        [SerializeField] private RawImage recordImage;
        [SerializeField] private TMP_Text recordChapter;
        [SerializeField] private TMP_Text recordCaption;
        [SerializeField] private RectTransform recordRight;
        [SerializeField] private TMP_Text recordTitle;
        [SerializeField] private RectTransform recordRule;
        [SerializeField] private TMP_Text[] recordNames;  // 리그 성적, 경기 보상, 리그 MVP, 리그의 순간
        [SerializeField] private TMP_Text[] recordValues; // 리그 성적, 경기 보상, 리그 MVP
        [SerializeField] private RawImage mvpFace;
        [SerializeField] private RawImage[] thumbImages;
        [SerializeField] private TMP_Text[] thumbTexts;

        [Header("다음 리그 쪽")]
        [SerializeField] private RectTransform nextLeft;
        [SerializeField] private EndingCast nextCast;
        [SerializeField] private TMP_Text nextChapter;
        [SerializeField] private TMP_Text nextCaption;
        [SerializeField] private RectTransform nextRight;
        [SerializeField] private TMP_Text nextTitle;
        [SerializeField] private TMP_Text[] nextNames;  // 함께할 용병, 모아 둔 골드, 다음 목표, 새로 채울 순간
        [SerializeField] private TMP_Text[] nextValues; // 함께할 용병, 모아 둔 골드, 다음 목표

        /// <summary>리그 기록 쪽의 작은 사진이 나온 쪽 번호</summary>
        public IReadOnlyList<int> ThumbPages => picks;
        private readonly List<int> picks = new();

        private static readonly Color Ink = new Color32(89, 42, 22, 255);
        private static readonly Color BadInk = new Color32(140, 35, 24, 255);

        /// <summary>pictures는 회상 장면마다 책에 넣을 사진</summary>
        public IEnumerator Build(EndingBook book, LeagueStory story, IReadOnlyList<Texture> pictures, Texture celebration, IReadOnlyList<Sprite> cast, EndingNotes notes,
            System.Func<string, string> nameOf, Sprite mvp)
        {
            int count = story.Moments.Count;
            var left = new Texture[count + 2];
            var right = new Texture[count + 2];

            for (int i = 0; i < count; i++)
            {
                Moment moment = story.Moments[i];
                pictureImage.texture = pictures[i];
                pictureRound.text = LeagueEnding.RoundLabel(moment.From, moment.To);
                pictureTitle.text = moment.Title.Replace(", ", "\n");
                pictureTitle.color = moment.Bad ? BadInk : Ink;
                left[i] = shotCamera.Shoot(pictureTemplate);

                var note = notes.Pick(moment, story.Fighters(moment.From, moment.To, true).ConvertAll(id => nameOf(id)));
                noteTemplate.Fill(note.body, note.author, note.reply, note.replier, i);
                right[i] = shotCamera.Shoot((RectTransform)noteTemplate.transform, noteTemplate.Arrange);
                yield return null;
            }

            FillRecord(story, pictures, celebration);
            FillMvp(story.Mvp != null ? nameOf(story.Mvp) : Loc.Get("ending_record_none"), mvp);
            left[count] = shotCamera.Shoot(recordLeft);
            right[count] = shotCamera.Shoot(recordRight);
            yield return null;

            if (story.Won)
            {
                FillNext(story, cast);
                left[count + 1] = shotCamera.Shoot(nextLeft);
                right[count + 1] = shotCamera.Shoot(nextRight);
            }
            else
            {
                // 제목과 빈 사진 틀만 남긴다
                recordImage.texture = null;
                recordImage.color = Paper;
                recordCaption.text = "";
                foreach (Transform part in recordRight) part.gameObject.SetActive(part == recordTitle.transform || part == recordRule);
                left[count + 1] = shotCamera.Shoot(recordLeft);
                right[count + 1] = shotCamera.Shoot(recordRight);
            }
            book.SetPages(left, right);
        }

        private void FillRecord(LeagueStory story, IReadOnlyList<Texture> pictures, Texture celebration)
        {
            recordImage.texture = celebration;
            recordChapter.text = Loc.Get("ending_chapter", story.Tier, LeagueManager.Instance.GetTierName(story.Tier));
            recordCaption.text = Caption(story);
            recordTitle.text = Loc.Get("ending_record");
            Set(recordNames, "ending_record_score", story.Won ? "ending_record_reward" : "ending_record_rank", "ending_record_mvp", "ending_record_moments");
            recordNames[3].text += $"  <size=70%>{Loc.Get("ending_record_open")}</size>";
            recordValues[0].text = Loc.Get("home_record_draw", story.Team.win, story.Team.draw, story.Team.lose);
            // 다시 도전하면 골드도 되돌아가므로, 우승하지 못했을 때는 보상 대신 순위를 적는다
            recordValues[1].text = story.Won ? "+" + story.Reward.ToString("N0") : Loc.Get("ending_rank_value", story.Team.rank);

            // 처음, 힘들었던 때(없으면 가운데), 가장 높이 오른 때. 우승하지 못했으면 처음 대신 우승을 놓친 날
            int count = story.Moments.Count, first = story.Won ? 0 : story.Moments.FindIndex(m => m.Kind == MomentKind.Missed);
            int bad = story.Moments.FindIndex(m => m.Kind == MomentKind.Loss), top = story.Moments.FindLastIndex(m => m.Kind == MomentKind.Top);
            foreach (int pick in new[] { first, bad, top, count - 1, count / 2, 1, 2 })
                if (pick >= 0 && pick < count && picks.Count < Thumbs && !picks.Contains(pick)) picks.Add(pick);
            picks.Sort();
            for (int i = 0; i < Thumbs; i++)
            {
                thumbImages[i].transform.parent.gameObject.SetActive(i < picks.Count);
                thumbTexts[i].gameObject.SetActive(i < picks.Count);
                if (i >= picks.Count) continue;
                thumbImages[i].texture = pictures[picks[i]];
                thumbImages[i].uvRect = new Rect(.12f, .02f, .76f, .681f); // 용병이 크게 보이게 가운데 아래쪽만 쓴다
                thumbTexts[i].text = story.Moments[picks[i]].Short;
            }
        }

        private static string Caption(LeagueStory story)
        {
            if (story.Won) return Loc.Get(story.FellAndRose ? "ending_caption_rise" : "ending_caption_steady");
            if (story.Gap <= 0) return Loc.Get("ending_caption_tie");
            return story.Gap < CloseGap ? Loc.Get("ending_caption_close", story.Gap) : Loc.Get("ending_caption_far");
        }

        private void FillMvp(string mvpName, Sprite face)
        {
            recordValues[2].text = mvpName;
            mvpFace.gameObject.SetActive(face != null);
            if (face != null) StrategyBook.StrategyUnit.ApplyPortrait(mvpFace, face);
            else recordValues[2].rectTransform.anchoredPosition += Vector2.right * mvpFace.rectTransform.rect.width; // 얼굴 자리까지 붙인다
        }

        private void FillNext(LeagueStory story, IReadOnlyList<Sprite> cast)
        {
            int tier = Mathf.Min(story.Tier + 1, 6);
            User user = UserManager.Instance != null ? UserManager.Instance.user : null;
            nextCast.Seat(cast);
            nextChapter.text = Loc.Get("ending_chapter", tier, LeagueManager.Instance.GetTierName(tier));
            nextCaption.text = Loc.Get("ending_caption_next");
            nextTitle.text = Loc.Get("ending_next");
            Set(nextNames, "ending_next_units", "ending_next_gold", "ending_next_goal", "ending_next_moments");
            nextValues[0].text = Loc.Get("ending_next_units_value", user?.myUnits?.Count ?? 0);
            nextValues[1].text = (user?.money ?? 0).ToString("N0");
            nextValues[2].text = Loc.Get("ending_next_goal_value", tier);
        }

        private static void Set(TMP_Text[] texts, params string[] keys)
        {
            for (int i = 0; i < texts.Length; i++) texts[i].text = Loc.Get(keys[i]);
        }
    }
}
