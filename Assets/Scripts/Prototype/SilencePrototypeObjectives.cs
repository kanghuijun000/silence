using System.Collections.Generic;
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
    private Camera playerCamera;

    public bool CanInteract =>
        activeInteractable != null && activeInteractable.CanInteract &&
        SilencePrototypeGameState.IsPlaying && HasLineOfSight();

    private void Awake()
    {
        playerCamera = GetComponentInChildren<Camera>();
    }

    private bool HasLineOfSight()
    {
        if (activeInteractable == null) return false;

        Vector3 origin = playerCamera != null
            ? playerCamera.transform.position
            : transform.position + Vector3.up * 1.5f;
        Vector3 target = activeInteractable.transform.position;
        Vector3 direction = target - origin;
        float distance = direction.magnitude;
        if (distance <= 0.05f) return true;

        if (!Physics.Raycast(origin, direction / distance, out RaycastHit hit,
            distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return true;

        return hit.transform == activeInteractable.transform ||
               hit.transform.IsChildOf(activeInteractable.transform);
    }

    public string ActivePrompt => CanInteract ? activeInteractable.Prompt : string.Empty;

    private void Update()
    {
        if (!SilencePrototypeGameState.IsPlaying) return;

        if (activeInteractable == null || !activeInteractable.CanInteract ||
            Vector3.Distance(transform.position, activeInteractable.transform.position) > 3.2f)
            activeInteractable = SilencePrototypeInteractable.FindNearest(transform.position, 3.2f);

        if (Input.GetKeyDown(KeyCode.F))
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

    private static readonly List<SilencePrototypeInteractable> ActiveItems =
        new List<SilencePrototypeInteractable>();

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

    private void OnEnable()
    {
        if (!ActiveItems.Contains(this))
            ActiveItems.Add(this);
    }

    private void OnDisable()
    {
        ActiveItems.Remove(this);
    }

    public static SilencePrototypeInteractable FindNearest(Vector3 position, float maxDistance)
    {
        SilencePrototypeInteractable nearest = null;
        float nearestDistance = maxDistance;

        for (int i = ActiveItems.Count - 1; i >= 0; i--)
        {
            var item = ActiveItems[i];
            if (item == null || !item.CanInteract)
            {
                ActiveItems.RemoveAt(i);
                continue;
            }

            float distance = Vector3.Distance(position, item.transform.position);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = item;
            }
        }

        return nearest;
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
            if (renderers == null || renderers.Length == 0)
                renderers = GetComponentsInChildren<Renderer>(true);
            foreach (Renderer item in renderers)
            {
                if (item != null)
                {
                    var restoredColor = new Color(0.12f, 0.72f, 0.38f, 1f);
                    var material = item.sharedMaterial;
                    material.color = restoredColor;
                    if (material.HasProperty("_EmissionColor"))
                        material.SetColor("_EmissionColor", restoredColor * 1.25f);
                }
            }
            GetComponent<BoxCollider>().enabled = false;
        }
    }
}
