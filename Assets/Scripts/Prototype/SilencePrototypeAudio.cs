using UnityEngine;

/// <summary>
/// Procedural placeholder ambience and cues. These sounds are generated locally,
/// so the prototype has no network or third-party audio dependency.
/// Replace these clips with authored recordings during final audio production.
/// </summary>
public sealed class SilencePrototypeAudio : MonoBehaviour
{
    public static SilencePrototypeAudio Instance { get; private set; }

    private AudioSource ambienceSource;
    private AudioSource effectsSource;
    private AudioSource playerSource;
    private AudioSource monsterSource;
    private AudioClip ambienceClip;
    private AudioClip walkClip;
    private AudioClip runClip;
    private AudioClip waterClip;
    private AudioClip detectorClip;
    private AudioClip chargeClip;
    private AudioClip monsterClip;
    private AudioClip monsterWalkClip;
    private AudioClip monsterRunClip;
    private float targetAmbienceVolume = 0.12f;

    public static void Initialize(Transform parent)
    {
        if (Instance != null) return;
        var host = new GameObject("SILENCE_PROCEDURAL_AUDIO");
        host.transform.SetParent(parent);
        host.transform.localPosition = Vector3.zero;
        host.AddComponent<SilencePrototypeAudio>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ambienceSource = gameObject.AddComponent<AudioSource>();
        effectsSource = gameObject.AddComponent<AudioSource>();
        ambienceSource.playOnAwake = false;
        ambienceSource.loop = true;
        ambienceSource.spatialBlend = 0f;
        ambienceSource.volume = 0.13f;
        effectsSource.playOnAwake = false;
        effectsSource.loop = false;
        effectsSource.spatialBlend = 0f;
        effectsSource.volume = 0.8f;

        ambienceClip = CreateAmbience();
        walkClip = CreateImpact("Walk", 72f, 0.12f, 0.16f);
        runClip = CreateImpact("Run", 88f, 0.15f, 0.22f);
        waterClip = CreateImpact("WaterStep", 46f, 0.22f, 0.12f);
        detectorClip = CreateTone("DetectorPulse", 620f, 980f, 0.34f);
        chargeClip = CreateTone("ChargeTick", 118f, 142f, 0.18f);
        monsterClip = CreateMonsterCue();
        monsterWalkClip = CreateImpact("MonsterWalk", 48f, 0.2f, 0.24f);
        monsterRunClip = CreateImpact("MonsterRun", 62f, 0.18f, 0.3f);

        ambienceSource.clip = ambienceClip;
        ambienceSource.Play();
    }

    public static void AttachPlayer(Transform player)
    {
        if (Instance == null || player == null || Instance.playerSource != null) return;
        var sourceObject = new GameObject("Player Spatial Audio");
        sourceObject.transform.SetParent(player, false);
        Instance.playerSource = sourceObject.AddComponent<AudioSource>();
        ConfigureSpatialSource(Instance.playerSource, 0.72f, 1.5f, 18f);
    }

    public static void AttachMonster(Transform monster)
    {
        if (Instance == null || monster == null || Instance.monsterSource != null) return;
        var sourceObject = new GameObject("Monster Spatial Audio");
        sourceObject.transform.SetParent(monster, false);
        Instance.monsterSource = sourceObject.AddComponent<AudioSource>();
        ConfigureSpatialSource(Instance.monsterSource, 0.9f, 2.5f, 26f);
    }

    private static void ConfigureSpatialSource(AudioSource source, float volume, float minDistance, float maxDistance)
    {
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.volume = volume;
    }

    public static void SetPaused(bool paused)
    {
        if (Instance == null) return;
        if (Instance.ambienceSource != null) Instance.ambienceSource.mute = paused;
        if (Instance.effectsSource != null) Instance.effectsSource.mute = paused;
        if (Instance.playerSource != null) Instance.playerSource.mute = paused;
        if (Instance.monsterSource != null) Instance.monsterSource.mute = paused;
    }

    private void Update()
    {
        if (ambienceSource != null)
            ambienceSource.volume = Mathf.MoveTowards(
                ambienceSource.volume, targetAmbienceVolume, Time.deltaTime * 0.04f);
    }

    public static void SetFloor(int floor)
    {
        if (Instance == null || Instance.ambienceSource == null) return;
        Instance.targetAmbienceVolume =
            floor == 2 ? 0.17f : floor == 3 ? 0.2f : floor == 4 ? 0.15f : 0.12f;
    }

    public static void PlayFootstep(bool running, bool flooded)
    {
        if (Instance == null || Instance.effectsSource == null) return;
        AudioClip clip = flooded ? Instance.waterClip : running ? Instance.runClip : Instance.walkClip;
        AudioSource source = Instance.playerSource != null ? Instance.playerSource : Instance.effectsSource;
        source.PlayOneShot(clip, running ? 0.8f : 0.58f);
    }

    public static void PlayDetector()
    {
        if (Instance != null) Instance.effectsSource.PlayOneShot(Instance.detectorClip, 0.8f);
    }

    public static void PlayCharge()
    {
        if (Instance != null) Instance.effectsSource.PlayOneShot(Instance.chargeClip, 0.28f);
    }

    public static void PlayMonsterCue()
    {
        if (Instance == null) return;
        AudioSource source = Instance.monsterSource != null ? Instance.monsterSource : Instance.effectsSource;
        source.PlayOneShot(Instance.monsterClip, 0.72f);
    }

    public static void PlayMonsterFootstep(bool running)
    {
        if (Instance == null || Instance.monsterSource == null) return;
        AudioClip clip = running ? Instance.monsterRunClip : Instance.monsterWalkClip;
        Instance.monsterSource.PlayOneShot(clip, running ? 0.58f : 0.38f);
    }

    private static AudioClip CreateAmbience()
    {
        const int sampleRate = 22050;
        const int seconds = 8;
        int count = sampleRate * seconds;
        float[] samples = new float[count];
        float filteredNoise = 0f;

        for (int i = 0; i < count; i++)
        {
            float time = i / (float)sampleRate;
            float noise = Random.Range(-1f, 1f);
            filteredNoise = filteredNoise * 0.992f + noise * 0.008f;
            float hum = Mathf.Sin(time * Mathf.PI * 2f * 46f) * 0.025f
                      + Mathf.Sin(time * Mathf.PI * 2f * 58f) * 0.012f;
            float slowPulse = 0.78f + 0.22f * Mathf.Sin(time * Mathf.PI * 2f * 0.08f);
            float edgeFade = Mathf.Clamp01(Mathf.Min(time, seconds - time) / 0.22f);
            samples[i] = Mathf.Clamp((filteredNoise * 0.22f + hum) * slowPulse * edgeFade, -0.12f, 0.12f);
        }

        var clip = AudioClip.Create("SILENCE_LowFacilityAmbience", count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateImpact(string name, float frequency, float duration, float noiseMix)
    {
        const int sampleRate = 22050;
        int count = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sampleRate;
            float attack = Mathf.Clamp01(t / 0.012f);
            float release = Mathf.Clamp01((duration - t) / 0.035f);
            float envelope = Mathf.Exp(-t * 25f) * attack * release;
            float thump = Mathf.Sin(t * Mathf.PI * 2f * frequency) * (1f - t / duration);
            float noise = Random.Range(-1f, 1f);
            samples[i] = Mathf.Clamp((thump * (1f - noiseMix) + noise * noiseMix) * envelope * 0.55f, -1f, 1f);
        }

        var clip = AudioClip.Create("SILENCE_" + name, count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateTone(string name, float startFrequency, float endFrequency, float duration)
    {
        const int sampleRate = 22050;
        int count = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sampleRate;
            float progress = t / duration;
            float frequency = Mathf.Lerp(startFrequency, endFrequency, progress);
            float envelope = Mathf.Sin(Mathf.PI * progress) * Mathf.Exp(-progress * 0.7f);
            samples[i] = Mathf.Sin(t * Mathf.PI * 2f * frequency) * envelope * 0.22f;
        }

        var clip = AudioClip.Create("SILENCE_" + name, count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateMonsterCue()
    {
        const int sampleRate = 22050;
        const float duration = 0.72f;
        int count = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)sampleRate;
            float progress = t / duration;
            float envelope = Mathf.Sin(Mathf.PI * progress) * Mathf.Exp(-progress * 0.55f);
            float modulation = Mathf.Sin(t * Mathf.PI * 2f * 4.2f) * 7f;
            float low = Mathf.Sin(t * Mathf.PI * 2f * (52f + modulation));
            float texture = Random.Range(-1f, 1f) * 0.16f;
            samples[i] = Mathf.Clamp((low * 0.78f + texture) * envelope * 0.34f, -0.5f, 0.5f);
        }

        var clip = AudioClip.Create("SILENCE_MonsterWarningCue", count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && SilencePrototypeGameState.HasStarted &&
            !SilencePrototypeGameState.IsPaused && !SilencePrototypeGameState.IsOver)
            SilencePrototypeGameState.PauseGame();

        bool shouldMute = paused || SilencePrototypeGameState.IsPaused || SilencePrototypeGameState.IsOver;
        if (ambienceSource != null) ambienceSource.mute = shouldMute;
        if (effectsSource != null) effectsSource.mute = shouldMute;
        if (playerSource != null) playerSource.mute = shouldMute;
        if (monsterSource != null) monsterSource.mute = shouldMute;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (ambienceClip != null) Destroy(ambienceClip);
        if (walkClip != null) Destroy(walkClip);
        if (runClip != null) Destroy(runClip);
        if (waterClip != null) Destroy(waterClip);
        if (detectorClip != null) Destroy(detectorClip);
        if (chargeClip != null) Destroy(chargeClip);
        if (monsterClip != null) Destroy(monsterClip);
        if (monsterWalkClip != null) Destroy(monsterWalkClip);
        if (monsterRunClip != null) Destroy(monsterRunClip);
    }
}
