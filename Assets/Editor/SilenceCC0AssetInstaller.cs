using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Downloads the original project's CC0 GLB environment assets into Resources.
/// glTFast imports the GLB files as native Unity assets after AssetDatabase.Refresh.
/// If a host is unavailable, procedural fallbacks remain active.
/// </summary>
[InitializeOnLoad]
public static class SilenceCC0AssetInstaller
{
    private sealed class AssetEntry
    {
        public readonly string Name;
        public readonly string RelativeUrl;
        public readonly string ResourcePath;

        public AssetEntry(string name, string relativeUrl, string resourcePath)
        {
            Name = name;
            RelativeUrl = relativeUrl;
            ResourcePath = resourcePath;
        }
    }

    private const string BaseUrl = "https://tevy.dev/models/";
    private const string AutoKey = "SILENCE_CC0_ASSETS_AUTO_ATTEMPTED";
    private static readonly AssetEntry[] Assets =
    {
        new AssetEntry("Hospital ward", "hospital-ward/v2/lod0.glb", "Assets/Resources/Silence/Environment/HospitalWard.glb"),
        new AssetEntry("Operating theatre", "operating-theatre/v2/lod0.glb", "Assets/Resources/Silence/Environment/OperatingTheatre.glb"),
        new AssetEntry("Hospital gurney", "abandoned-hospital-gurney/v1/lod0.glb", "Assets/Resources/Silence/Props/HospitalBed.glb"),
        new AssetEntry("Wheelchair", "abandoned-folding-wheelchair/v1/lod0.glb", "Assets/Resources/Silence/Props/Wheelchair.glb"),
        new AssetEntry("IV stand", "abandoned-iv-stand/v1/lod0.glb", "Assets/Resources/Silence/Props/IVStand.glb"),
        new AssetEntry("Instrument trolley", "abandoned-instrument-trolley/v1/lod0.glb", "Assets/Resources/Silence/Props/InstrumentTrolley.glb"),
        new AssetEntry("Privacy screen", "torn-hospital-privacy-screen/v1/lod0.glb", "Assets/Resources/Silence/Props/PrivacyScreen.glb"),
        new AssetEntry("Factory hall", "factory-hall/v1/lod0.glb", "Assets/Resources/Silence/Environment/FactoryHall.glb"),
        new AssetEntry("CNC machine", "cnc-machine-set/v1/lod0.glb", "Assets/Resources/Silence/Props/CNCMachine.glb"),
        new AssetEntry("Robot arm", "robot-arm/v1/lod0.glb", "Assets/Resources/Silence/Props/RobotArm.glb"),
        new AssetEntry("Steam pipe", "steam-pipe-run/v1/lod1.glb", "Assets/Resources/Silence/Props/SteamPipeRun.glb"),
        new AssetEntry("Sewer tunnel", "brick-sewer-tunnel-straight/v1/lod1.glb", "Assets/Resources/Silence/Environment/SewerStraight.glb"),
        new AssetEntry("Server room", "server-room/v1/lod0.glb", "Assets/Resources/Silence/Environment/ServerRoom.glb")
    };

    private static int nextAssetIndex;
    private static bool isDownloading;
    private static UnityWebRequest activeRequest;
    private static UnityWebRequestAsyncOperation activeOperation;
    private static AssetEntry activeAsset;

    static SilenceCC0AssetInstaller()
    {
        // CI downloads and validates CC0 assets before starting Unity. Avoid
        // asynchronous downloads and AssetDatabase.Refresh during batch-mode
        // domain reload, which can invalidate the build's source asset database.
        if (!Application.isBatchMode)
            EditorApplication.delayCall += AutoInstallOnce;
    }

    [MenuItem("SILENCE/Assets/Download CC0 Environment Models")]
    public static void DownloadFromMenu()
    {
        StartDownload();
    }

    [MenuItem("SILENCE/Assets/Reset Automatic Download Flag")]
    public static void ResetAutomaticDownloadFlag()
    {
        EditorPrefs.DeleteKey(AutoKey);
        Debug.Log("[SILENCE] CC0 asset auto-download flag reset.");
    }

    private static void AutoInstallOnce()
    {
        if (EditorPrefs.GetBool(AutoKey, false)) return;
        EditorPrefs.SetBool(AutoKey, true);

        bool missing = false;
        foreach (var asset in Assets)
        {
            if (!IsValidGlb(asset.ResourcePath))
            {
                missing = true;
                break;
            }
        }

        if (missing) StartDownload();
    }


    private static bool IsValidGlb(string path)
    {
        if (!File.Exists(path) || new FileInfo(path).Length < 100000) return false;
        using (var stream = File.OpenRead(path))
        {
            if (stream.Length < 4) return false;
            return stream.ReadByte() == 0x67 &&
                   stream.ReadByte() == 0x6c &&
                   stream.ReadByte() == 0x54 &&
                   stream.ReadByte() == 0x46;
        }
    }

    private static void StartDownload()
    {
        if (isDownloading) return;
        isDownloading = true;
        nextAssetIndex = 0;
        DownloadNext();
    }

    private static void DownloadNext()
    {
        while (nextAssetIndex < Assets.Length)
        {
            var entry = Assets[nextAssetIndex++];
            if (IsValidGlb(entry.ResourcePath))
                continue;

            string directory = Path.GetDirectoryName(entry.ResourcePath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            activeAsset = entry;
            activeRequest = new UnityWebRequest(BaseUrl + entry.RelativeUrl, UnityWebRequest.kHttpVerbGET);
            activeRequest.downloadHandler = new DownloadHandlerFile(entry.ResourcePath);
            activeRequest.timeout = 90;
            activeOperation = activeRequest.SendWebRequest();
            EditorApplication.update += PollDownload;
            EditorUtility.DisplayProgressBar("SILENCE · CC0 환경 에셋",
                entry.Name + " 다운로드 중", (nextAssetIndex - 1f) / Assets.Length);
            return;
        }

        FinishDownload();
    }

    private static void PollDownload()
    {
        if (activeOperation == null || !activeOperation.isDone)
        {
            if (activeAsset != null)
                EditorUtility.DisplayProgressBar("SILENCE · CC0 환경 에셋",
                    activeAsset.Name + " 다운로드 중", (nextAssetIndex - 1f) / Assets.Length);
            return;
        }

        EditorApplication.update -= PollDownload;
        if (activeRequest.result == UnityWebRequest.Result.Success && IsValidGlb(activeAsset.ResourcePath))
        {
            Debug.Log("[SILENCE] CC0 asset downloaded and GLB header verified: " + activeAsset.Name);
        }
        else
        {
            string reason = activeRequest.result == UnityWebRequest.Result.Success
                ? "invalid GLB header or file size"
                : activeRequest.error;
            Debug.LogWarning("[SILENCE] Asset download failed: " + activeAsset.Name + " · " + reason);
            if (File.Exists(activeAsset.ResourcePath))
                File.Delete(activeAsset.ResourcePath);
        }

        activeRequest.Dispose();
        activeRequest = null;
        activeOperation = null;
        activeAsset = null;
        DownloadNext();
    }

    private static void FinishDownload()
    {
        EditorUtility.ClearProgressBar();
        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        isDownloading = false;
        Debug.Log("[SILENCE] CC0 asset download pass finished. Missing models use procedural fallbacks.");
    }
}
