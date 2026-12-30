using System;
using UnityEngine;

/// <summary>
/// WebGL-only diagnostic bridge. It records managed lifecycle markers and Unity
/// log callbacks into a browser-readable array without changing gameplay state.
/// </summary>
public static class SilenceWebGLDiagnostics
{
    private static bool initialized;

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")]
    private static extern void SILENCE_RecordDiagnostic(string message);
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (initialized) return;
        initialized = true;
        Application.logMessageReceived += HandleLog;
        Trace("LIFECYCLE|BEFORE_SCENE_LOAD");
#endif
    }

    public static void Trace(string message)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        try
        {
            SILENCE_RecordDiagnostic(
                "TRACE|frame=" + Time.frameCount +
                "|time=" + Time.realtimeSinceStartup.ToString("F3") +
                "|" + (message ?? "<null>"));
        }
        catch (Exception)
        {
            // Diagnostics must never interrupt gameplay.
        }
#endif
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    private static void HandleLog(string condition, string stackTrace, LogType type)
    {
        try
        {
            SILENCE_RecordDiagnostic(
                "UNITY_LOG|type=" + type +
                "|frame=" + Time.frameCount +
                "|time=" + Time.realtimeSinceStartup.ToString("F3") +
                "|message=" + (condition ?? "<null>") +
                "|stack=" + (stackTrace ?? "<none>"));
        }
        catch (Exception)
        {
            // Diagnostics must never interrupt gameplay.
        }
    }
#endif
}
