using UnityEngine;

public static class SilencePrototypeGameState
{
    public static bool HasEscaped { get; private set; }
    public static bool HasBeenCaught { get; private set; }
    public static bool IsOver => HasEscaped || HasBeenCaught;

    public static void Reset()
    {
        HasEscaped = false;
        HasBeenCaught = false;
    }

    public static void MarkEscaped()
    {
        if (!HasBeenCaught) HasEscaped = true;
    }

    public static void MarkCaught()
    {
        if (!HasEscaped) HasBeenCaught = true;
    }
}

[RequireComponent(typeof(BoxCollider))]
public sealed class SilencePrototypeExit : MonoBehaviour
{
    public static bool HasEscaped => SilencePrototypeGameState.HasEscaped;
    public static bool HasBeenCaught => SilencePrototypeGameState.HasBeenCaught;

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<CharacterController>() != null)
            SilencePrototypeGameState.MarkEscaped();
    }
}
