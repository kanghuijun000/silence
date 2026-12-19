using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class SilencePrototypeRechargeStation : MonoBehaviour
{
    private void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        var sensor = other.GetComponent<SilencePrototypeSensor>();
        if (sensor != null) sensor.Recharge();
    }
}
