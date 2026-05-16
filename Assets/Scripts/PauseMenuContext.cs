using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Contexto global para abrir o MainMenu como menu de pausa (additive)
/// e depois "Continuar" sem perder o estado da cena do jogo.
/// </summary>
public static class PauseMenuContext
{
    public static bool IsPauseMenuRequested { get; private set; }
    public static string GameSceneName { get; private set; }

    private static readonly List<GameObject> disabledEventSystems = new List<GameObject>();

    public static void Request(string gameSceneName)
    {
        IsPauseMenuRequested = true;
        GameSceneName = gameSceneName;
    }

    public static void Clear()
    {
        IsPauseMenuRequested = false;
        GameSceneName = null;
        disabledEventSystems.Clear();
    }

    public static void CaptureAndDisableActiveEventSystems()
    {
        disabledEventSystems.Clear();

#if UNITY_2023_1_OR_NEWER
        var systems = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        var systems = Object.FindObjectsOfType<EventSystem>(true);
#endif

        foreach (var es in systems)
        {
            if (es == null) continue;
            var go = es.gameObject;
            if (go == null) continue;

            if (!go.activeSelf) continue;
            disabledEventSystems.Add(go);
            go.SetActive(false);
        }
    }

    public static void RestoreEventSystems()
    {
        for (int i = 0; i < disabledEventSystems.Count; i++)
        {
            var go = disabledEventSystems[i];
            if (go != null)
                go.SetActive(true);
        }

        disabledEventSystems.Clear();
    }
}
