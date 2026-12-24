using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// State-driven prototype monster: patrol, investigate sound, pursue visible player,
/// and search around the last seen position. Navigation recovery is intentionally
/// conservative so a temporary bad path does not leave the monster permanently stuck.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public sealed class SilencePrototypeMonsterAI : MonoBehaviour
{
    public enum MonsterState { Patrol, Investigate, Chase, Search }

    public static SilencePrototypeMonsterAI Instance { get; private set; }

    [SerializeField] private float sightDistance = 17f;
    [SerializeField] private float fieldOfView = 105f;
    [SerializeField] private float loseSightGrace = 2.8f;
    [SerializeField] private float searchDuration = 12f;
    [SerializeField] private float stuckRecoveryDelay = 2.5f;
    [SerializeField] private float minimumProgressDistance = 0.2f;

    private NavMeshAgent agent;
    private Transform target;
    private Renderer bodyRenderer;
    private Material bodyMaterial;
    private Animator bodyAnimator;
    private int animatorSpeedHash;
    private bool hasAnimatorSpeed;
    private int animatorChaseHash;
    private bool hasAnimatorChase;
    private Color normalColor;
    private bool sensorHighlight;
    private float nextPathUpdate;
    private float lastSeenAt = -100f;
    private float lastNoiseEventAt = -1000f;
    private float arousalDecayStart;
    private float nextLocationPing;
    private float nextMonsterFootstepAt;
    private float lastHeardAt = -1000f;
    private Vector3 lastHeardPosition;
    private float searchEndsAt;
    private float investigateEndsAt;
    private float nextSearchMoveAt;
    private float lastProgressAt;
    private Vector3 lastProgressPosition;
    private Vector3 lastRequestedDestination;
    private bool hasRequestedDestination;
    private Vector3 lastSeenPosition;
    private Vector3 investigatePosition;
    private int patrolIndex = -1;
    private int searchPointIndex;
    private float nextPatrolAt;
    private MonsterState state = MonsterState.Patrol;
    private MonsterState lastAudioState = MonsterState.Patrol;

    private static readonly Vector3[] PatrolPoints =
    {
        // The previous south-west patrol point sat inside the 1F stairwell
        // opening. Keep the route on the solid west ward floor instead.
        new Vector3(-10.5f, 4.2f, 0f),
        // Keep the B1 patrol point well inside the east wing, away from the
        // south landing seam where agent-radius erosion can remove the edge.
        new Vector3(8.5f, 8.4f, 0f),
        new Vector3(9f, 12.6f, 8f),
        // Keep the B3 patrol point clear of the electrical cabinet at (-8.5, 8.2).
        new Vector3(-8.5f, 16.8f, 0f),
        // Keep the 2F route outside the lower ramp's overhead clearance zone.
        new Vector3(-8.5f, 0f, 0f)
    };

    private static readonly Vector3[] SearchOffsets =
    {
        new Vector3(2.2f, 0f, 0f),
        new Vector3(0f, 0f, 2.2f),
        new Vector3(-2.2f, 0f, 0f),
        new Vector3(0f, 0f, -2.2f)
    };

    private static readonly Vector3[] ReachabilityOffsets =
    {
        Vector3.zero,
        new Vector3(1.5f, 0f, 0f),
        new Vector3(-1.5f, 0f, 0f),
        new Vector3(0f, 0f, 1.5f),
        new Vector3(0f, 0f, -1.5f),
        new Vector3(3f, 0f, 0f),
        new Vector3(-3f, 0f, 0f),
        new Vector3(0f, 0f, 3f),
        new Vector3(0f, 0f, -3f)
    };

    public Vector3 WorldPosition => transform.position;
    public MonsterState State => state;
    public float Excitement { get; private set; }

    public void SetTarget(Transform player) => target = player;

    public void ValidatePatrolRoutes()
    {
        // Awake is deferred for ordinary MonoBehaviours in Edit Mode, so
        // resolve the component here as well as in the runtime initialization.
        if (agent == null)
            agent = GetComponent<NavMeshAgent>();
        if (agent == null || !agent.enabled)
            throw new System.InvalidOperationException("Monster patrol validation has no enabled NavMeshAgent.");

        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit spawn,
            1.5f, agent.areaMask))
            throw new System.InvalidOperationException("Monster spawn is not on a walkable NavMesh floor.");

        for (int i = 0; i < PatrolPoints.Length; i++)
        {
            if (!NavMesh.SamplePosition(PatrolPoints[i], out NavMeshHit patrolPosition,
                0.5f, agent.areaMask))
                throw new System.InvalidOperationException(
                    "Monster patrol point " + (i + 1) + " is not on its intended walkable floor: " +
                    PatrolPoints[i] + ".");

            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(spawn.position, patrolPosition.position,
                agent.areaMask, path) || path.status != NavMeshPathStatus.PathComplete)
                throw new System.InvalidOperationException(
                    "Monster patrol point " + (i + 1) + " is not reachable from its spawn.");
        }

        Debug.Log("[SILENCE MONSTER TEST] All five patrol points are on walkable floors and reachable from spawn.");
    }

    private void Awake()
    {
        Instance = this;
        agent = GetComponent<NavMeshAgent>();
        bodyRenderer = GetComponentInChildren<Renderer>();
        bodyAnimator = GetComponentInChildren<Animator>();
        if (bodyRenderer != null && bodyRenderer.sharedMaterial != null)
        {
            bodyMaterial = new Material(bodyRenderer.sharedMaterial);
            bodyRenderer.sharedMaterial = bodyMaterial;
            normalColor = bodyMaterial.color;
        }
        CacheAnimatorParameters();
        lastProgressPosition = transform.position;
        lastProgressAt = Time.time;
        nextLocationPing = Time.time + Random.Range(20f, 40f);
    }

    private void OnEnable() => SilencePrototypeNoise.Emitted += OnNoiseHeard;

    private void OnDisable() => SilencePrototypeNoise.Emitted -= OnNoiseHeard;

    private void OnDestroy()
    {
        if (bodyMaterial != null) Destroy(bodyMaterial);
        if (Instance == this) Instance = null;
    }

    public void SetDetected(bool detected)
    {
        sensorHighlight = detected;
        RefreshVisualState();
    }

    private void Update()
    {
        if (!SilencePrototypeGameState.IsPlaying || target == null || !agent.isOnNavMesh) return;

        if (Time.time >= nextLocationPing)
        {
            if (state != MonsterState.Chase)
            {
                investigatePosition = target.position;
                investigateEndsAt = Time.time + 15f;
                state = MonsterState.Investigate;
                hasRequestedDestination = false;
                nextPathUpdate = 0f;
            }
            nextLocationPing = Time.time + Random.Range(20f, 40f);
        }

        bool seesPlayer = CanSeeTarget();
        if (seesPlayer)
        {
            lastSeenPosition = target.position;
            lastSeenAt = Time.time;
            state = MonsterState.Chase;
        }

        if (Time.time >= arousalDecayStart)
            Excitement = Mathf.MoveTowards(Excitement, 0f, 4.5f * Time.deltaTime);
        agent.speed = Mathf.Lerp(2.35f, 4.8f, Excitement / 100f);

        switch (state)
        {
            case MonsterState.Patrol:
                UpdatePatrol();
                break;
            case MonsterState.Investigate:
                MoveTo(investigatePosition);
                if (HasArrived() || Time.time >= investigateEndsAt) BeginSearch();
                break;
            case MonsterState.Chase:
                if (seesPlayer)
                    MoveTo(target.position);
                else
                {
                    // If the player made an audible sound after breaking line
                    // of sight, investigate that newer clue instead of walking
                    // back to an outdated visual position.
                    bool hasNewerNoiseClue = lastHeardAt > lastSeenAt &&
                                              Time.time - lastHeardAt < 8f;
                    Vector3 chaseClue = hasNewerNoiseClue ? lastHeardPosition : lastSeenPosition;
                    float lastClueAt = hasNewerNoiseClue ? lastHeardAt : lastSeenAt;
                    MoveTo(chaseClue);

                    if (Time.time - lastClueAt > loseSightGrace && HasArrived())
                    {
                        lastSeenPosition = chaseClue;
                        BeginSearch();
                    }
                    else if (Time.time - lastClueAt > loseSightGrace + 2.5f)
                    {
                        lastSeenPosition = chaseClue;
                        BeginSearch();
                    }
                }
                break;
            case MonsterState.Search:
                UpdateSearch();
                break;
        }

        if (state != lastAudioState)
        {
            if (state == MonsterState.Chase) SilencePrototypeAudio.PlayMonsterCue();
            lastAudioState = state;
        }

        RecoverIfStuck();
        if (Mathf.Abs(target.position.y - transform.position.y) <= 2.2f &&
            Vector3.Distance(target.position, transform.position) <= 1.25f)
        {
            agent.isStopped = true;
            SilencePrototypeGameState.MarkCaught();
            return;
        }
        UpdateAnimationParameters();
        if (agent.velocity.sqrMagnitude > 0.36f && Time.time >= nextMonsterFootstepAt)
        {
            bool running = state == MonsterState.Chase || agent.velocity.magnitude > 3.5f;
            nextMonsterFootstepAt = Time.time + (running ? 0.42f : 0.72f);
            SilencePrototypeAudio.PlayMonsterFootstep(running);
        }
        RefreshVisualState();
    }

    private void CacheAnimatorParameters()
    {
        if (bodyAnimator == null || bodyAnimator.runtimeAnimatorController == null) return;
        bodyAnimator.applyRootMotion = false;

        foreach (AnimatorControllerParameter parameter in bodyAnimator.parameters)
        {
            if (parameter.name == "Speed" || parameter.name == "MoveSpeed" || parameter.name == "MotionSpeed")
            {
                animatorSpeedHash = Animator.StringToHash(parameter.name);
                hasAnimatorSpeed = parameter.type == AnimatorControllerParameterType.Float;
            }
            else if (parameter.name == "IsChasing" || parameter.name == "Chasing")
            {
                animatorChaseHash = Animator.StringToHash(parameter.name);
                hasAnimatorChase = parameter.type == AnimatorControllerParameterType.Bool;
            }
        }
    }

    private void UpdateAnimationParameters()
    {
        if (bodyAnimator == null || !bodyAnimator.isActiveAndEnabled) return;

        if (hasAnimatorSpeed)
        {
            float normalizedSpeed = agent.speed > 0.01f
                ? Mathf.Clamp01(agent.velocity.magnitude / agent.speed)
                : 0f;
            bodyAnimator.SetFloat(animatorSpeedHash, normalizedSpeed, 0.12f, Time.deltaTime);
        }

        if (hasAnimatorChase)
            bodyAnimator.SetBool(animatorChaseHash, state == MonsterState.Chase);
    }

    private bool CanSeeTarget()
    {
        Vector3 origin = transform.position + Vector3.up * 1.45f;
        Vector3 destination = target.position + Vector3.up * 1.1f;
        Vector3 offset = destination - origin;
        float distance = offset.magnitude;
        if (Mathf.Abs(target.position.y - transform.position.y) > 2.4f) return false;
        if (distance > sightDistance) return false;
        if (distance > 2.2f && Vector3.Angle(transform.forward, offset) > fieldOfView * 0.5f)
            return false;

        if (Physics.Raycast(origin, offset.normalized, out RaycastHit hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return hit.transform == target || hit.transform.IsChildOf(target);
        return true;
    }

    private void OnNoiseHeard(Vector3 position, float radius)
    {
        if (!agent.isOnNavMesh) return;
        float floorPenalty = Mathf.Abs(transform.position.y - position.y) * 1.5f;
        float effectiveDistance = Vector3.Distance(transform.position, position) + floorPenalty;
        if (effectiveDistance > radius) return;

        // Repeated audible events build arousal; one isolated sound is only a clue.
        if (Time.time - lastNoiseEventAt <= 3f)
            Excitement = Mathf.Clamp(Excitement + 1.8f + Mathf.Clamp(radius / 15f * 0.8f, 0f, 1.2f), 0f, 100f);
        lastNoiseEventAt = Time.time;
        arousalDecayStart = Time.time + 8f;
        lastHeardPosition = position;
        lastHeardAt = Time.time;

        if (state == MonsterState.Chase) return;
        investigatePosition = position;
        investigateEndsAt = Time.time + 10f;
        state = MonsterState.Investigate;
        agent.isStopped = false;
        hasRequestedDestination = false;
        MoveTo(investigatePosition);
    }

    private void UpdatePatrol()
    {
        if (Time.time < nextPatrolAt) return;
        if (!agent.pathPending && (!agent.hasPath || agent.remainingDistance <= 0.8f))
        {
            patrolIndex = (patrolIndex + 1) % PatrolPoints.Length;
            nextPatrolAt = Time.time + 1.2f;
            MoveTo(PatrolPoints[patrolIndex]);
        }
    }

    private void UpdateSearch()
    {
        if (Time.time >= searchEndsAt)
        {
            agent.isStopped = false;
            agent.ResetPath();
            hasRequestedDestination = false;
            if (Time.time - lastHeardAt < 16f)
            {
                investigatePosition = lastHeardPosition;
                investigateEndsAt = Time.time + 10f;
                state = MonsterState.Investigate;
            }
            else
            {
                state = MonsterState.Patrol;
                nextPatrolAt = Time.time + 0.5f;
            }
            return;
        }

        if (Time.time < nextSearchMoveAt) return;

        // A carved obstacle can invalidate a route after it was accepted.
        // Do not wait for the old partial path until the search timer expires.
        if (!agent.pathPending && agent.hasPath &&
            agent.pathStatus != NavMeshPathStatus.PathComplete)
        {
            agent.ResetPath();
            hasRequestedDestination = false;
            nextPathUpdate = 0f;
            nextSearchMoveAt = Time.time + 0.2f;
        }

        if (agent.pathPending || (agent.hasPath && agent.remainingDistance > 0.65f)) return;

        Vector3 candidate = lastSeenPosition + SearchOffsets[searchPointIndex % SearchOffsets.Length];
        searchPointIndex++;
        nextSearchMoveAt = Time.time + 0.8f;
        MoveTo(candidate);
    }

    private void BeginSearch()
    {
        if (state == MonsterState.Investigate)
            lastSeenPosition = investigatePosition;
        state = MonsterState.Search;
        searchEndsAt = Time.time + searchDuration;
        nextSearchMoveAt = 0f;
        searchPointIndex = 0;
        agent.isStopped = false;
        agent.ResetPath();
        hasRequestedDestination = false;
    }

    private void MoveTo(Vector3 destination)
    {
        if (Time.time < nextPathUpdate) return;

        if (!TryFindReachableDestination(destination, out Vector3 navDestination))
        {
            // Keep the current valid route rather than replacing it with a partial
            // path that would strand the monster on the wrong side of the atrium.
            nextPathUpdate = Time.time + 0.65f;
            return;
        }

        bool destinationChanged = !hasRequestedDestination ||
                                  (navDestination - lastRequestedDestination).sqrMagnitude > 0.45f;
        bool pathNeedsRepair = !agent.hasPath ||
                               agent.pathStatus != NavMeshPathStatus.PathComplete;

        if (!destinationChanged && !pathNeedsRepair) return;

        nextPathUpdate = Time.time + 0.22f;
        agent.isStopped = false;
        if (agent.SetDestination(navDestination))
        {
            lastRequestedDestination = navDestination;
            hasRequestedDestination = true;
            lastProgressPosition = transform.position;
            lastProgressAt = Time.time;
        }
    }

    private bool TryFindReachableDestination(Vector3 requested, out Vector3 result)
    {
        result = transform.position;
        for (int i = 0; i < ReachabilityOffsets.Length; i++)
        {
            Vector3 candidate = requested + ReachabilityOffsets[i];
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, agent.areaMask))
                continue;

            var candidatePath = new NavMeshPath();
            if (!NavMesh.CalculatePath(agent.nextPosition, hit.position, agent.areaMask, candidatePath))
                continue;
            if (candidatePath.status != NavMeshPathStatus.PathComplete)
                continue;

            result = hit.position;
            return true;
        }

        return false;
    }

    private void RecoverIfStuck()
    {
        if (agent.isStopped || agent.pathPending || !agent.hasPath ||
            state == MonsterState.Search && Time.time >= searchEndsAt)
            return;

        if ((transform.position - lastProgressPosition).sqrMagnitude >=
            minimumProgressDistance * minimumProgressDistance)
        {
            lastProgressPosition = transform.position;
            lastProgressAt = Time.time;
            return;
        }

        if (Time.time - lastProgressAt < stuckRecoveryDelay) return;

        // Retry the same world-space goal; SamplePosition in MoveTo finds the
        // nearest reachable NavMesh point instead of forcing a floor transition.
        bool hadGoal = hasRequestedDestination;
        Vector3 retryGoal = lastRequestedDestination;
        hasRequestedDestination = false;
        nextPathUpdate = 0f;
        lastProgressAt = Time.time;

        if (state == MonsterState.Search)
        {
            // A search point that remains blocked despite a complete path is
            // not worth retrying repeatedly; move on to the next sweep point.
            agent.ResetPath();
            nextSearchMoveAt = Time.time;
            return;
        }

        if (hadGoal)
            MoveTo(retryGoal);
    }

    private bool HasArrived()
    {
        return !agent.pathPending && agent.hasPath &&
               agent.remainingDistance <= Mathf.Max(1.1f, agent.stoppingDistance + 0.25f);
    }

    private void RefreshVisualState()
    {
        if (bodyRenderer == null) return;
        Color stateColor = state == MonsterState.Chase
            ? new Color(0.48f, 0.055f, 0.035f)
            : state == MonsterState.Investigate
                ? new Color(0.55f, 0.28f, 0.06f)
                : normalColor;
        if (bodyMaterial != null)
            bodyMaterial.color = sensorHighlight ? new Color(0.1f, 0.85f, 1f) : stateColor;
    }
}
