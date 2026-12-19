using UnityEngine;

/// <summary>
/// Restrained fluorescent-light instability for the hospital atmosphere.
/// Keeps the effect subtle and avoids per-frame random allocations.
/// </summary>
[RequireComponent(typeof(Light))]
public sealed class SilencePrototypeLightFlicker : MonoBehaviour
{
    [SerializeField] private float minimumIntensity = 0.72f;
    [SerializeField] private float maximumIntensity = 1.08f;
    [SerializeField] private float minimumInterval = 0.08f;
    [SerializeField] private float maximumInterval = 0.42f;

    private Light targetLight;
    private float baseIntensity;
    private float nextChangeAt;
    private float targetMultiplier = 1f;

    private void Awake()
    {
        targetLight = GetComponent<Light>();
        baseIntensity = targetLight.intensity;
        nextChangeAt = Time.time + Random.Range(minimumInterval, maximumInterval);
    }

    private void Update()
    {
        if (targetLight == null) return;

        if (Time.time >= nextChangeAt)
        {
            float roll = Random.value;
            targetMultiplier = roll < 0.08f
                ? Random.Range(0.12f, 0.3f)
                : Random.Range(minimumIntensity, maximumIntensity);
            nextChangeAt = Time.time + Random.Range(minimumInterval, maximumInterval);
        }

        targetLight.intensity = Mathf.Lerp(targetLight.intensity,
            baseIntensity * targetMultiplier, Time.deltaTime * 14f);
    }
}
