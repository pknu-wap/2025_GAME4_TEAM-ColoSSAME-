using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StrategyBook
{
    /// <summary>상대 정보의 한 칸. 싸워 본 용병만 보이고 나머지는 미확인</summary>
    public class StrategyFoeCard : MonoBehaviour
    {
        [SerializeField] private GameObject knownRoot;
        [SerializeField] private GameObject unknownRoot;
        [SerializeField] private RawImage portrait;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text infoText;
        [SerializeField] private TMP_Text starText;

        public void Show(StrategyUnit unit)
        {
            knownRoot.SetActive(unit != null);
            unknownRoot.SetActive(unit == null);
            if (unit == null) return;
            StrategyUnit.ApplyPortrait(portrait, unit.Portrait);
            nameText.text = unit.ShortName;
            infoText.text = unit.ClassAndLevel;
            starText.text = unit.Stars;
        }
    }
}
