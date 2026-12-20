using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// In-game quality menu shared by WebGL and Android builds.
/// Low quality prioritizes frame stability without removing the core horror lighting,
/// texture detail, or world geometry.
/// </summary>
public sealed class SilenceQualitySettings : MonoBehaviour
{
    private const string PreferenceKey = "SILENCE_QUALITY_PRESET";
    private Canvas canvas;
    private GameObject panel;
    private Text currentValue;
    private int selectedPreset = 1;

    private struct Preset
    {
        public string Label;
        public float RenderScale;
        public float ShadowDistance;
        public UnityEngine.ShadowResolution ShadowResolution;
        public float LodBias;
        public int Msaa;
        public int ShadowCascades;
        public float BloomIntensity;
        public float FilmGrainIntensity;
    }

    private static readonly Preset[] Presets =
    {
        new Preset { Label = "고화질", RenderScale = 1.15f, ShadowDistance = 65f,
            ShadowResolution = UnityEngine.ShadowResolution.VeryHigh, LodBias = 1.7f, Msaa = 4, ShadowCascades = 4,
            BloomIntensity = 0.32f, FilmGrainIntensity = 0.08f },
        new Preset { Label = "기본", RenderScale = 1.0f, ShadowDistance = 45f,
            ShadowResolution = UnityEngine.ShadowResolution.High, LodBias = 1.35f, Msaa = 2, ShadowCascades = 2,
            BloomIntensity = 0.24f, FilmGrainIntensity = 0.05f },
        // Keep full textures, scene lighting and shadows. Reduce pixel/shadow cost first.
        new Preset { Label = "저화질 · 성능 최적화", RenderScale = 0.9f, ShadowDistance = 32f,
            ShadowResolution = UnityEngine.ShadowResolution.Medium, LodBias = 1.15f, Msaa = 2, ShadowCascades = 2,
            BloomIntensity = 0.12f, FilmGrainIntensity = 0.015f }
    };

    private void Awake()
    {
        selectedPreset = Mathf.Clamp(PlayerPrefs.GetInt(PreferenceKey, 1), 0, Presets.Length - 1);
        ApplyPreset(selectedPreset);
        BuildMenu();
    }

    private void BuildMenu()
    {
        if (EventSystem.current == null)
            new GameObject("SILENCE EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        var canvasObject = new GameObject("SILENCE Quality Settings Canvas",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var open = CreateButton(canvas.transform, "설정  ⚙",
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f),
            new Vector2(150f, 48f), new Color(0.06f, 0.10f, 0.12f, 0.9f));
        open.onClick.AddListener(() => panel.SetActive(true));

        panel = new GameObject("Quality Settings Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(canvas.transform, false);
        var panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(600f, 500f);
        panel.GetComponent<Image>().color = new Color(0.008f, 0.018f, 0.025f, 0.98f);

        CreateText(panel.transform, "그래픽 설정", 38, new Vector2(0f, 145f), new Vector2(520f, 60f));
        currentValue = CreateText(panel.transform, "", 23, new Vector2(0f, 75f), new Vector2(520f, 48f));

        string[] labels = { "고화질", "기본", "저화질 · 최적화" };
        for (int i = 0; i < labels.Length; i++)
        {
            int presetIndex = i;
            var button = CreateButton(labels[i], new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, 15f - i * 75f),
                new Vector2(420f, 58f), new Color(0.12f, 0.25f, 0.28f, 0.98f));
            button.transform.SetParent(panel.transform, false);
            button.onClick.AddListener(() => SelectPreset(presetIndex));
        }

        var close = CreateButton(panel.transform, "닫기",
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 42f),
            new Vector2(220f, 58f), new Color(0.22f, 0.25f, 0.27f, 1f));
        close.onClick.AddListener(() => panel.SetActive(false));
        panel.SetActive(false);
        RefreshLabel();
    }

    private Button CreateButton(Transform parent, string label,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Color color)
    {
        var go = new GameObject(label + " Button", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var image = go.GetComponent<Image>();
        image.color = color;
        var button = go.GetComponent<Button>();
        button.targetGraphic = image;
        var textObject = CreateText(go.transform, label, 22, Vector2.zero, size - new Vector2(16f, 8f));
        var textRect = textObject.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(8f, 4f);
        textRect.offsetMax = new Vector2(-8f, -4f);
        return button;
    }

    private Button CreateButton(string label, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 position, Vector2 size, Color color)
    {
        return CreateButton(panel.transform, label, anchorMin, anchorMax, position, size, color);
    }

    private Text CreateText(Transform parent, string value, int fontSize, Vector2 position, Vector2 size)
    {
        var go = new GameObject(value + " Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var text = go.GetComponent<Text>();
        text.text = value;
        Font builtInFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (builtInFont == null)
            builtInFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.font = builtInFont;
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(0.9f, 0.95f, 0.93f, 1f);
        text.raycastTarget = false;
        return text;
    }

    private void SelectPreset(int index)
    {
        selectedPreset = Mathf.Clamp(index, 0, Presets.Length - 1);
        PlayerPrefs.SetInt(PreferenceKey, selectedPreset);
        PlayerPrefs.Save();
        ApplyPreset(selectedPreset);
        RefreshLabel();
    }

    private void RefreshLabel()
    {
        if (currentValue != null)
            currentValue.text = "현재 설정: " + Presets[selectedPreset].Label;
    }

    private static void ApplyPreset(int index)
    {
        Preset preset = Presets[Mathf.Clamp(index, 0, Presets.Length - 1)];
        QualitySettings.shadowDistance = preset.ShadowDistance;
        QualitySettings.shadowResolution = preset.ShadowResolution;
        QualitySettings.shadowCascades = preset.ShadowCascades;
        QualitySettings.lodBias = preset.LodBias;
        QualitySettings.maximumLODLevel = 0;
        QualitySettings.masterTextureLimit = 0;
        QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;

        var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (pipeline != null)
        {
            pipeline.renderScale = preset.RenderScale;
            pipeline.msaaSampleCount = preset.Msaa;
            pipeline.shadowDistance = preset.ShadowDistance;
            pipeline.shadowCascadeCount = preset.ShadowCascades;
        }

        // Preserve the global horror grade and vignette in every preset. Only scale
        // bloom and film grain intensity, which are secondary effects.
        GameObject globalVolumeObject = GameObject.Find("SILENCE Global Post Processing");
        Volume globalVolume = globalVolumeObject != null ? globalVolumeObject.GetComponent<Volume>() : null;
        VolumeProfile profile = globalVolume != null ? globalVolume.sharedProfile : null;
        if (profile != null)
        {
            if (profile.TryGet<Bloom>(out var bloom)) bloom.intensity.value = preset.BloomIntensity;
            if (profile.TryGet<FilmGrain>(out var filmGrain)) filmGrain.intensity.value = preset.FilmGrainIntensity;
        }
    }
}
