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

        bool monsterReady = Resources.Load<GameObject>("Silence/Characters/Monster") != null;
        Debug.Log("[SILENCE ASSET] Environment assets ready: " + ready + "/" + EnvironmentResources.Length);
        Debug.Log(monsterReady
            ? "[SILENCE ASSET] Rigged monster prefab is ready."
            : "[SILENCE ASSET] Rigged monster prefab is missing; capsule fallback remains.");
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        ValidateFromMenu();
    }
}
