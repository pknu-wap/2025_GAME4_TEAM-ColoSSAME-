using TMPro;
using UnityEngine;

namespace Ending
{
    /// <summary>책의 오른쪽 쪽: 용병이 쓴 글, 다른 용병이 붙인 쪽지</summary>
    public class EndingNotePage : MonoBehaviour
    {
        private const float LineGap = 16f; // 글자 밑과 줄 사이

        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private RectTransform[] bodyLines; // 공책처럼 글 아래에 긋는 줄
        [SerializeField] private TMP_Text authorText;
        [SerializeField] private RectTransform slip;
        [SerializeField] private TMP_Text replyText;
        [SerializeField] private GameObject stain;

        public void Fill(string body, string author, string reply, string replier, int order)
        {
            titleText.text = Loc.Get("ending_diary");
            bodyText.text = body;
            authorText.text = "- " + author;
            replyText.text = $"{reply}\n<size=80%><color=#B5685A>- {replier}</color></size>"; // 이름은 답글보다 작고 연하게
            slip.localEulerAngles = new Vector3(0f, 0f, order % 2 == 0 ? 3f : -2.3f);
            stain.SetActive(order % 3 == 2);
        }

        /// <summary>글 줄마다 밑에 줄을 긋고, 쓴 사람을 본문 바로 아래에 놓는다. 꺼져 있는 글자는 높이를 잴 수 없어 켜진 뒤에 부른다.</summary>
        public void Arrange()
        {
            float height = bodyText.GetPreferredValues(bodyText.text, bodyText.rectTransform.rect.width, 0f).y;
            RectTransform author = authorText.rectTransform, body = bodyText.rectTransform;
            bodyText.ForceMeshUpdate();
            for (int i = 0; i < bodyLines.Length; i++)
            {
                bool on = i < bodyText.textInfo.lineCount;
                bodyLines[i].gameObject.SetActive(on);
                if (!on) continue;
                float baseline = bodyText.textInfo.lineInfo[i].baseline - body.rect.yMax;
                bodyLines[i].anchoredPosition = new Vector2(bodyLines[i].anchoredPosition.x, body.anchoredPosition.y + baseline - LineGap);
            }
            author.anchoredPosition = new Vector2(author.anchoredPosition.x, body.anchoredPosition.y - height - 10f);
        }
    }
}
