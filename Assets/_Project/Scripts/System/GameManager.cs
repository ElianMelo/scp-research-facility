using System;
using System.Collections;
using UnityEngine;

public enum GameState
{
    Upgrade,
    Research,
    Pause
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public GameState currentState;
    public static Action<GameState> OnGameStateChanged;
    public GameState CurrentState => currentState;

    /// <summary>
    /// While true the research phase holds its battery: an experiment room sets it between
    /// sessions, so only time spent running an experiment uses power.
    /// </summary>
    public bool DrainPaused { get; set; }

    /// <summary>How fast a session uses power: more or less than 1 a second with what the subject feels (SubjectEmotions).</summary>
    public float DrainScale { get; set; } = 1f;

    private void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        ChangeGameState(GameState.Pause);
    }

    public void TriggerResearchPhase()
    {
        ChangeGameState(GameState.Research);
        StartCoroutine(ResearchPhaseCoroutine());
        IEnumerator ResearchPhaseCoroutine()
        {
            while(GlobalValuesManager.Instance.Battery > 0)
            {
                yield return new WaitForSeconds(1f);
                if (!DrainPaused) GlobalValuesManager.Instance.RemoveBattery(Mathf.Max(0f, DrainScale));
            }
            GlobalValuesManager.Instance.ResetBattery();
            ChangeGameState(GameState.Upgrade);
        }
    }

    public void ChangeGameState(GameState newState)
    {
        currentState = newState;
        OnGameStateChanged?.Invoke(currentState);
        TooltipManager.Hide();
    }
}
