using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Reports which imported models are available before a build.
/// Missing art is non-fatal because the runtime has procedural fallbacks.
/// </summary>
public sealed class SilenceAssetValidator : IPreprocessBuildWithReport
{
    private static readonly string[] EnvironmentResources =
    {
        "Silence/Environment/HospitalWard",
        "Silence/Environment/OperatingTheatre",
        "Silence/Environment/FactoryHall",
        "Silence/Environment/ServerRoom",
        "Silence/Environment/SewerStraight",
        "Silence/Props/HospitalBed",
        "Silence/Props/Wheelchair",
        "Silence/Props/IVStand",
        "Silence/Props/InstrumentTrolley",
        "Silence/Props/PrivacyScreen",
        "Silence/Props/CNCMachine",
        "Silence/Props/RobotArm",
        "Silence/Props/SteamPipeRun"
    };

    public int callbackOrder => 0;

    [MenuItem("SILENCE/Validate/Imported 3D Assets")]
    public static void ValidateFromMenu()
    {
        int ready = 0;
        foreach (string resource in EnvironmentResources)
        {
            GameObject model = Resources.Load<GameObject>(resource);
            if (model != null)
            {
                Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    ready++;
                    Debug.Log("[SILENCE ASSET] Ready: " + resource + " · renderers " + renderers.Length);
                }
                else
                {
                    Debug.LogWarning("[SILENCE ASSET] Imported model has no Renderer: " + resource);
                }
            }
            else
            {
                Debug.LogWarning("[SILENCE ASSET] Missing: " + resource + " (procedural fallback will be used)");
            }
        }

        GameObject monsterPrefab = Resources.Load<GameObject>("Silence/Characters/Monster");
        bool monsterModelReady = monsterPrefab != null;
        bool monsterRendererReady = false;
        bool monsterAnimatorReady = false;

        if (monsterPrefab != null)
        {
            monsterRendererReady = monsterPrefab.GetComponentsInChildren<Renderer>(true).Length > 0;
            Animator[] animators = monsterPrefab.GetComponentsInChildren<Animator>(true);
            foreach (Animator animator in animators)
            {
                if (animator != null && animator.runtimeAnimatorController != null &&
                    animator.runtimeAnimatorController.animationClips.Length > 0)
                {
                    monsterAnimatorReady = true;
                    break;
                }
            }
        }

        Debug.Log("[SILENCE ASSET] Environment assets ready: " + ready + "/" + EnvironmentResources.Length);
        Debug.Log("[SILENCE ASSET] Monster model: " + (monsterModelReady ? "present" : "missing") +
            " · renderers: " + (monsterRendererReady ? "ready" : "missing") +
            " · Animator + clips: " + (monsterAnimatorReady ? "ready" : "missing"));

        if (!monsterModelReady || !monsterRendererReady || !monsterAnimatorReady)
            Debug.LogWarning("[SILENCE ASSET] Final monster model/rig/animation is incomplete; the temporary fallback remains active.");
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        // Apply and verify project/player settings synchronously before either
        // Android or WebGL is built. InitializeOnLoad's delayCall is not a
        // reliable ordering guarantee in headless CI.
        SilenceProjectSetup.ConfigureProjectForBuild();
        ValidateFromMenu();

        // Unity may log an exception from a build callback and still continue
        // producing a player. The workflow checks this target-specific marker
        // after Unity exits, so a failed preflight can never be mistaken for a
        // successful build.
        string target = report.summary.platform.ToString();
        string markerDirectory = "Library";
        Directory.CreateDirectory(markerDirectory);
        string markerPath = Path.Combine(markerDirectory, "SILENCE_BUILD_VALIDATION_" + target + ".ok");
        File.WriteAllText(markerPath,
            "target=" + target + "\nunity=" + Application.unityVersion + "\nstartupScene=validated\n");
    }
}
