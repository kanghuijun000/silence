using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class SilencePrototypeExit : MonoBehaviour
{
    public static bool HasEscaped { get; private set; }

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        HasEscaped = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<CharacterController>() != null)
            HasEscaped = true;
    }
}
