using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class SilencePrototypeRechargeStation : MonoBehaviour
{
    private bool consumed;

    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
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
        Destroy(gameObject);
    }
}
