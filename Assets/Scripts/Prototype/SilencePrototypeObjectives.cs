using UnityEngine;

/// <summary>
/// Small objective chain for the playable slice: recover an access card,
/// restore power, then reach the upper exit.
/// </summary>
public static class SilencePrototypeObjectives
{
    private static string statusMessage;
    private static float statusMessageUntil;

    public static bool HasAccessCard { get; private set; }
    public static bool PowerRestored { get; private set; }
    public static bool CanEscape => HasAccessCard && PowerRestored;

    public static string CurrentObjective
    {
        get
        {
            if (!HasAccessCard) return "B2 · 출입 카드 확보";
            if (!PowerRestored) return "B1 · 전력 복구";
            return "B3 · 출구로 이동";
        }
    }

    public static string StatusMessage =>
        Time.time <= statusMessageUntil ? statusMessage : string.Empty;

    public static void Reset()
    {
        HasAccessCard = false;
        PowerRestored = false;
        statusMessage = string.Empty;
        statusMessageUntil = 0f;
    }

    public static void SetMessage(string message, float duration = 3f)
    {
        statusMessage = message;
        statusMessageUntil = Time.time + duration;
    }

    public static void CollectAccessCard()
    {
        if (HasAccessCard) return;
        HasAccessCard = true;
        SetMessage("출입 카드를 확보했습니다.");
    }

    public static bool RestorePower()
    {
        if (PowerRestored) return true;
        if (!HasAccessCard)
        {
            SetMessage("전력 제어 장치에는 출입 카드가 필요합니다.");
            return false;
        }

        PowerRestored = true;
        SetMessage("전력이 복구됐습니다. B3 출구로 이동하세요.");
        return true;
    }
}

public sealed class SilencePrototypeInteraction : MonoBehaviour
{
    private SilencePrototypeInteractable activeInteractable;

    public bool CanInteract =>
        activeInteractable != null && activeInteractable.CanInteract &&
        SilencePrototypeGameState.IsPlaying;

    public string ActivePrompt => CanInteract ? activeInteractable.Prompt : string.Empty;

    private void Update()
    {
        if (SilencePrototypeGameState.IsPlaying && Input.GetKeyDown(KeyCode.F))
            Interact();
    }

    public void SetActive(SilencePrototypeInteractable interactable)
    {
        activeInteractable = interactable;
    }

    public void ClearActive(SilencePrototypeInteractable interactable)
    {
        if (activeInteractable == interactable)
            activeInteractable = null;
    }

    public void Interact()
    {
        if (CanInteract)
            activeInteractable.Interact(this);
    }
}

[RequireComponent(typeof(BoxCollider))]
public sealed class SilencePrototypeInteractable : MonoBehaviour
{
    public enum InteractionType { AccessCard, PowerPanel }

    private InteractionType interactionType;
    private bool configured;
    private bool used;
    private Renderer[] renderers;

    public bool CanInteract => configured && !used;
    public string Prompt => interactionType == InteractionType.AccessCard
        ? "출입 카드 획득"
        : "전력 복구";

    public void Configure(InteractionType type)
    {
        interactionType = type;
        configured = true;
    }

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        var body = GetComponent<Rigidbody>();
        if (body == null) body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        renderers = GetComponentsInChildren<Renderer>(true);
    }

    private void OnTriggerEnter(Collider other)
    {
        var interaction = other.GetComponent<SilencePrototypeInteraction>();
        if (interaction != null && CanInteract)
            interaction.SetActive(this);
    }

    private void OnTriggerExit(Collider other)
    {
        var interaction = other.GetComponent<SilencePrototypeInteraction>();
        if (interaction != null)
            interaction.ClearActive(this);
    }

    public void Interact(SilencePrototypeInteraction actor)
    {
        if (!CanInteract || !SilencePrototypeGameState.IsPlaying) return;

        if (interactionType == InteractionType.AccessCard)
        {
            SilencePrototypeObjectives.CollectAccessCard();
            used = true;
            actor.ClearActive(this);
            gameObject.SetActive(false);
            return;
        }

        if (SilencePrototypeObjectives.RestorePower())
        {
            used = true;
            actor.ClearActive(this);
            foreach (Renderer item in renderers)
            {
                if (item != null)
                    item.material.color = new Color(0.12f, 0.72f, 0.38f, 1f);
            }
            GetComponent<BoxCollider>().enabled = false;
        }
    }
}
