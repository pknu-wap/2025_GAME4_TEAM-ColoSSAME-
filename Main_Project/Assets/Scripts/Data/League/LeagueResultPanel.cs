using UnityEngine;
using UnityEngine.SceneManagement;

public class LeagueResultPanel : MonoBehaviour
{
    [SerializeField] private GameObject root;         // leagueResultBackground
    [SerializeField] private GameObject victoryPanel; // leagueVictory
    [SerializeField] private GameObject defeatPanel;  // leagueDefeat
    [SerializeField] private Ending.LeagueEnding endingPrefab; // 리그가 끝난 화면. 비워 두면 victoryPanel, defeatPanel을 쓴다

    private Ending.LeagueEnding ending;


    public void ShowVictory()
    {
        if (OpenEnding()) return;
        root.SetActive(true);
        victoryPanel.SetActive(true);
        defeatPanel.SetActive(false);
    }

    public void ShowDefeat()
    {
        if (OpenEnding()) return;
        root.SetActive(true);
        victoryPanel.SetActive(false);
        defeatPanel.SetActive(true);
    }

    // 우승했는지는 엔딩이 저장된 순위로 정한다. UI를 새로 고칠 때마다 불리므로 한 번만 연다
    private bool OpenEnding()
    {
        if (endingPrefab == null) return false;
        if (ending != null) return true;
        ending = Instantiate(endingPrefab);
        ending.Play(this);
        return true;
    }

    public void OnClickNextLeague()
    {
        if (SceneTransition.Instance.IsBusy) return;
        LeagueManager.Instance.StartNextLeague();
        SceneTransition.Instance.Load(SceneManager.GetActiveScene().name);
    }

    public void OnClickRetry()
    {
        if (SceneTransition.Instance.IsBusy) return;
        LeagueManager.Instance.RollbackToLeagueStart();
        SceneTransition.Instance.Load(SceneManager.GetActiveScene().name);
    }
}