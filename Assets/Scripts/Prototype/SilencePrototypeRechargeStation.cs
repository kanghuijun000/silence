using UnityEngine;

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
        stationRoot = root;
        spawnPositions = positions;
        stationMaterial = material;
        positionIndex = index;
    }

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        var body = GetComponent<Rigidbody>();
        if (body == null) body = gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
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
            var replacement = GameObject.CreatePrimitive(PrimitiveType.Cube);
            replacement.name = "Sensor Recharge Station";
            replacement.transform.SetParent(stationRoot);
            replacement.transform.position = spawnPositions[nextIndex];
            replacement.transform.localScale = new Vector3(1.25f, 0.42f, 1.25f);
            replacement.GetComponent<Renderer>().sharedMaterial = stationMaterial;
            replacement.AddComponent<SilencePrototypeRechargeStation>()
                .Configure(stationRoot, spawnPositions, stationMaterial, nextIndex);
        }

        Destroy(gameObject);
    }
}
