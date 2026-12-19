using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Prototype state-driven monster: patrol, investigate sound, pursue visible player,
/// and search the last seen position. Replace greybox visuals with a rigged character later.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public sealed class SilencePrototypeMonsterAI : MonoBehaviour
{
    public enum MonsterState { Patrol, Investigate, Chase, Search }

    public static SilencePrototypeMonsterAI Instance { get; private set; }

    [SerializeField] private float sightDistance = 17f;
    [SerializeField] private float fieldOfView = 105f;
    [SerializeField] private float loseSightGrace = 2.8f;
    [SerializeField] private float searchDuration = 5f;

    private NavMeshAgent agent;
    private Transform target;
    private Renderer bodyRenderer;
    private Color normalColor;
    private bool sensorHighlight;
    private float nextPathUpdate;
    private float lastSeenAt = -100f;
    private float searchEndsAt;
    private Vector3 lastSeenPosition;
    private Vector3 investigatePosition;
    private int patrolIndex;
    private float nextPatrolAt;
    private MonsterState state = MonsterState.Patrol;

    private static readonly Vector3[] PatrolPoints =
    {
        new Vector3(-8f, 0f, -8f),
        new Vector3(8f, 4.2f, -8f),
        new Vector3(8f, 4.2f, 8f),
        new Vector3(-8f, 8.4f, 8f),
        new Vector3(-8f, 8.4f, -8f)
    };

    public Vector3 WorldPosition => transform.position;
    public MonsterState State => state;
    public float Excitement { get; private set; }

    public void SetTarget(Transform player) => target = player;

    private void Awake()
    {
        Instance = this;
        agent = GetComponent<NavMeshAgent>();
        bodyRenderer = GetComponentInChildren<Renderer>();
        if (bodyRenderer != null) normalColor = bodyRenderer.material.color;
    }

    private void OnEnable() => SilencePrototypeNoise.Emitted += OnNoiseHeard;

    private void OnDisable() => SilencePrototypeNoise.Emitted -= OnNoiseHeard;

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void SetDetected(bool detected)
    {
        sensorHighlight = detected;
        RefreshVisualState();
    }

    private void Update()
    {
        if (target == null || !agent.isOnNavMesh) return;

        bool seesPlayer = CanSeeTarget();
        if (seesPlayer)
        {
            lastSeenPosition = target.position;
            lastSeenAt = Time.time;
            state = MonsterState.Chase;
        }

        switch (state)
        {
            case MonsterState.Patrol:
                Excitement = Mathf.MoveTowards(Excitement, 0f, 5f * Time.deltaTime);
                UpdatePatrol();
                break;
            case MonsterState.Investigate:
                Excitement = Mathf.MoveTowards(Excitement, 25f, 3f * Time.deltaTime);
                MoveTo(investigatePosition);
                if (HasArrived()) BeginSearch();
                break;
            case MonsterState.Chase:
                Excitement = Mathf.MoveTowards(Excitement, 100f, 34f * Time.deltaTime);
                if (seesPlayer)
                    MoveTo(target.position);
                else
                {
                    MoveTo(lastSeenPosition);
                    if (Time.time - lastSeenAt > loseSightGrace) BeginSearch();
                }
                break;
            case MonsterState.Search:
                Excitement = Mathf.MoveTowards(Excitement, 12f, 7f * Time.deltaTime);
                if (Time.time >= searchEndsAt)
                {
                    state = MonsterState.Patrol;
                    agent.isStopped = false;
                    nextPatrolAt = Time.time + 0.5f;
                }
                break;
        }

        RefreshVisualState();
    }

    private bool CanSeeTarget()
    {
        Vector3 origin = transform.position + Vector3.up * 1.45f;
        Vector3 destination = target.position + Vector3.up * 1.1f;
        Vector3 offset = destination - origin;
        float distance = offset.magnitude;
        if (distance > sightDistance) return false;
        if (distance > 2.2f && Vector3.Angle(transform.forward, offset) > fieldOfView * 0.5f)
            return false;

        if (Physics.Raycast(origin, offset.normalized, out RaycastHit hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return hit.transform == target || hit.transform.IsChildOf(target);
        return true;
    }

    private void OnNoiseHeard(Vector3 position, float radius)
    {
        if (state == MonsterState.Chase || !agent.isOnNavMesh) return;
        if (Vector3.Distance(transform.position, position) > radius) return;

        investigatePosition = position;
        state = MonsterState.Investigate;
        agent.isStopped = false;
        Excitement = Mathf.Clamp(Excitement + 18f, 0f, 100f);
        MoveTo(investigatePosition);
    }

    private void UpdatePatrol()
    {
        if (Time.time < nextPatrolAt) return;
        if (!agent.pathPending && agent.remainingDistance <= 0.8f)
        {
            patrolIndex = (patrolIndex + 1) % PatrolPoints.Length;
            nextPatrolAt = Time.time + 1.2f;
            Vector3 point = PatrolPoints[patrolIndex];
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                MoveTo(hit.position);
        }
        else if (!agent.hasPath)
        {
            Vector3 point = PatrolPoints[patrolIndex];
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                MoveTo(hit.position);
        }
    }

    private void BeginSearch()
    {
        state = MonsterState.Search;
        searchEndsAt = Time.time + searchDuration;
        agent.isStopped = true;
    }

    private void MoveTo(Vector3 destination)
    {
        if (Time.time < nextPathUpdate) return;
        nextPathUpdate = Time.time + 0.22f;
        agent.isStopped = false;
        agent.SetDestination(destination);
    }

    private bool HasArrived()
    {
        return !agent.pathPending && agent.hasPath && agent.remainingDistance <= 1.1f;
    }

    private void RefreshVisualState()
    {
        if (bodyRenderer == null) return;
        Color stateColor = state == MonsterState.Chase
            ? new Color(0.48f, 0.055f, 0.035f)
            : state == MonsterState.Investigate
                ? new Color(0.55f, 0.28f, 0.06f)
                : normalColor;
        bodyRenderer.material.color = sensorHighlight ? new Color(0.1f, 0.85f, 1f) : stateColor;
    }
}
