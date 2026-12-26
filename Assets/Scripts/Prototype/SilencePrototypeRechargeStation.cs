using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(BoxCollider))]
public sealed class SilencePrototypeRechargeStation : MonoBehaviour
{
    private bool consumed;
    private Transform stationRoot;
    private Vector3[] spawnPositions;
    private Material stationMaterial;
    private int positionIndex;

    public void Configure(Transform root, Vector3[] positions, Material material, int index)
    {
        if (root == null)
            throw new System.ArgumentNullException(nameof(root));
        if (positions == null || positions.Length < 2)
            throw new System.ArgumentException("A recharge station requires at least two valid spawn positions.", nameof(positions));
        if (index < 0 || index >= positions.Length)
            throw new System.ArgumentOutOfRangeException(nameof(index));
        if (material == null)
            throw new System.ArgumentNullException(nameof(material));

        stationRoot = root;
        spawnPositions = positions;
        stationMaterial = material;
        positionIndex = index;
        transform.position = spawnPositions[positionIndex];
        ConfigurePhysics();
    }

    private void Awake()
    {
        ConfigurePhysics();
    }

    private void ConfigurePhysics()
    {
        var stationCollider = GetComponent<BoxCollider>();
        if (stationCollider == null)
            throw new System.InvalidOperationException("Recharge station BoxCollider is missing.");
        stationCollider.isTrigger = true;

        var body = GetComponent<Rigidbody>();
        if (body == null)
            body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
    }

    public void ValidateSpawnPositions(Vector3 playerStartPoint)
    {
        if (stationRoot == null || spawnPositions == null ||
            spawnPositions.Length < 2 || positionIndex < 0 ||
            positionIndex >= spawnPositions.Length || stationMaterial == null)
            throw new System.InvalidOperationException(
                "Recharge station configuration is incomplete: " + name + ".");

        var stationCollider = GetComponent<BoxCollider>();
        var body = GetComponent<Rigidbody>();
        if (stationCollider == null || !stationCollider.isTrigger ||
            body == null || !body.isKinematic || body.useGravity)
            throw new System.InvalidOperationException(
                "Recharge station trigger physics is not configured correctly: " + name + ".");

        if (Vector3.Distance(transform.position, spawnPositions[positionIndex]) > 0.05f)
            throw new System.InvalidOperationException(
                "Recharge station transform does not match its configured spawn position: " + name + ".");

        if (!NavMesh.SamplePosition(playerStartPoint, out NavMeshHit start,
            1.5f, NavMesh.AllAreas))
            throw new System.InvalidOperationException(
                "Player start point is unavailable while validating recharge station: " + name + ".");

        for (int i = 0; i < spawnPositions.Length; i++)
        {
            if (!NavMesh.SamplePosition(spawnPositions[i], out NavMeshHit destination,
                0.24f, NavMesh.AllAreas))
                throw new System.InvalidOperationException(
                    "Recharge station spawn position " + (i + 1) +
                    " is not on a walkable floor: " + spawnPositions[i] + ".");

            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(start.position, destination.position,
                NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                throw new System.InvalidOperationException(
                    "Recharge station spawn position " + (i + 1) +
                    " is not reachable from the player start: " + spawnPositions[i] + ".");
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (consumed) return;
        var sensor = other.GetComponent<SilencePrototypeSensor>();
        if (sensor != null) sensor.EnterRechargeStation(this);
    }

    private void OnTriggerExit(Collider other)
    {
        if (consumed) return;
        var sensor = other.GetComponent<SilencePrototypeSensor>();
        if (sensor != null) sensor.ExitRechargeStation(this);
    }

    public void Consume()
    {
        if (consumed) return;
        consumed = true;

        if (stationRoot != null && spawnPositions != null && spawnPositions.Length > 1)
        {
            int nextIndex = (positionIndex + 1) % spawnPositions.Length;
            Mesh cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            if (cubeMesh == null)
                throw new System.InvalidOperationException(
                    "WebGL에서 사용할 Unity 기본 Cube.fbx 메시를 불러오지 못했습니다.");

            var replacement = new GameObject("Sensor Recharge Station",
                typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
            replacement.transform.SetParent(stationRoot, false);
            replacement.transform.position = spawnPositions[nextIndex];
            replacement.transform.localScale = new Vector3(1.25f, 0.42f, 1.25f);
            replacement.GetComponent<MeshFilter>().sharedMesh = cubeMesh;
            replacement.GetComponent<MeshRenderer>().sharedMaterial = stationMaterial;
            replacement.AddComponent<SilencePrototypeRechargeStation>()
                .Configure(stationRoot, spawnPositions, stationMaterial, nextIndex);
        }

        Destroy(gameObject);
    }
}
