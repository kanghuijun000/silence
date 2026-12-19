using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Temporary greybox chase logic used only to validate that the agent can navigate
/// the same continuous walkable space as the player. This is not the final monster AI.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public sealed class SilencePrototypeMonsterAI : MonoBehaviour
{
    private NavMeshAgent agent;
    private Transform target;
    private float nextPathUpdate;

    public void SetTarget(Transform player) => target = player;

    private void Awake() => agent = GetComponent<NavMeshAgent>();

    private void Update()
    {
        if (target == null || !agent.isOnNavMesh) return;
        if (Time.time < nextPathUpdate) return;
        nextPathUpdate = Time.time + 0.35f;
        agent.SetDestination(target.position);
    }
}
