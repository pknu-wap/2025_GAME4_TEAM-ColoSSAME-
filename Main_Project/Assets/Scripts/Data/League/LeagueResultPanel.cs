using UnityEngine;
using UnityEngine.SceneManagement;

public class LeagueResultPanel : MonoBehaviour
{
    [SerializeField] private GameObject root;         // leagueResultBackground
    [SerializeField] private GameObject victoryPanel; // leagueVictory
    [SerializeField] private GameObject defeatPanel;  // leagueDefeat
    [SerializeField] private Ending.LeagueEnding endingPrefab; // 우승 화면. 비워 두면 victoryPanel을 쓴다

    private Ending.LeagueEnding ending;


    public void ShowVictory()
    {
        if (endingPrefab != null)
        {
            // UI를 새로 고칠 때마다 불리므로 한 번만 연다
            if (ending != null) return;
            ending = Instantiate(endingPrefab);
            ending.Play(this);
            return;
        }

        root.SetActive(true);
        victoryPanel.SetActive(true);
        defeatPanel.SetActive(false);
    }

    public void ShowDefeat()
    {
        root.SetActive(true);
        victoryPanel.SetActive(false);
        defeatPanel.SetActive(true);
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