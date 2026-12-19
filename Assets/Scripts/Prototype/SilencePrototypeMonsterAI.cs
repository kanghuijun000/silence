using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Temporary greybox pursuit logic for validating NavMesh traversal across the atrium.
/// Replace with the authored multi-state monster controller before final release.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public sealed class SilencePrototypeMonsterAI : MonoBehaviour
{
    public static SilencePrototypeMonsterAI Instance { get; private set; }

    private NavMeshAgent agent;
    private Transform target;
    private Renderer bodyRenderer;
    private Color normalColor;
    private float nextPathUpdate;

    public Vector3 WorldPosition => transform.position;

    public void SetTarget(Transform player) => target = player;

    private void Awake()
    {
        Instance = this;
        agent = GetComponent<NavMeshAgent>();
        bodyRenderer = GetComponentInChildren<Renderer>();
        if (bodyRenderer != null) normalColor = bodyRenderer.material.color;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void SetDetected(bool detected)
    {
        if (bodyRenderer != null)
            bodyRenderer.material.color = detected ? new Color(0.1f, 0.85f, 1f) : normalColor;
    }

    private void Update()
    {
        if (target == null || !agent.isOnNavMesh) return;
        if (Time.time < nextPathUpdate) return;
        nextPathUpdate = Time.time + 0.35f;
        agent.SetDestination(target.position);
    }
}
