using System;
using UnityEngine;

/// <summary>
/// Lightweight shared sound-event bus for monster hearing.
/// Intensity scales the hearing radius; no audio asset is required for the prototype.
/// </summary>
public static class SilencePrototypeNoise
{
    public static event Action<Vector3, float> Emitted;

    public static void Emit(Vector3 position, float radius)
    {
        Emitted?.Invoke(position, Mathf.Max(0f, radius));
    }
}
