using System;
using Object = UnityEngine.Object;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.AI.Navigation;

/// <summary>
/// Creates a disposable greybox test space when the Unity project is first opened.
/// This is a locomotion/visibility prototype, not final level art.
/// </summary>
public static class SilencePrototypeBootstrap
{
    private static SilencePrototypeRuntimeAssetOwner runtimeAssetOwner;

    // Two narrow, parallel ramp lanes share each floor landing. Keeping their
    // centerlines apart prevents the next switchback flight becoming a low ceiling.
    private const float RampLaneA = -7.925f;
    private const float RampLaneB = -6.075f;
    private const float RampWidth = 1.4f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreatePrototype()
    {
        if (Object.FindAnyObjectByType<SilencePrototypeMainMenu>() != null ||
            Object.FindAnyObjectByType<SilencePrototypeBootstrapMarker>() != null)
            return;

        SilenceWebGLDiagnostics.Trace("BOOTSTRAP|CreatePrototype|entered");
        ConfigurePlatformRuntime();
        SilenceWebGLDiagnostics.Trace("BOOTSTRAP|ConfigurePlatformRuntime|completed");
        var menuRoot = new GameObject("SILENCE_MAIN_MENU");
        menuRoot.AddComponent<SilencePrototypeMainMenu>().Initialize();
        SilenceWebGLDiagnostics.Trace("BOOTSTRAP|MainMenu.Initialize|completed");
    }

    public static GameObject CreateRuntimeRoot()
    {
        var root = new GameObject("SILENCE_PROTOTYPE_RUNTIME");
        runtimeAssetOwner = root.AddComponent<SilencePrototypeRuntimeAssetOwner>();
        root.AddComponent<SilencePrototypeBootstrapMarker>();
        return root;
    }

    public static void CompleteRuntimeNavigation(NavMeshSurface surface)
    {
        if (surface == null || surface.navMeshData == null)
            throw new System.InvalidOperationException("NavMesh 데이터가 생성되지 않았습니다.");

        surface.AddData();
        CreateRampNavigationLinks(surface);
        // Runtime monster traversal uses the verified bidirectional ramp links.
        // The physical ramps remain player-walkable collision geometry and are
        // checked independently for clearance; NavMesh voxelization is not used
        // as a second, conflicting test of the player-only ramp surface.
        ValidateFloorConnectivity();
    }

    // Synchronous Editor-only smoke-test entry point used by the CI build
    // preflight. It exercises the same procedural geometry and NavMesh path
    // checks before either player target is allowed to compile.
    public static NavMeshDataInstance BuildNavigationForEditorSmokeTest(Transform root)
    {
        if (root == null)
            throw new System.InvalidOperationException("Navigation smoke-test root is missing.");

        var surface = root.gameObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        Physics.SyncTransforms();
        surface.BuildNavMesh();

        if (surface.navMeshData == null)
            throw new System.InvalidOperationException("Editor smoke test could not bake NavMesh data.");

        // NavMeshSurface deliberately skips AddData for Preview Scene objects.
        // Register the baked data directly for this isolated editor-only test;
        // the returned instance is explicitly removed by the caller in finally.
        NavMeshDataInstance smokeTestData = NavMesh.AddNavMeshData(
            surface.navMeshData, surface.transform.position, surface.transform.rotation);
        if (!smokeTestData.valid)
            throw new System.InvalidOperationException("Editor smoke test could not register baked NavMesh data.");

        try
        {
            CreateRampNavigationLinks(surface);
            // Validate the actual monster navigation graph with its required
            // ramp links enabled. Physical ramp clearance is checked separately.
            ValidateFloorConnectivity();
            ValidateObjectiveConnectivity();
            return smokeTestData;
        }
        catch
        {
            smokeTestData.Remove();
            throw;
        }
    }

    public static void ValidatePhysicalFloorConnectivity(PhysicsScene physicsScene)
    {
        if (!physicsScene.IsValid())
            throw new System.InvalidOperationException("Physical ramp validation requires the root scene's valid PhysicsScene.");
        // The player traverses the ramps with CharacterController, not NavMeshAgent.
        // NavMesh voxelization can split a physically continuous ramp, which is why
        // the monster has separate fallback NavMeshLinks. Validate the real player
        // surface with physics probes instead of disabling those links and asking
        // NavMesh to prove a different movement system.
        Physics.SyncTransforms();

        Vector3[] rampCenters =
        {
            new Vector3(-6f, 1.945f, RampLaneA),
            new Vector3(-6f, 6.145f, RampLaneB),
            new Vector3(-6f, 10.345f, RampLaneA),
            new Vector3(-6f, 14.545f, RampLaneB)
        };
        float[] rampRuns = { 8f, -8f, 8f, -8f };
        const float rampRise = 4.2f;
        const float rampThickness = 0.35f;

        var playerController = Object.FindAnyObjectByType<CharacterController>();
        float maximumWalkableSlope = playerController != null
            ? playerController.slopeLimit
            : 45f;
        var monsterAgent = Object.FindAnyObjectByType<NavMeshAgent>();
        float largestAgentRadius = Mathf.Max(
            playerController != null ? playerController.radius : 0.32f,
            monsterAgent != null ? monsterAgent.radius : 0.36f);
        if (RampWidth < largestAgentRadius * 2f + 0.2f)
            throw new System.InvalidOperationException(
                "[SILENCE RAMP LAYOUT] Ramp lane is too narrow for the player/monster collision radius.");
        if (Mathf.Abs(RampLaneA - RampLaneB) < RampWidth + 0.2f)
            throw new System.InvalidOperationException(
                "[SILENCE RAMP LAYOUT] Parallel ramp lanes overlap or lack physical separation.");
        const float stairwellCenterZ = -7f;
        const float stairwellHalfWidth = 1.7f;
        if (Mathf.Abs(RampLaneA - stairwellCenterZ) + RampWidth * 0.5f > stairwellHalfWidth ||
            Mathf.Abs(RampLaneB - stairwellCenterZ) + RampWidth * 0.5f > stairwellHalfWidth)
            throw new System.InvalidOperationException(
                "[SILENCE RAMP LAYOUT] Ramp lanes exceed the physical stairwell opening.");

        for (int rampIndex = 0; rampIndex < rampCenters.Length; rampIndex++)
        {
            float angle = Mathf.Atan2(rampRise, Mathf.Abs(rampRuns[rampIndex]));
            float expectedSurfaceOffset = rampThickness * 0.5f * Mathf.Cos(angle);

            // Sample the complete physical ramp, including both floor landings.
            // Sixteen intervals are dense enough to catch gaps between collision
            // geometry while remaining inexpensive during startup and CI preflight.
            for (int sample = 0; sample <= 16; sample++)
            {
                float t = sample / 16f;
                Vector3 rampCenter = rampCenters[rampIndex] +
                    new Vector3((t - 0.5f) * rampRuns[rampIndex],
                        (t - 0.5f) * rampRise, 0f);
                float expectedSurfaceY = rampCenter.y + expectedSurfaceOffset;
                Vector3 probeOrigin = new Vector3(
                    rampCenter.x, expectedSurfaceY + 0.65f, rampCenter.z);

                if (!physicsScene.Raycast(probeOrigin, Vector3.down, out RaycastHit hit, 1.0f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    throw new System.InvalidOperationException(
                        "[SILENCE PHYSICAL RAMP VALIDATION] Stair " + (rampIndex + 1) +
                        " has no physical floor support at sample " + sample + "/16: " +
                        probeOrigin + ".");
                }

                if (Mathf.Abs(hit.point.y - expectedSurfaceY) > 0.22f)
                {
                    throw new System.InvalidOperationException(
                        "[SILENCE PHYSICAL RAMP VALIDATION] Stair " + (rampIndex + 1) +
                        " has a height discontinuity at sample " + sample + "/16. Expected Y: " +
                        expectedSurfaceY.ToString("F2") + ", actual Y: " + hit.point.y.ToString("F2") +
                        ", collider: " + hit.collider.name + ".");
                }

                float slope = Vector3.Angle(hit.normal, Vector3.up);
                if (slope > maximumWalkableSlope)
                {
                    throw new System.InvalidOperationException(
                        "[SILENCE PHYSICAL RAMP VALIDATION] Stair " + (rampIndex + 1) +
                        " exceeds the player's walkable slope at sample " + sample + "/16. Slope: " +
                        slope.ToString("F1") + "°, limit: " + maximumWalkableSlope.ToString("F1") + "°.");
                }
            }
        }

        Debug.Log("[SILENCE PHYSICAL RAMP TEST] All four ramps have continuous, supported surfaces within the player's slope limit.");
    }

    private static void CreateRampNavigationLinks(NavMeshSurface surface)
    {
        // The procedural ramps are physical geometry, but voxelization can still
        // split their landing polygons on some devices. Explicit bidirectional
        // links keep the monster's route continuous without disabling validation.
        Transform linkParent = surface.transform;
        // Fallback links join the actual floor landings on either side of
        // each ramp. Their high traversal cost makes the baked physical ramp
        // the preferred route whenever the NavMesh polygons are continuous.
        AddRampNavigationLink(surface, linkParent, "NavLink 2F to 1F",
            new Vector3(-11.2f, 0.1f, RampLaneA), new Vector3(-1.0f, 4.3f, RampLaneA));
        AddRampNavigationLink(surface, linkParent, "NavLink 1F to B1",
            new Vector3(-1.0f, 4.3f, RampLaneB), new Vector3(-11.2f, 8.5f, RampLaneB));
        AddRampNavigationLink(surface, linkParent, "NavLink B1 to B2",
            new Vector3(-11.2f, 8.5f, RampLaneA), new Vector3(-1.0f, 12.7f, RampLaneA));
        AddRampNavigationLink(surface, linkParent, "NavLink B2 to B3",
            new Vector3(-1.0f, 12.7f, RampLaneB), new Vector3(-11.2f, 16.9f, RampLaneB));
    }

    private static void AddRampNavigationLink(NavMeshSurface surface, Transform parent,
        string linkName, Vector3 startProbe, Vector3 endProbe)
    {
        if (!NavMesh.SamplePosition(startProbe, out NavMeshHit startHit, 1.5f, NavMesh.AllAreas))
            throw new System.InvalidOperationException(
                "[SILENCE NAV LINK] Could not find NavMesh at " + linkName + " start: " + startProbe);
        if (!NavMesh.SamplePosition(endProbe, out NavMeshHit endHit, 1.5f, NavMesh.AllAreas))
            throw new System.InvalidOperationException(
                "[SILENCE NAV LINK] Could not find NavMesh at " + linkName + " end: " + endProbe);

        var linkObject = new GameObject(linkName);
        linkObject.transform.SetParent(parent, false);
        var link = linkObject.AddComponent<NavMeshLink>();

        // NavMeshLink property setters rebuild its internal link immediately.
        // Keep the component enabled while configuring it so each setter
        // replaces the previous instance; disabling/re-enabling here can leave
        // an orphaned duplicate link in the navigation system.
        link.agentTypeID = surface.agentTypeID;
        link.startPoint = linkObject.transform.InverseTransformPoint(startHit.position);
        link.endPoint = linkObject.transform.InverseTransformPoint(endHit.position);
        link.width = RampWidth;
        link.bidirectional = true;
        // The link is a fallback for any remaining bake seam, not a shortcut.
        // Prefer the physically walkable ramp whenever its NavMesh is continuous.
        link.costModifier = 50f;
        link.activated = true;

        var linkPath = new NavMeshPath();
        bool linkReachable = NavMesh.CalculatePath(startHit.position, endHit.position,
            NavMesh.AllAreas, linkPath) && linkPath.status == NavMeshPathStatus.PathComplete;
        if (!linkReachable)
            throw new System.InvalidOperationException(
                "[SILENCE NAV LINK] " + linkName + " was created but its endpoints are not connected. Path: " +
                linkPath.status);

        Debug.Log("[SILENCE NAV LINK] " + linkName + " connected: " +
            startHit.position + " -> " + endHit.position + " (" + linkPath.corners.Length + " corners).");
    }


    public static void ConfigurePlatformRuntime()
    {
        bool mobile = Application.isMobilePlatform;
        Application.targetFrameRate = mobile ? 60 : 120;
        QualitySettings.vSyncCount = mobile ? 0 : 1;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        if (mobile)
        {
            // First-person controls and the HUD are designed for landscape play.
            // SILENCE is locked to landscape-left. Do not re-enable runtime
            // autorotation after the Player Settings build-time lock.
            Screen.autorotateToLandscapeLeft = false;
            Screen.autorotateToLandscapeRight = false;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.orientation = ScreenOrientation.LandscapeLeft;

            // Avoid expensive full-resolution rendering on high-density phones.
            float scale = Mathf.Clamp(Screen.dpi > 0f ? 220f / Screen.dpi : 1f, 0.72f, 1f);
            ScalableBufferManager.ResizeBuffers(scale, scale);
        }
    }

    public static void BuildAtrium(Transform root)
    {
        var concrete = MakeMaterial(new Color(0.25f, 0.27f, 0.28f), 0.82f);
        var dark = MakeMaterial(new Color(0.075f, 0.085f, 0.09f), 0.92f);
        var rail = MakeMaterial(new Color(0.16f, 0.18f, 0.19f), 0.65f);

        // Four floor wings leave a real central void on every level.
        for (int floor = 0; floor < 5; floor++)
        {
            float y = floor * 4.2f;
            CreateBlock("North floor", new Vector3(0, y - 0.25f, 8.5f), new Vector3(22, 0.5f, 7), concrete, root);

            if (floor == 0)
            {
                CreateBlock("South floor", new Vector3(0, y - 0.25f, -8.5f),
                    new Vector3(22, 0.5f, 7), concrete, root);
                // Extend the lower stair landing to the outer wall and overlap
                // the main south floor enough to survive NavMesh agent-radius erosion.
                CreateBlock("South floor west lower landing", new Vector3(-10.5f, y - 0.25f, -7f),
                    new Vector3(3f, 0.5f, 3.4f), concrete, root);
                // The switchback ramp blocks the direct floor-level overlap
                // between this landing and the south-west corner connector.
                // Add a low-floor bypass on the west/south side of the ramp,
                // overlapping both walkable surfaces for a continuous NavMesh.
                CreateBlock("South floor west bypass connector", new Vector3(-10f, y - 0.25f, -9.25f),
                    new Vector3(4f, 0.5f, 4.5f), concrete, root);
            }
            else
            {
                // The switchback stairwell occupies the south-west wing. A
                // single full-width slab here would become a ceiling over the
                // ramp and physically seal the route between floors. Split the
                // upper-floor slab around a real opening while preserving
                // walkable south, east and west landings around the opening.
                CreateBlock("South floor south landing", new Vector3(-0.5f, y - 0.25f, -10.35f),
                    new Vector3(23f, 0.5f, 3.3f), concrete, root);
                // Start the upper landing at the ramp endpoint. Extending it
                // westward would overlap the rising ramp and reduce player headroom.
                CreateBlock("South floor east landing", new Vector3(4.5f, y - 0.25f, -7f),
                    new Vector3(13f, 0.5f, 3.4f), concrete, root);
                CreateBlock("South floor west landing", new Vector3(-11f, y - 0.25f, -7f),
                    new Vector3(2f, 0.5f, 3.4f), concrete, root);
                CreateBlock("South floor north-west connector", new Vector3(-8.5f, y - 0.25f, -5.15f),
                    new Vector3(7f, 0.5f, 0.3f), concrete, root);
                CreateBlock("South floor north-east connector", new Vector3(8f, y - 0.25f, -5.15f),
                    new Vector3(6f, 0.5f, 0.3f), concrete, root);
            }

            CreateBlock("East floor", new Vector3(8.5f, y - 0.25f, 0), new Vector3(7, 0.5f, 10), concrete, root);
            CreateBlock("West floor", new Vector3(-8.5f, y - 0.25f, 0), new Vector3(7, 0.5f, 10), concrete, root);

            // Solid perimeter walls are part of the physics/NavMesh bake.
            CreateBlock("North perimeter collision wall", new Vector3(0f, y + 2.1f, 12f),
                new Vector3(22f, 4.2f, 0.28f), dark, root);
            CreateBlock("South perimeter collision wall", new Vector3(0f, y + 2.1f, -12f),
                new Vector3(22f, 4.2f, 0.28f), dark, root);
            CreateBlock("East perimeter collision wall", new Vector3(12f, y + 2.1f, 0f),
                new Vector3(0.28f, 4.2f, 24f), dark, root);
            CreateBlock("West perimeter collision wall", new Vector3(-12f, y + 2.1f, 0f),
                new Vector3(0.28f, 4.2f, 24f), dark, root);
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                // This corner piece would refill the stairwell opening on all
                // upper floors. The lower floor remains solid as the stair base.
                if (floor > 0 && sx < 0f && sz < 0f) continue;
                CreateBlock("Corner connector", new Vector3(sx * 7.5f, y - 0.25f, sz * 7.5f),
                    new Vector3(6, 0.5f, 6), concrete, root);
            }

            if (floor < 2)
                BuildWardPartitions(y, dark, root);

            // Low perimeter rails and atrium guard rails.
            CreateBlock("Atrium guard north", new Vector3(0, y + 0.55f, 4.9f), new Vector3(8, 1.1f, 0.16f), rail, root);
            CreateBlock("Atrium guard south", new Vector3(0, y + 0.55f, -4.9f), new Vector3(8, 1.1f, 0.16f), rail, root);
            CreateBlock("Atrium guard east", new Vector3(4.9f, y + 0.55f, 0), new Vector3(0.16f, 1.1f, 9.8f), rail, root);
            CreateBlock("Atrium guard west", new Vector3(-4.9f, y + 0.55f, 0), new Vector3(0.16f, 1.1f, 9.8f), rail, root);
        }

        // Continuous walkable ramp collision. Decorative treads align flush
        // with the ramp surface and are excluded from the NavMesh bake.
        // Keep ramp endpoints flush with the floor landings. Explicit NavMeshLinks
        // bridge any voxelization seam without extending an upper slab over the ramp.
        // Alternate between two separated lanes so each flight has full player
        // headroom while the intermediate floor landings join the lanes.
        BuildRamp(new Vector3(-6.0f, 1.945f, RampLaneA), 8.0f, 4.2f, RampWidth, concrete, dark, rail, root);
        BuildRamp(new Vector3(-6.0f, 6.145f, RampLaneB), -8.0f, 4.2f, RampWidth, concrete, dark, rail, root);
        BuildRamp(new Vector3(-6.0f, 10.345f, RampLaneA), 8.0f, 4.2f, RampWidth, concrete, dark, rail, root);
        BuildRamp(new Vector3(-6.0f, 14.545f, RampLaneB), -8.0f, 4.2f, RampWidth, concrete, dark, rail, root);

        // Simple structural columns help judge scale and sight lines.
        for (int floor = 0; floor < 5; floor++)
        {
            float y = floor * 4.2f + 1.8f;
            foreach (float x in new[] { -11f, 11f })
            foreach (float z in new[] { -11f, 11f })
                CreateBlock("Structural column", new Vector3(x, y, z), new Vector3(0.65f, 3.6f, 0.65f), dark, root);
        }

        ValidateRampHeadroom(root.gameObject.scene.GetPhysicsScene());
    }

    public static void ValidatePhysicalRampClearance(PhysicsScene physicsScene)
    {
        ValidateRampHeadroom(physicsScene);
    }

    private static void ValidateRampHeadroom(PhysicsScene physicsScene)
    {
        if (!physicsScene.IsValid())
            throw new System.InvalidOperationException("Ramp headroom validation requires the root scene's valid PhysicsScene.");
        // The player is 1.8m tall. Check the physical route itself, not just
        // NavMesh connectivity, so an upper-floor slab cannot silently seal
        // the ramp while the monster still receives a navigation link.
        Physics.SyncTransforms();
        Vector3[] rampCenters =
        {
            new Vector3(-6f, 1.945f, RampLaneA),
            new Vector3(-6f, 6.145f, RampLaneB),
            new Vector3(-6f, 10.345f, RampLaneA),
            new Vector3(-6f, 14.545f, RampLaneB)
        };
        float[] rampRuns = { 8f, -8f, 8f, -8f };

        for (int rampIndex = 0; rampIndex < rampCenters.Length; rampIndex++)
        {
            for (int sample = 1; sample <= 9; sample++)
            {
                float t = sample / 10f;
                Vector3 center = rampCenters[rampIndex];
                Vector3 probe = new Vector3(
                    center.x + (t - 0.5f) * rampRuns[rampIndex],
                    center.y + (t - 0.5f) * 4.2f + 0.2f,
                    center.z);

                if (physicsScene.Raycast(probe, Vector3.up, out RaycastHit hit, 1.85f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    hit.distance < 1.8f)
                {
                    throw new System.InvalidOperationException(
                        "[SILENCE RAMP VALIDATION] Stair " + (rampIndex + 1) +
                        " has less than 1.8m of player headroom at " + probe +
                        ". Obstruction: " + hit.collider.name + " (" +
                        hit.distance.ToString("F2") + "m).");
                }
            }
        }

        Debug.Log("[SILENCE RAMP TEST] All four physical ramps have at least 1.8m headroom.");
    }


    private static void BuildWardPartitions(float floorY, Material material, Transform root)
    {
        // The upper two levels use ward-like rooms around a continuous corridor.
        // Door gaps remain wide enough for the player and NavMeshAgent.
        float centerY = floorY + 2.1f;
        // Keep the north-side ward rooms, but leave full-width passages at
        // the northwest and northeast corner connectors. Without these doors,
        // the rooms are sealed off from the connected floor circulation.
        CreateBlock("Ward north partition A west", new Vector3(-9.85f, centerY, 6.2f),
            new Vector3(2.3f, 4.2f, 0.2f), material, root);
        CreateBlock("Ward north partition A east", new Vector3(-4.65f, centerY, 6.2f),
            new Vector3(3.3f, 4.2f, 0.2f), material, root);
        CreateBlock("Ward north partition B", new Vector3(1f, centerY, 6.2f),
            new Vector3(4f, 4.2f, 0.2f), material, root);
        CreateBlock("Ward north partition C west", new Vector3(5.65f, centerY, 6.2f),
            new Vector3(1.3f, 4.2f, 0.2f), material, root);
        CreateBlock("Ward north partition C east", new Vector3(9.85f, centerY, 6.2f),
            new Vector3(2.3f, 4.2f, 0.2f), material, root);

        CreateBlock("Ward east partition A", new Vector3(6.2f, centerY, -3.25f),
            new Vector3(0.2f, 4.2f, 3.5f), material, root);
        CreateBlock("Ward east partition B", new Vector3(6.2f, centerY, 3.25f),
            new Vector3(0.2f, 4.2f, 3.5f), material, root);
        CreateBlock("Ward west partition A", new Vector3(-6.2f, centerY, -3.25f),
            new Vector3(0.2f, 4.2f, 3.5f), material, root);
        CreateBlock("Ward west partition B", new Vector3(-6.2f, centerY, 3.25f),
            new Vector3(0.2f, 4.2f, 3.5f), material, root);

        // Preserve the southwest stair opening and add a southeast doorway
        // so the east ward and its recharge stations remain reachable.
        CreateBlock("Ward south partition west", new Vector3(2.525f, centerY, -5.2f),
            new Vector3(9.55f, 4.2f, 0.2f), material, root);
        CreateBlock("Ward south partition east", new Vector3(10.35f, centerY, -5.2f),
            new Vector3(1.3f, 4.2f, 0.2f), material, root);

        // Door lintels define entrances without closing the openings.
        CreateBlock("Ward north doorway lintel A", new Vector3(-2f, floorY + 3.35f, 6.2f),
            new Vector3(2f, 0.35f, 0.24f), material, root);
        CreateBlock("Ward north doorway lintel B", new Vector3(4f, floorY + 3.35f, 6.2f),
            new Vector3(2f, 0.35f, 0.24f), material, root);
        CreateBlock("Ward northwest connector lintel", new Vector3(-7.5f, floorY + 3.35f, 6.2f),
            new Vector3(2.4f, 0.35f, 0.24f), material, root);
        CreateBlock("Ward northeast connector lintel", new Vector3(7.5f, floorY + 3.35f, 6.2f),
            new Vector3(2.4f, 0.35f, 0.24f), material, root);
        CreateBlock("Ward southeast connector lintel", new Vector3(8.5f, floorY + 3.35f, -5.2f),
            new Vector3(2.4f, 0.35f, 0.24f), material, root);
        CreateBlock("Ward east doorway lintel", new Vector3(6.2f, floorY + 3.35f, 0f),
            new Vector3(0.24f, 0.35f, 3f), material, root);
        CreateBlock("Ward west doorway lintel", new Vector3(-6.2f, floorY + 3.35f, 0f),
            new Vector3(0.24f, 0.35f, 3f), material, root);
    }

    private static void BuildRamp(Vector3 center, float run, float rise, float width,
        Material rampMat, Material treadMat, Material railMat, Transform root)
    {
        float length = Mathf.Sqrt(run * run + rise * rise);
        float angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
        var ramp = CreateBlock("Continuous ramp collision", center, new Vector3(length, 0.35f, width), rampMat, root);
        ramp.transform.rotation = Quaternion.Euler(0, 0, angle);

        int steps = 18;
        for (int i = 0; i < steps; i++)
        {
            float t = (i + 0.5f) / steps - 0.5f;
            var tread = CreateBlock("Visual stair tread", center + new Vector3(t * run, t * rise + 0.067f, 0),
                new Vector3(Mathf.Abs(run) / steps + 0.08f, 0.18f, width), treadMat, root);
            var treadCollider = tread.GetComponent<Collider>();
            if (treadCollider != null) treadCollider.enabled = false;
        }

        // Continuous handrails follow the same rise/run as the ramp. Vertical
        // posts are spaced along both sides so the stair route reads clearly.
        float railOffsetZ = width * 0.5f + 0.12f;
        for (int side = -1; side <= 1; side += 2)
        {
            var handrail = CreateBlock("Stair handrail", center + new Vector3(0f, 1.107f, side * railOffsetZ),
                new Vector3(length, 0.12f, 0.12f), railMat, root);
            handrail.transform.rotation = Quaternion.Euler(0f, 0f, angle);

            for (int post = 0; post <= 5; post++)
            {
                float t = post / 5f - 0.5f;
                CreateBlock("Stair handrail support", center + new Vector3(t * run,
                    t * rise + 0.632f, side * railOffsetZ),
                    new Vector3(0.12f, 0.95f, 0.12f), railMat, root);
            }
        }
    }


    public static void BuildHospitalDressing(Transform root)
    {
        var wall = MakeMaterial(new Color(0.34f, 0.37f, 0.38f), 0.88f);
        var wallAccent = MakeMaterial(new Color(0.12f, 0.19f, 0.21f), 0.72f);
        var tile = MakeMaterial(new Color(0.48f, 0.50f, 0.49f), 0.48f);
        var metal = MakeMaterial(new Color(0.22f, 0.25f, 0.27f), 0.28f);
        var mattress = MakeMaterial(new Color(0.66f, 0.68f, 0.65f), 0.94f);
        var sheet = MakeMaterial(new Color(0.36f, 0.43f, 0.44f), 0.9f);
        var glass = MakeMaterial(new Color(0.12f, 0.23f, 0.26f), 0.18f);
        var warning = MakeEmissiveMaterial(new Color(0.42f, 0.055f, 0.035f),
            new Color(1f, 0.035f, 0.018f), 1.25f, 0.55f);
        var lightMat = MakeEmissiveMaterial(new Color(0.72f, 0.78f, 0.76f),
            new Color(0.55f, 0.72f, 0.78f), 0.38f, 0.2f);
        var industrial = MakeMaterial(new Color(0.19f, 0.22f, 0.22f), 0.32f);
        var wetMetal = MakeMaterial(new Color(0.12f, 0.23f, 0.25f), 0.12f);
        var basement = MakeMaterial(new Color(0.055f, 0.075f, 0.085f), 0.18f);

        for (int floor = 0; floor < 5; floor++)
        {
            float y = floor * 4.2f;
            Material wallMaterial = floor < 2 ? wall : floor == 2 ? industrial : floor == 3 ? wetMetal : basement;
            Material accentMaterial = floor < 2 ? wallAccent : floor == 2 ? metal : floor == 3 ? glass : industrial;

            // Enclose each level as a hospital floor while leaving the central
            // atrium completely open between floors.
            CreateVisualBlock("Hospital outer north wall finish", new Vector3(0, y + 2.1f, 11.82f),
                new Vector3(22f, 4.2f, 0.06f), wallMaterial, root);
            CreateVisualBlock("Hospital outer south wall finish", new Vector3(0, y + 2.1f, -11.82f),
                new Vector3(22f, 4.2f, 0.06f), wallMaterial, root);
            CreateVisualBlock("Hospital outer east wall finish", new Vector3(11.82f, y + 2.1f, 0),
                new Vector3(0.06f, 4.2f, 24f), wallMaterial, root);
            CreateVisualBlock("Hospital outer west wall finish", new Vector3(-11.82f, y + 2.1f, 0),
                new Vector3(0.06f, 4.2f, 24f), wallMaterial, root);

            // Dark wall protection strips and repeated ceiling fixtures establish
            // a recognizable institutional scale without adding NavMesh blockers.
            CreateVisualBlock("Wall protection strip north", new Vector3(0, y + 0.82f, 11.82f),
                new Vector3(21.5f, 0.22f, 0.08f), accentMaterial, root);
            CreateVisualBlock("Wall protection strip south", new Vector3(0, y + 0.82f, -11.82f),
                new Vector3(21.5f, 0.22f, 0.08f), accentMaterial, root);

            for (int x = -1; x <= 1; x++)
            {
                Vector3 fixturePos = new Vector3(x * 6.2f, y + 3.88f, 0f);
                CreateVisualBlock("Recessed ceiling light", fixturePos,
                    new Vector3(2.2f, 0.08f, 0.34f), lightMat, root);
            }

            if (floor < 2)
            {
                // Imported room-scale set pieces complement the procedural ward geometry.
                TryPlaceResource("Silence/Environment/HospitalWard", "Imported hospital ward module",
                    new Vector3(0f, y, 8.5f), Quaternion.identity, 0.2f, root);
                TryPlaceResource("Silence/Environment/OperatingTheatre", "Imported operating theatre module",
                    new Vector3(8.5f, y, -8.5f), Quaternion.Euler(0f, 180f, 0f), 0.18f, root);

                // Hospital wards and observation/service areas.
                BuildWardBed(new Vector3(6.7f, y, 8.1f), 0f, metal, mattress, sheet, root);
                BuildWardBed(new Vector3(-6.7f, y, 8.1f), 0f, metal, mattress, sheet, root);
                // The south-west bed position overlaps the stair approach on
                // the two lowest floors. Keep it in the solid west ward on both
                // levels so the route around the switchback ramp remains open.
                Vector3 southWestBedPosition = floor <= 1
                    ? new Vector3(-9.5f, y, -3f)
                    : new Vector3(-6.7f, y, -8.1f);
                BuildWardBed(southWestBedPosition, 0f, metal, mattress, sheet, root);
                BuildWardBed(new Vector3(6.7f, y, -8.1f), 180f, metal, mattress, sheet, root);
                CreateVisualBlock("Observation window", new Vector3(11.78f, y + 2.35f, 3.1f),
                    new Vector3(0.06f, 1.15f, 2.6f), glass, root);
                CreateStaticObstacleBlock("Medical supply cabinet", new Vector3(9.8f, y + 0.95f, 2.4f),
                    new Vector3(0.75f, 1.9f, 0.55f), wallAccent, root);
                CreateStaticObstacleBlock("Nurses station counter", new Vector3(8.0f, y + 0.525f, -1.8f),
                    new Vector3(3.1f, 1.05f, 1.0f), tile, root);
                CreateVisualBlock("Nurses station monitor", new Vector3(8.0f, y + 1.45f, -1.65f),
                    new Vector3(0.72f, 0.58f, 0.12f), metal, root);
                TryPlaceResource("Silence/Props/Wheelchair", "Imported wheelchair",
                    new Vector3(-8.5f, y, 3.6f), Quaternion.Euler(0f, 25f, 0f), 0.48f, root);
                TryPlaceResource("Silence/Props/IVStand", "Imported IV stand",
                    new Vector3(8.8f, y, 6.2f), Quaternion.identity, 0.5f, root);
                TryPlaceResource("Silence/Props/InstrumentTrolley", "Imported instrument trolley",
                    new Vector3(8.5f, y, -8.4f), Quaternion.Euler(0f, 90f, 0f), 0.48f, root);
                TryPlaceResource("Silence/Props/PrivacyScreen", "Imported privacy screen",
                    new Vector3(-8.4f, y, 8.5f), Quaternion.identity, 0.42f, root);
            }
            else if (floor == 2)
            {
                // Abandoned production floor.
                TryPlaceResource("Silence/Environment/FactoryHall", "Imported factory hall module",
                    new Vector3(0f, y, 8.5f), Quaternion.identity, 0.2f, root);
                bool hasCnc = TryPlaceResource("Silence/Props/CNCMachine", "Imported CNC machine",
                    new Vector3(7.5f, y, 8.2f), Quaternion.identity, 0.42f, root);
                if (!hasCnc)
                {
                    CreateStaticObstacleBlock("Factory machine base", new Vector3(7.5f, y + 0.8f, 8.2f),
                        new Vector3(2.6f, 1.6f, 2.4f), industrial, root);
                    CreateVisualBlock("Factory machine housing", new Vector3(7.5f, y + 2.0f, 8.2f),
                        new Vector3(2.0f, 1.0f, 1.8f), metal, root);
                }
                TryPlaceResource("Silence/Props/RobotArm", "Imported industrial robot arm",
                    new Vector3(-8.5f, y, 8.2f), Quaternion.Euler(0f, 90f, 0f), 0.42f, root);
                CreateStaticObstacleBlock("Industrial control console", new Vector3(9.2f, y + 0.85f, -7.8f),
                    new Vector3(1.5f, 1.7f, 0.65f), accentMaterial, root);
                if (!TryPlaceResource("Silence/Props/SteamPipeRun", "Imported steam pipe run",
                    new Vector3(-7.8f, y + 2.8f, 8.0f), Quaternion.identity, 0.42f, root))
                    CreateVisualBlock("Overhead industrial pipe", new Vector3(-7.8f, y + 3.55f, 8.0f),
                        new Vector3(0.35f, 0.35f, 7.0f), metal, root);
                CreateStaticObstacleBlock("Factory storage rack", new Vector3(-8.5f, y + 1.5f, -2.5f),
                    new Vector3(2.8f, 3.0f, 0.55f), industrial, root);
            }
            else if (floor == 3)
            {
                // Flooded maintenance level: reflective puddle strips and exposed pipes.
                CreateVisualBlock("Flooded floor channel", new Vector3(8.5f, y + 0.035f, 0f),
                    new Vector3(5.2f, 0.06f, 8.5f), wetMetal, root);
                CreateVisualBlock("Flooded floor channel west", new Vector3(-8.5f, y + 0.035f, 0f),
                    new Vector3(5.2f, 0.06f, 8.5f), wetMetal, root);
                CreateVisualBlock("Exposed water pipe", new Vector3(11.65f, y + 2.5f, -4.0f),
                    new Vector3(0.18f, 0.18f, 8.0f), metal, root);
                CreateStaticObstacleBlock("Water control valve", new Vector3(-8.5f, y + 0.9f, 8.2f),
                    new Vector3(1.1f, 1.8f, 0.8f), accentMaterial, root);
                TryPlaceResource("Silence/Environment/SewerStraight", "Imported sewer tunnel section",
                    new Vector3(8.5f, y, 0f), Quaternion.Euler(0f, 90f, 0f), 0.38f, root);
            }
            else
            {
                // Deep utility basement with server racks and electrical cabinets.
                for (int rack = 0; rack < 3; rack++)
                {
                    float z = -8.5f + rack * 3.2f;
                    CreateStaticObstacleBlock("Basement server rack", new Vector3(8.5f, y + 1.5f, z),
                        new Vector3(1.0f, 3.0f, 0.8f), basement, root);
                    CreateVisualBlock("Server status panel", new Vector3(7.95f, y + 1.8f, z),
                        new Vector3(0.06f, 0.55f, 0.45f), warning, root);
                }
                CreateStaticObstacleBlock("Basement electrical cabinet", new Vector3(-8.5f, y + 1.5f, 8.2f),
                    new Vector3(1.6f, 3.0f, 0.8f), industrial, root);
                CreateVisualBlock("Cable tray", new Vector3(0f, y + 3.72f, 8.5f),
                    new Vector3(18f, 0.16f, 0.42f), metal, root);
                TryPlaceResource("Silence/Environment/ServerRoom", "Imported server room module",
                    new Vector3(0f, y, 8.5f), Quaternion.identity, 0.28f, root);
            }

            // A red emergency indicator anchors each level visually.
            CreateVisualBlock("Emergency indicator", new Vector3(-11.72f, y + 3.35f, -2.5f),
                new Vector3(0.08f, 0.28f, 0.75f), warning, root);

            AddHospitalLight(new Vector3(-7.5f, y + 3.45f, 7.5f), 1.35f, 9f, root);
            AddHospitalLight(new Vector3(7.5f, y + 3.45f, 7.5f), 1.25f, 9f, root);
            AddHospitalLight(new Vector3(7.5f, y + 3.45f, -7.5f), 1.15f, 8f, root,
                floor == 1 || floor == 3 || floor == 4);
        }

        AddFloorMoodVolume(root, "B2 Flooded Maintenance Atmosphere", 12.6f,
            new Color(0.78f, 0.9f, 1f, 1f), -0.12f, -18f);
        AddFloorMoodVolume(root, "B3 Deep Basement Atmosphere", 16.8f,
            new Color(0.78f, 0.86f, 0.82f, 1f), -0.34f, -24f);

        // A visible vertical core at the atrium edge makes each floor read as
        // part of one continuous building rather than disconnected arenas.
        for (int floor = 0; floor < 5; floor++)
        {
            float y = floor * 4.2f;
            CreateVisualBlock("Atrium level marker panel", new Vector3(0f, y + 1.9f, 4.72f),
                new Vector3(2.2f, 2.5f, 0.12f), wallAccent, root);
        }
    }

    private static void BuildWardBed(Vector3 floorPosition, float yaw, Material frame,
        Material mattress, Material sheet, Transform root)
    {
        GameObject importedBed = Resources.Load<GameObject>("Silence/Props/HospitalBed");
        if (importedBed != null)
        {
            var bedInstance = Object.Instantiate(importedBed, floorPosition, Quaternion.Euler(0f, yaw, 0f), root);
            bedInstance.name = "Imported hospital bed";
            bedInstance.transform.localScale = Vector3.one * 0.55f;
            foreach (var importedCollider in bedInstance.GetComponentsInChildren<Collider>(true))
                importedCollider.enabled = false;

            // Keep the collision/navigation bounds independent of the model's
            // imported pivot and scale so both imported and fallback beds match.
            var importedBedObstacleObject = new GameObject("Imported bed navigation obstacle");
            importedBedObstacleObject.transform.SetParent(root);
            importedBedObstacleObject.transform.position = floorPosition + Vector3.up * 0.55f;
            var importedObstacle = importedBedObstacleObject.AddComponent<NavMeshObstacle>();
            importedObstacle.shape = NavMeshObstacleShape.Box;
            importedObstacle.size = new Vector3(1.25f, 1.1f, 2.3f);
            importedObstacle.carving = true;
            AddNotWalkableNavMeshModifierVolume(importedObstacle);
            var importedBedCollider = importedBedObstacleObject.AddComponent<BoxCollider>();
            importedBedCollider.size = new Vector3(1.25f, 1.1f, 2.3f);
            return;
        }

        var bedObstacleObject = new GameObject("Hospital bed navigation obstacle");
        bedObstacleObject.transform.SetParent(root);
        bedObstacleObject.transform.position = floorPosition + Vector3.up * 0.55f;
        var bedObstacle = bedObstacleObject.AddComponent<NavMeshObstacle>();
        bedObstacle.shape = NavMeshObstacleShape.Box;
        bedObstacle.size = new Vector3(1.25f, 1.1f, 2.3f);
        bedObstacle.carving = true;
        AddNotWalkableNavMeshModifierVolume(bedObstacle);
        var fallbackBedCollider = bedObstacleObject.AddComponent<BoxCollider>();
        fallbackBedCollider.size = new Vector3(1.25f, 1.1f, 2.3f);

        Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
        Vector3 right = rotation * Vector3.right;
        Vector3 forward = rotation * Vector3.forward;

        CreateVisualBlock("Hospital bed frame", floorPosition + Vector3.up * 0.28f,
            new Vector3(1.12f, 0.16f, 2.25f), frame, root).transform.rotation = rotation;
        CreateVisualBlock("Hospital mattress", floorPosition + Vector3.up * 0.48f,
            new Vector3(1.02f, 0.22f, 2.12f), mattress, root).transform.rotation = rotation;
        CreateVisualBlock("Folded hospital sheet", floorPosition + Vector3.up * 0.61f + forward * 0.18f,
            new Vector3(0.96f, 0.055f, 1.25f), sheet, root).transform.rotation = rotation;
        CreateVisualBlock("Hospital pillow", floorPosition + Vector3.up * 0.63f - forward * 0.76f,
            new Vector3(0.68f, 0.12f, 0.38f), mattress, root).transform.rotation = rotation;
        CreateVisualBlock("Bed headboard", floorPosition + Vector3.up * 0.72f - forward * 1.13f,
            new Vector3(1.16f, 0.9f, 0.12f), frame, root).transform.rotation = rotation;

        for (int side = -1; side <= 1; side += 2)
        {
            CreateVisualBlock("Bed support leg", floorPosition + Vector3.up * 0.14f + right * (0.43f * side) + forward * 0.82f,
                new Vector3(0.09f, 0.28f, 0.09f), frame, root);
            CreateVisualBlock("Bed rail", floorPosition + Vector3.up * 0.78f + right * (0.53f * side),
                new Vector3(0.07f, 0.12f, 1.6f), frame, root).transform.rotation = rotation;
        }

        CreateVisualBlock("Bedside cabinet", floorPosition + Vector3.up * 0.42f + right * 0.95f,
            new Vector3(0.52f, 0.82f, 0.58f), frame, root).transform.rotation = rotation;
    }

    private static void AddFloorMoodVolume(Transform root, string name, float floorY,
        Color tint, float exposure, float saturation)
    {
        var volumeObject = new GameObject(name);
        volumeObject.transform.SetParent(root);
        volumeObject.transform.position = new Vector3(0f, floorY + 2.1f, 0f);

        var bounds = volumeObject.AddComponent<BoxCollider>();
        bounds.isTrigger = true;
        bounds.size = new Vector3(24f, 4.2f, 24f);

        var volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = false;
        volume.priority = 1f;
        volume.weight = 0.72f;
        volume.blendDistance = 1.4f;

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        if (runtimeAssetOwner != null) runtimeAssetOwner.Register(profile);
        volume.sharedProfile = profile;
        var adjustments = profile.Add<ColorAdjustments>(true);
        adjustments.colorFilter.overrideState = true;
        adjustments.colorFilter.value = tint;
        adjustments.postExposure.overrideState = true;
        adjustments.postExposure.value = exposure;
        adjustments.saturation.overrideState = true;
        adjustments.saturation.value = saturation;
    }

    private static void AddHospitalLight(Vector3 position, float intensity, float range, Transform root, bool flicker = false)
    {
        bool mobile = Application.isMobilePlatform;
        if (mobile && position.x > 0f) return;

        var lightObject = new GameObject("Hospital ceiling point light");
        lightObject.transform.SetParent(root);
        lightObject.transform.position = position;
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.72f, 0.82f, 0.82f);
        light.intensity = mobile ? intensity * 0.78f : intensity;
        light.range = mobile ? range * 0.82f : range;
        light.shadows = LightShadows.None;
        if (flicker && !mobile) lightObject.AddComponent<SilencePrototypeLightFlicker>();
    }


    private static bool TryPlaceResource(string resourcePath, string objectName,
        Vector3 position, Quaternion rotation, float uniformScale, Transform parent)
    {
        GameObject prefab = Resources.Load<GameObject>(resourcePath);
        if (prefab == null) return false;

        var instance = Object.Instantiate(prefab, parent);
        instance.name = objectName;
        instance.transform.position = position;
        instance.transform.rotation = rotation;
        instance.transform.localScale = Vector3.one * uniformScale;

        // Imported GLB objects are visual-only. Their explicit proxy obstacles
        // below are the sole collision source for props that need blocking;
        // disable prefab colliders to avoid unbaked, duplicate runtime blockers.
        foreach (var importedCollider in instance.GetComponentsInChildren<Collider>(true))
            importedCollider.enabled = false;

        AddStaticPropCollision(resourcePath, position, rotation, parent);
        return true;
    }

    private static void AddStaticPropCollision(string resourcePath, Vector3 position,
        Quaternion rotation, Transform parent)
    {
        Vector3 size;
        if (resourcePath == "Silence/Props/Wheelchair")
            size = new Vector3(0.85f, 1.25f, 0.85f);
        else if (resourcePath == "Silence/Props/IVStand")
            size = new Vector3(0.38f, 1.75f, 0.38f);
        else if (resourcePath == "Silence/Props/InstrumentTrolley")
            size = new Vector3(0.95f, 1.2f, 0.72f);
        else if (resourcePath == "Silence/Props/PrivacyScreen")
            size = new Vector3(1.45f, 1.8f, 0.28f);
        else if (resourcePath == "Silence/Props/CNCMachine")
            size = new Vector3(2.5f, 1.8f, 2.2f);
        else if (resourcePath == "Silence/Props/RobotArm")
            size = new Vector3(1.45f, 1.8f, 1.45f);
        else
            return;

        var obstacleObject = new GameObject("Static prop collision · " + resourcePath);
        obstacleObject.transform.SetParent(parent);
        obstacleObject.transform.position = position + Vector3.up * (size.y * 0.5f);
        obstacleObject.transform.rotation = rotation;

        var collider = obstacleObject.AddComponent<BoxCollider>();
        collider.size = size;

        var obstacle = obstacleObject.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = size;
        obstacle.carving = true;
        AddNotWalkableNavMeshModifierVolume(obstacle);
    }

    private static void AddNotWalkableNavMeshModifierVolume(NavMeshObstacle obstacle)
    {
        // Runtime NavMesh is baked before these obstacles are created and uses
        // NavMeshObstacle carving. The editor smoke test creates dressing first,
        // so add equivalent bake-only volumes to prevent false-positive paths.
        if (Application.isPlaying) return;
        if (obstacle == null || obstacle.shape != NavMeshObstacleShape.Box)
            throw new InvalidOperationException("SILENCE: Expected a configured box NavMeshObstacle.");

        int notWalkableArea = NavMesh.GetAreaFromName("Not Walkable");
        float scaleY = Mathf.Abs(obstacle.transform.lossyScale.y);
        if (notWalkableArea < 0 || scaleY < 0.0001f)
            throw new InvalidOperationException("SILENCE: Cannot configure obstacle NavMesh modifier volume.");

        var volume = obstacle.gameObject.AddComponent<NavMeshModifierVolume>();
        volume.area = notWalkableArea;
        volume.center = obstacle.center;
        volume.size = obstacle.size + new Vector3(0f, 0.2f / scaleY, 0f);
    }

    private static GameObject CreateStaticObstacleBlock(string name, Vector3 position,
        Vector3 scale, Material material, Transform parent)
    {
        var block = CreateBlock(name, position, scale, material, parent);
        var obstacle = block.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = Vector3.one;
        obstacle.carving = true;
        AddNotWalkableNavMeshModifierVolume(obstacle);
        return block;
    }

    private static GameObject CreateVisualBlock(string name, Vector3 position, Vector3 scale,
        Material material, Transform parent)
    {
        var block = CreateBlock(name, position, scale, material, parent);
        var collider = block.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
        return block;
    }

    public static AsyncOperation BeginRuntimeNavigation(Transform root, out NavMeshSurface surface)
    {
        surface = root.gameObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

        // Build asynchronously so the main menu can remain responsive while
        // the navigation data is generated on mobile devices.
        var data = new NavMeshData(surface.agentTypeID);
        surface.navMeshData = data;
        return surface.UpdateNavMesh(data);
    }

    public static void ValidateRuntimeNavigation()
    {
        ValidateFloorConnectivity();
        ValidateObjectiveConnectivity();

        var agents = Object.FindObjectsByType<NavMeshAgent>();
        foreach (var agent in agents)
        {
            if (agent != null && !agent.isOnNavMesh)
                Debug.LogWarning("[SILENCE NAV TEST] Agent is not attached to the baked NavMesh: " + agent.name);
        }

        GameObject player = GameObject.Find("Player");
        if (player == null)
            Debug.LogWarning("[SILENCE RUNTIME TEST] Player root is missing.");
        else
        {
            if (player.GetComponent<CharacterController>() == null ||
                player.GetComponent<SilencePrototypePlayerController>() == null ||
                player.GetComponent<SilencePrototypeSensor>() == null ||
                player.GetComponent<SilencePrototypeInteraction>() == null ||
                player.GetComponentInChildren<Camera>() == null)
                Debug.LogWarning("[SILENCE RUNTIME TEST] Player is missing a required movement, sensor, interaction or camera component.");
        }

        GameObject monster = GameObject.Find("Monster - AI Greybox");
        if (monster == null || monster.GetComponent<NavMeshAgent>() == null ||
            monster.GetComponent<SilencePrototypeMonsterAI>() == null)
            Debug.LogWarning("[SILENCE RUNTIME TEST] Monster AI or NavMeshAgent is missing.");

        if (Object.FindAnyObjectByType<SilencePrototypeApplicationLifecycle>() == null)
            Debug.LogWarning("[SILENCE RUNTIME TEST] Application lifecycle pause handler is missing.");

        int objectiveCount = Object.FindObjectsByType<SilencePrototypeInteractable>().Length;
        if (objectiveCount != 2)
            Debug.LogWarning("[SILENCE RUNTIME TEST] Expected 2 objective interactables, found " + objectiveCount + ".");

        int rechargeCount = Object.FindObjectsByType<SilencePrototypeRechargeStation>().Length;
        if (rechargeCount != 5)
            Debug.LogWarning("[SILENCE RUNTIME TEST] Expected 5 recharge stations, found " + rechargeCount + ".");
    }

    public static void ValidateObjectiveConnectivity()
    {
        Vector3 startPoint = new Vector3(0f, 4.3f, -7.0f);
        Vector3[] objectivePoints =
        {
            new Vector3(0f, 12.7f, -9.5f),
            new Vector3(0f, 8.5f, -8.5f),
            new Vector3(0f, 16.9f, -7.1f)
        };
        string[] objectiveNames = { "B2 access card", "B1 power panel", "B3 exit" };

        if (!NavMesh.SamplePosition(startPoint, out NavMeshHit start, 2f, NavMesh.AllAreas))
            throw new System.InvalidOperationException(
                "[SILENCE OBJECTIVE NAV VALIDATION] Could not sample the 1F start point.");

        for (int i = 0; i < objectivePoints.Length; i++)
        {
            if (!NavMesh.SamplePosition(objectivePoints[i], out NavMeshHit destination, 1.5f, NavMesh.AllAreas))
            {
                throw new System.InvalidOperationException(
                    "[SILENCE OBJECTIVE NAV VALIDATION] Could not sample " + objectiveNames[i] + ".");
            }

            var path = new NavMeshPath();
            bool calculated = NavMesh.CalculatePath(start.position, destination.position,
                NavMesh.AllAreas, path);
            bool complete = calculated && path.status == NavMeshPathStatus.PathComplete;
            if (complete)
                Debug.Log("[SILENCE OBJECTIVE NAV TEST] 1F -> " + objectiveNames[i] + " reachable.");
            else
                throw new System.InvalidOperationException(
                    "[SILENCE OBJECTIVE NAV VALIDATION] " + objectiveNames[i] +
                    " is not reachable from 1F. Status: " + path.status);
        }
    }

    private static void ValidateFloorConnectivity()
    {
        // These points sit on the open floor wings, away from the ramp edges.
        // The check runs immediately after the runtime bake and reports whether
        // the 1F start point can reach each of the other four floors.
        string[] floorNames = { "1F", "2F", "B1", "B2", "B3" };
        Vector3[] checkpoints =
        {
            new Vector3(0f, 4.3f, -7.0f),
            new Vector3(0f, 0.1f, -10.0f),
            new Vector3(8.5f, 8.5f, 0f),
            new Vector3(-8.5f, 12.7f, 0f),
            new Vector3(0f, 16.9f, 8.5f)
        };

        if (!NavMesh.SamplePosition(checkpoints[0], out NavMeshHit start, 2f, NavMesh.AllAreas))
            throw new System.InvalidOperationException(
                "[SILENCE NAV VALIDATION] Could not sample the first-floor start point.");

        for (int i = 1; i < checkpoints.Length; i++)
        {
            if (!NavMesh.SamplePosition(checkpoints[i], out NavMeshHit end, 2f, NavMesh.AllAreas))
            {
                throw new System.InvalidOperationException(
                    "[SILENCE NAV VALIDATION] Could not sample " + floorNames[i] + " checkpoint.");
            }

            var path = new NavMeshPath();
            bool calculated = NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path);
            bool complete = calculated && path.status == NavMeshPathStatus.PathComplete;

            var reversePath = new NavMeshPath();
            bool reverseCalculated = NavMesh.CalculatePath(end.position, start.position, NavMesh.AllAreas, reversePath);
            bool reverseComplete = reverseCalculated && reversePath.status == NavMeshPathStatus.PathComplete;

            if (complete && reverseComplete)
                Debug.Log("[SILENCE NAV TEST] 1F ↔ " + floorNames[i] +
                    " connected in both directions. Corners: " + path.corners.Length + "/" + reversePath.corners.Length);
            else
                throw new System.InvalidOperationException(
                    "[SILENCE NAV VALIDATION] 1F ↔ " + floorNames[i] +
                    " connectivity failure. Start: " + start.position + ", destination: " + end.position +
                    ". Forward: " + path.status + ", reverse: " + reversePath.status);
        }
    }

    public static void ValidateRechargeStationNavigation(Transform root)
    {
        if (root == null)
            throw new System.InvalidOperationException(
                "Recharge station validation root is missing.");

        // The CI preflight creates the world in an isolated Preview Scene.
        // Query beneath that root so stations are found there as well as at runtime.
        var rechargeStations = root.GetComponentsInChildren<SilencePrototypeRechargeStation>(true);
        if (rechargeStations.Length != 5)
            throw new System.InvalidOperationException(
                "The five detector recharge stations were not all created. Found: " +
                rechargeStations.Length + ".");

        Vector3 startPoint = new Vector3(0f, 4.3f, -7.0f);
        foreach (var station in rechargeStations)
        {
            if (station == null)
                throw new System.InvalidOperationException(
                    "A detector recharge station reference is missing.");

            // Validate both the active station and every alternate respawn
            // location, including trigger physics and player reachability.
            station.ValidateSpawnPositions(startPoint);
        }

        Debug.Log("[SILENCE STATION TEST] All five stations and all alternate spawn positions are configured, walkable and reachable.");
    }

    public static void ValidatePlayerMonsterNavigation(GameObject player, GameObject monster)
    {
        if (player == null || !player.activeInHierarchy)
            throw new System.InvalidOperationException("Player is missing during the navigation smoke test.");
        if (monster == null || !monster.activeInHierarchy)
            throw new System.InvalidOperationException("Monster is missing during the navigation smoke test.");

        var characterController = player.GetComponent<CharacterController>();
        var playerCamera = player.GetComponentInChildren<Camera>(true);
        if (characterController == null || !characterController.enabled ||
            playerCamera == null || !playerCamera.enabled)
            throw new System.InvalidOperationException("Player collider or camera failed the navigation smoke test.");

        if (!NavMesh.SamplePosition(player.transform.position, out NavMeshHit playerPosition,
            1.5f, NavMesh.AllAreas))
            throw new System.InvalidOperationException("Player spawn is not on a walkable NavMesh floor.");

        if (!NavMesh.SamplePosition(monster.transform.position, out NavMeshHit monsterPosition,
            1.5f, NavMesh.AllAreas))
            throw new System.InvalidOperationException("Monster spawn is not on a walkable NavMesh floor.");

        if (monster.GetComponent<NavMeshAgent>() == null)
            throw new System.InvalidOperationException("Monster NavMeshAgent is missing.");

        var monsterAI = monster.GetComponent<SilencePrototypeMonsterAI>();
        if (monsterAI == null || !monsterAI.enabled)
            throw new System.InvalidOperationException("Monster AI is missing during the navigation smoke test.");
        monsterAI.ValidatePatrolRoutes();

        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(playerPosition.position, monsterPosition.position,
            NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
            throw new System.InvalidOperationException(
                "Player spawn and monster spawn do not have a complete path after environment obstacles.");

        Debug.Log("[SILENCE PLAYER/MONSTER TEST] Player and monster spawns are connected through the completed environment.");
    }

    public static void ValidateGameplayReady(GameObject root, GameObject player, GameObject monster)
    {
        if (root == null)
            throw new System.InvalidOperationException("Runtime root was not created.");

        if (player == null || !player.activeInHierarchy)
            throw new System.InvalidOperationException("Player object is missing or inactive.");

        var characterController = player.GetComponent<CharacterController>();
        var playerController = player.GetComponent<SilencePrototypePlayerController>();
        var playerCamera = player.GetComponentInChildren<Camera>(true);
        if (characterController == null || !characterController.enabled ||
            playerController == null || !playerController.enabled ||
            playerCamera == null || !playerCamera.enabled)
            throw new System.InvalidOperationException(
                "Player movement or first-person camera is not ready.");

        if (Camera.main != playerCamera)
            throw new System.InvalidOperationException(
                "Player camera is not registered as the active MainCamera.");

        var navSurface = root.GetComponent<NavMeshSurface>();
        if (navSurface == null || navSurface.navMeshData == null)
            throw new System.InvalidOperationException(
                "The runtime NavMeshSurface or its baked data is missing.");

        var rampLinks = root.GetComponentsInChildren<NavMeshLink>(true);
        if (rampLinks.Length != 4)
            throw new System.InvalidOperationException(
                "Expected 4 stair NavMeshLinks, found " + rampLinks.Length + ".");

        foreach (var rampLink in rampLinks)
        {
            if (rampLink == null || !rampLink.isActiveAndEnabled ||
                !rampLink.activated || rampLink.agentTypeID != navSurface.agentTypeID)
                throw new System.InvalidOperationException(
                    "A stair NavMeshLink is disabled, inactive or uses the wrong agent type.");
            if (Mathf.Abs(rampLink.width - RampWidth) > 0.01f)
                throw new System.InvalidOperationException(
                    "A stair NavMeshLink width does not match the physical ramp lane.");
        }

        if (!NavMesh.SamplePosition(player.transform.position, out NavMeshHit playerNavPosition,
            1.5f, NavMesh.AllAreas))
            throw new System.InvalidOperationException(
                "Player spawn point is outside the baked NavMesh.");

        if (monster == null || !monster.activeInHierarchy)
            throw new System.InvalidOperationException("Monster object is missing or inactive.");

        var monsterAgent = monster.GetComponent<NavMeshAgent>();
        var monsterAI = monster.GetComponent<SilencePrototypeMonsterAI>();
        if (monsterAgent == null || !monsterAgent.enabled || !monsterAgent.isOnNavMesh ||
            monsterAI == null || !monsterAI.enabled)
            throw new System.InvalidOperationException(
                "Monster AI is not attached to a valid NavMesh.");

        monsterAI.ValidatePatrolRoutes();

        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(playerNavPosition.position, monsterAgent.nextPosition,
            NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
            throw new System.InvalidOperationException(
                "Player spawn and monster spawn are not connected by a complete NavMesh path.");

        var eventSystems = Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>();
        var eventSystem = UnityEngine.EventSystems.EventSystem.current;
        var inputModule = eventSystem != null
            ? eventSystem.GetComponent<UnityEngine.EventSystems.BaseInputModule>()
            : null;
        if (eventSystems.Length != 1 || eventSystem == null || !eventSystem.isActiveAndEnabled ||
            inputModule == null || !inputModule.isActiveAndEnabled)
            throw new System.InvalidOperationException(
                "Exactly one active UI EventSystem and input module are required.");

        var hud = root.GetComponent<SilencePrototypeHUD>();
        var hudCanvas = hud != null ? hud.GetComponentInChildren<Canvas>(true) : null;
        var raycaster = hudCanvas != null
            ? hudCanvas.GetComponent<UnityEngine.UI.GraphicRaycaster>()
            : null;
        if (hud == null || hudCanvas == null || !hudCanvas.isActiveAndEnabled ||
            raycaster == null || !raycaster.isActiveAndEnabled ||
            hudCanvas.GetComponentsInChildren<UnityEngine.UI.Button>(true).Length < 3)
            throw new System.InvalidOperationException(
                "Gameplay HUD, clickable buttons or its active UI raycaster is missing.");

        if (player.GetComponent<SilencePrototypeSensor>() == null ||
            player.GetComponent<SilencePrototypeInteraction>() == null)
            throw new System.InvalidOperationException(
                "Player sensor or interaction system is missing.");
        if (player.GetComponent<SilencePrototypeSensor>().CanUseSensor)
            throw new System.InvalidOperationException(
                "Sensor became available before gameplay started.");

        if (Object.FindObjectsByType<SilencePrototypeInteractable>().Length != 2)
            throw new System.InvalidOperationException(
                "The access-card and power-panel interaction objects were not both created.");

        ValidateRechargeStationNavigation(root.transform);

        if (Object.FindAnyObjectByType<SilencePrototypeApplicationLifecycle>() == null)
            throw new System.InvalidOperationException(
                "Application lifecycle pause handling is missing.");

        if (Object.FindObjectsByType<SilencePrototypeExit>().Length != 1)
            throw new System.InvalidOperationException(
                "The B3 exit trigger is missing or duplicated.");

        if (SilencePrototypeAudio.Instance == null)
            throw new System.InvalidOperationException(
                "The procedural audio system was not initialized.");

        if (root.GetComponent<SilenceQualitySettings>() == null)
            throw new System.InvalidOperationException(
                "The in-game graphics settings controller is missing.");

        if (Object.FindObjectsByType<AudioListener>().Length != 1)
            throw new System.InvalidOperationException(
                "Exactly one active AudioListener is required.");

        if (SilencePrototypeGameState.HasStarted || Time.timeScale != 1f)
            throw new System.InvalidOperationException(
                "Gameplay state or time scale changed before startup validation completed.");
    }

    private static void EnsureRuntimeGlobalSettings()
    {
        bool hasRuntimeShaders =
            GraphicsSettings.TryGetRenderPipelineSettings<UniversalRenderPipelineRuntimeShaders>(
                out var runtimeShaders) && runtimeShaders != null;
        bool hasRendererResources =
            GraphicsSettings.TryGetRenderPipelineSettings<UniversalRendererResources>(
                out var rendererResources) && rendererResources != null;

        if (hasRuntimeShaders && hasRendererResources)
        {
            Debug.Log("[SILENCE URP GLOBAL SETTINGS] Existing GraphicsSettings shader containers detected; packaged fallback was not activated.");
            return;
        }

        // GraphicsSettings registrations can be absent from a player built from a
        // freshly generated CI project. Load the same serialized URP settings from
        // Resources and activate them before the first gameplay Camera is created.
        RenderPipelineGlobalSettings globalSettings =
            Resources.Load<RenderPipelineGlobalSettings>(
                "Silence/UniversalRenderPipelineGlobalSettings");
        if (globalSettings == null)
            throw new InvalidOperationException(
                "[SILENCE URP GLOBAL SETTINGS] Runtime Resources asset is missing.");

        if (!GraphicsSettings.TrySetCurrentRenderPipelineGlobalSettings(globalSettings))
            throw new InvalidOperationException(
                "[SILENCE URP GLOBAL SETTINGS] Unity rejected the packaged URP Global Settings asset.");

        if (!GraphicsSettings.TryGetRenderPipelineSettings<UniversalRenderPipelineRuntimeShaders>(
                out runtimeShaders) || runtimeShaders == null ||
            !GraphicsSettings.TryGetRenderPipelineSettings<UniversalRendererResources>(
                out rendererResources) || rendererResources == null)
            throw new InvalidOperationException(
                "[SILENCE URP GLOBAL SETTINGS] Activated asset did not provide both required shader containers.");

        Debug.Log("[SILENCE URP GLOBAL SETTINGS] Packaged URP Global Settings activated before gameplay camera creation.");
    }

    private static void LogRuntimeShaderReferences(object source, string owner)
    {
        if (source == null)
        {
            Debug.LogError("[SILENCE URP RUNTIME SHADER] " + owner + " container is null.");
            return;
        }

        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.NonPublic;

        for (System.Type type = source.GetType(); type != null; type = type.BaseType)
        {
            foreach (System.Reflection.FieldInfo field in type.GetFields(flags | System.Reflection.BindingFlags.DeclaredOnly))
            {
                if (!typeof(Shader).IsAssignableFrom(field.FieldType)) continue;
                Shader shader = field.GetValue(source) as Shader;
                Debug.Log("[SILENCE URP RUNTIME SHADER] " + owner + "." + field.Name + " = " +
                    (shader == null ? "<NULL>" : shader.name + " (supported=" + shader.isSupported + ")"));
            }

            foreach (System.Reflection.PropertyInfo property in type.GetProperties(flags | System.Reflection.BindingFlags.DeclaredOnly))
            {
                if (property.GetIndexParameters().Length != 0 ||
                    !typeof(Shader).IsAssignableFrom(property.PropertyType) ||
                    property.GetGetMethod(true) == null)
                    continue;

                try
                {
                    Shader shader = property.GetValue(source, null) as Shader;
                    Debug.Log("[SILENCE URP RUNTIME SHADER] " + owner + "." + property.Name + " = " +
                        (shader == null ? "<NULL>" : shader.name + " (supported=" + shader.isSupported + ")"));
                }
                catch (System.Exception exception)
                {
                    Debug.LogError("[SILENCE URP RUNTIME SHADER] " + owner + "." + property.Name +
                        " getter failed: " + exception.GetType().Name + ": " + exception.Message);
                }
            }
        }
    }

    private static void ValidateRuntimeRendererResources()
    {
        var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (pipeline == null)
            throw new InvalidOperationException("[SILENCE RUNTIME URP CHECK] Active render pipeline is not Universal RP.");

        var rendererDataList = pipeline.rendererDataList;
        if (rendererDataList == null || rendererDataList.Length == 0 ||
            !(rendererDataList[0] is UniversalRendererData rendererData))
            throw new InvalidOperationException("[SILENCE RUNTIME URP CHECK] Active UniversalRendererData is missing.");

        var missing = new List<string>();
        if (!GraphicsSettings.TryGetRenderPipelineSettings<UniversalRenderPipelineRuntimeShaders>(out var runtimeShaders) ||
            runtimeShaders == null)
        {
            missing.Add("UniversalRenderPipelineRuntimeShaders container");
        }
        else
        {
            LogRuntimeShaderReferences(runtimeShaders, "UniversalRenderPipelineRuntimeShaders");
            var coreBlitColorAndDepthProperty = typeof(UniversalRenderPipelineRuntimeShaders).GetProperty(
                "coreBlitColorAndDepthPS",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic);
            if (coreBlitColorAndDepthProperty == null ||
                coreBlitColorAndDepthProperty.GetValue(runtimeShaders, null) as Shader == null)
                missing.Add("RuntimeShaders.coreBlitColorAndDepthPS");
            if (runtimeShaders.coreBlitPS == null) missing.Add("RuntimeShaders.coreBlitPS");
            if (runtimeShaders.blitHDROverlay == null) missing.Add("RuntimeShaders.blitHDROverlay");
            if (runtimeShaders.samplingPS == null) missing.Add("RuntimeShaders.samplingPS");

            var backdropProperty = typeof(UniversalRenderPipelineRuntimeShaders).GetProperty(
                "uiBackdropFilterCompositePS",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic);
            if (backdropProperty == null || backdropProperty.GetValue(runtimeShaders, null) as Shader == null)
                missing.Add("RuntimeShaders.uiBackdropFilterCompositePS");
        }

        if (!GraphicsSettings.TryGetRenderPipelineSettings<UniversalRendererResources>(out var rendererResources) ||
            rendererResources == null)
        {
            missing.Add("UniversalRendererResources container");
        }
        else
        {
            LogRuntimeShaderReferences(rendererResources, "UniversalRendererResources");
            if (rendererResources.copyDepthPS == null) missing.Add("RendererResources.copyDepthPS");
            if (rendererResources.cameraMotionVector == null) missing.Add("RendererResources.cameraMotionVector");
            if (rendererResources.stencilDeferredPS == null) missing.Add("RendererResources.stencilDeferredPS");
            if (rendererResources.clusterDeferred == null) missing.Add("RendererResources.clusterDeferred");
            if (rendererResources.stencilDitherMaskSeedPS == null) missing.Add("RendererResources.stencilDitherMaskSeedPS");
        }

        if (rendererData.postProcessData == null || rendererData.postProcessData.shaders == null)
        {
            missing.Add("UniversalRendererData.postProcessData.shaders");
        }
        else
        {
            LogRuntimeShaderReferences(rendererData, "UniversalRendererData");
            object shaders = rendererData.postProcessData.shaders;
            LogRuntimeShaderReferences(shaders, "UniversalRendererPostProcessShaders");
            foreach (var field in shaders.GetType().GetFields(
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic))
            {
                if (typeof(Shader).IsAssignableFrom(field.FieldType) && field.GetValue(shaders) == null)
                    missing.Add("PostProcessData." + field.Name);
            }
        }

        if (missing.Count > 0)
            throw new InvalidOperationException(
                "[SILENCE RUNTIME URP CHECK] Missing runtime shader references: " +
                string.Join(", ", missing));

        Debug.Log("[SILENCE RUNTIME URP CHECK] Active pipeline, renderer data, global renderer shaders, and all post-process shader references are non-null before the first gameplay Camera is created.");
    }

    public static GameObject BuildPlayer(Transform root)
    {
        EnsureRuntimeGlobalSettings();
        ValidateRuntimeRendererResources();
        var player = new GameObject("Player");
        player.transform.SetParent(root);
        player.transform.position = new Vector3(0, 4.25f, -7.0f);
        var controller = player.AddComponent<CharacterController>();
        controller.height = 1.8f;
        controller.radius = 0.32f;
        controller.center = new Vector3(0, 0.9f, 0);
        var cameraObject = new GameObject("Player Camera");
        cameraObject.transform.SetParent(player.transform);
        cameraObject.transform.localPosition = new Vector3(0, 1.55f, 0);
        cameraObject.tag = "MainCamera";
        var playerCamera = cameraObject.AddComponent<Camera>();
        playerCamera.allowHDR = !Application.isMobilePlatform;
        var cameraData = cameraObject.GetComponent<UniversalAdditionalCameraData>();
        if (cameraData == null)
            cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
        cameraData.renderPostProcessing = true;
        cameraData.antialiasing = Application.isMobilePlatform
            ? AntialiasingMode.FastApproximateAntialiasing
            : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        cameraData.antialiasingQuality = AntialiasingQuality.High;
        cameraObject.AddComponent<AudioListener>();
        player.AddComponent<SilencePrototypePlayerController>();
        player.AddComponent<SilencePrototypeSensor>();
        player.AddComponent<SilencePrototypeInteraction>();
        return player;
    }

    public static GameObject BuildMonster(Transform root, Transform target)
    {
        var monster = new GameObject("Monster - AI Greybox");
        monster.transform.SetParent(root);
        monster.transform.position = new Vector3(0, 4.2f, 8.5f);
        GameObject visual;
        GameObject importedMonster = Resources.Load<GameObject>("Silence/Characters/Monster");
        if (importedMonster != null)
        {
            visual = Object.Instantiate(importedMonster, monster.transform);
            visual.name = "Imported rigged monster";
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            foreach (var childCollider in visual.GetComponentsInChildren<Collider>(true))
                childCollider.enabled = false;
        }
        else
        {
            // Build the fallback from explicit components rather than
            // GameObject.CreatePrimitive, which implicitly adds CapsuleCollider
            // and creates a temporary default material. Those implicit paths
            // are not safe when WebGL managed/native stripping is enabled.
            Mesh capsuleMesh = Resources.GetBuiltinResource<Mesh>("Capsule.fbx");
            if (capsuleMesh == null)
                throw new System.InvalidOperationException(
                    "WebGL에서 사용할 Unity 기본 Capsule.fbx 메시를 불러오지 못했습니다.");

            visual = new GameObject(
                "Temporary monster visual - replace with Resources/Silence/Characters/Monster",
                typeof(MeshFilter), typeof(MeshRenderer));
            visual.transform.SetParent(monster.transform, false);
            visual.transform.localPosition = new Vector3(0, 1f, 0);
            visual.GetComponent<MeshFilter>().sharedMesh = capsuleMesh;
            var material = MakeMaterial(new Color(0.12f, 0.035f, 0.04f), 0.75f);
            visual.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        var agent = monster.AddComponent<UnityEngine.AI.NavMeshAgent>();
        agent.speed = 3.4f;
        agent.angularSpeed = 260f;
        agent.acceleration = 12f;
        agent.stoppingDistance = 0.55f;
        agent.radius = 0.36f;
        agent.height = 1.8f;
        agent.autoRepath = true;
        agent.autoBraking = true;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        monster.AddComponent<SilencePrototypeMonsterAI>().SetTarget(target);
        return monster;
    }

    public static void BuildExit(Transform root)
    {
        const float floorY = 16.8f;
        var frameMaterial = MakeMaterial(new Color(0.18f, 0.21f, 0.22f), 0.72f);
        var lockedDoorMaterial = MakeMaterial(new Color(0.32f, 0.08f, 0.075f), 0.48f);
        var indicatorMaterial = MakeEmissiveMaterial(new Color(0.78f, 0.12f, 0.08f),
            new Color(1f, 0.045f, 0.025f), 1.35f, 0.3f);

        CreateVisualBlock("Exit frame left", new Vector3(-1.38f, floorY + 1.7f, -8.5f),
            new Vector3(0.28f, 3.4f, 0.55f), frameMaterial, root);
        CreateVisualBlock("Exit frame right", new Vector3(1.38f, floorY + 1.7f, -8.5f),
            new Vector3(0.28f, 3.4f, 0.55f), frameMaterial, root);
        CreateVisualBlock("Exit frame header", new Vector3(0f, floorY + 3.28f, -8.5f),
            new Vector3(3.0f, 0.28f, 0.55f), frameMaterial, root);

        var door = CreateBlock("B3 Exit Door", new Vector3(0f, floorY + 1.525f, -8.5f),
            new Vector3(2.45f, 3.05f, 0.22f), lockedDoorMaterial, root);
        var doorObstacle = door.AddComponent<UnityEngine.AI.NavMeshObstacle>();
        doorObstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
        doorObstacle.size = Vector3.one;
        doorObstacle.carving = true;
        AddNotWalkableNavMeshModifierVolume(doorObstacle);
        var exitStatusLight = CreateVisualBlock("Exit status light", new Vector3(0f, floorY + 3.65f, -8.5f),
            new Vector3(0.42f, 0.12f, 0.18f), indicatorMaterial, root);

        var trigger = new GameObject("B3 Exit Trigger");
        trigger.transform.SetParent(root);
        trigger.transform.position = new Vector3(0f, floorY + 0.95f, -7.1f);
        var triggerCollider = trigger.AddComponent<BoxCollider>();
        triggerCollider.size = new Vector3(2.5f, 2.1f, 1.8f);
        triggerCollider.isTrigger = true;
        var exit = trigger.AddComponent<SilencePrototypeExit>();
        exit.SetDoorPanel(door.transform);
        exit.SetStatusLight(exitStatusLight.GetComponent<Renderer>());
    }

    public static void BuildObjectiveObjects(Transform root)
    {
        var cardMaterial = MakeMaterial(new Color(0.12f, 0.58f, 0.78f), 0.22f);
        var panelMaterial = MakeMaterial(new Color(0.42f, 0.12f, 0.09f), 0.42f);
        var lightMaterial = MakeEmissiveMaterial(new Color(0.95f, 0.22f, 0.12f),
            new Color(1f, 0.12f, 0.045f), 1.15f, 0.2f);

        var cardZone = new GameObject("B2 Access Card Interaction Zone");
        cardZone.transform.SetParent(root);
        cardZone.transform.position = new Vector3(0f, 13.5f, -9.5f);
        var cardCollider = cardZone.AddComponent<BoxCollider>();
        cardCollider.size = new Vector3(2.6f, 2.2f, 2.6f);
        cardCollider.isTrigger = true;
        var cardInteractable = cardZone.AddComponent<SilencePrototypeInteractable>();
        cardInteractable.Configure(SilencePrototypeInteractable.InteractionType.AccessCard);
        var cardVisual = CreateVisualBlock("Access Card", cardZone.transform.position + new Vector3(0f, -0.75f, 0f),
            new Vector3(0.62f, 0.12f, 0.42f), cardMaterial, cardZone.transform);
        cardVisual.transform.localRotation = Quaternion.Euler(0f, 18f, 0f);

        var powerZone = new GameObject("B1 Power Panel Interaction Zone");
        powerZone.transform.SetParent(root);
        powerZone.transform.position = new Vector3(0f, 9.3f, -8.5f);
        var powerCollider = powerZone.AddComponent<BoxCollider>();
        powerCollider.size = new Vector3(2.8f, 2.3f, 2.5f);
        powerCollider.isTrigger = true;
        var powerInteractable = powerZone.AddComponent<SilencePrototypeInteractable>();
        powerInteractable.Configure(SilencePrototypeInteractable.InteractionType.PowerPanel);
        var powerCabinet = CreateVisualBlock("Power Control Cabinet",
            powerZone.transform.position + new Vector3(0f, -0.15f, 0.75f),
            new Vector3(1.05f, 1.55f, 0.34f), panelMaterial, powerZone.transform);
        powerCabinet.AddComponent<BoxCollider>();
        var powerCabinetObstacle = powerCabinet.AddComponent<UnityEngine.AI.NavMeshObstacle>();
        powerCabinetObstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
        powerCabinetObstacle.size = Vector3.one;
        powerCabinetObstacle.carving = true;
        AddNotWalkableNavMeshModifierVolume(powerCabinetObstacle);
        CreateVisualBlock("Power Panel Indicator", powerZone.transform.position + new Vector3(0f, 0.36f, 0.55f),
            new Vector3(0.24f, 0.18f, 0.08f), lightMaterial, powerZone.transform);
    }

    public static void BuildRechargeStations(Transform root)
    {
        var material = MakeMaterial(new Color(0.72f, 0.48f, 0.12f), 0.35f);
        Vector3[][] routes =
        {
            new[] { new Vector3(8.5f, 0.18f, 0f), new Vector3(-8.5f, 0.18f, 0f) },
            new[] { new Vector3(8.5f, 4.38f, 0f), new Vector3(8.5f, 4.38f, 8.5f) },
            // Keep the alternate 1F station on the solid south landing,
            // outside the stairwell opening.
            new[] { new Vector3(-8.5f, 4.38f, 0f), new Vector3(-8.5f, 4.38f, -10.5f) },
            new[] { new Vector3(8.5f, 8.58f, 0f), new Vector3(-8.5f, 8.58f, 0f) },
            new[] { new Vector3(-8.5f, 12.78f, -9.5f), new Vector3(8.5f, 12.78f, 9.5f) }
        };

        for (int i = 0; i < routes.Length; i++)
        {
            var station = CreateBlock("Sensor Recharge Station " + (i + 1), routes[i][0],
                new Vector3(1.25f, 0.42f, 1.25f), material, root);
            station.AddComponent<SilencePrototypeRechargeStation>()
                .Configure(root, routes[i], material, 0);
        }
    }

    public static void BuildLighting(Transform root)
    {
        var lightObject = new GameObject("Prototype Key Light");
        lightObject.transform.SetParent(root);
        lightObject.transform.rotation = Quaternion.Euler(48, -32, 0);
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = Application.isMobilePlatform ? 0.62f : 0.75f;
        light.shadows = Application.isMobilePlatform ? LightShadows.None : LightShadows.Soft;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.22f, 0.24f, 0.27f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.12f, 0.14f, 0.16f);
        RenderSettings.fogDensity = 0.012f;

        var volumeObject = new GameObject("SILENCE Global Post Processing");
        volumeObject.transform.SetParent(root);
        var volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 0f;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        if (runtimeAssetOwner != null) runtimeAssetOwner.Register(profile);
        volume.sharedProfile = profile;

        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.overrideState = true;
        vignette.intensity.value = Application.isMobilePlatform ? 0.2f : 0.32f;
        vignette.smoothness.overrideState = true;
        vignette.smoothness.value = 0.58f;
        vignette.rounded.overrideState = true;
        vignette.rounded.value = true;

        var tonemapping = profile.Add<Tonemapping>(true);
        tonemapping.mode.overrideState = true;
        tonemapping.mode.value = TonemappingMode.ACES;

        var colorAdjustments = profile.Add<ColorAdjustments>(true);
        colorAdjustments.postExposure.overrideState = true;
        colorAdjustments.postExposure.value = -0.22f;
        colorAdjustments.contrast.overrideState = true;
        colorAdjustments.contrast.value = 12f;
        colorAdjustments.saturation.overrideState = true;
        colorAdjustments.saturation.value = -16f;

        if (!Application.isMobilePlatform)
        {
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.28f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.68f;

            var filmGrain = profile.Add<FilmGrain>(true);
            filmGrain.intensity.overrideState = true;
            filmGrain.intensity.value = 0.08f;
            filmGrain.response.overrideState = true;
            filmGrain.response.value = 0.72f;
        }
    }

    private static GameObject CreateBlock(string name, Vector3 position, Vector3 scale, Material material, Transform parent)
    {
        // Do not use GameObject.CreatePrimitive here. It creates a temporary
        // built-in material and adds its collider through Unity's native
        // primitive factory. Both paths can be stripped/unavailable in WebGL.
        // Construct the object explicitly and assign the project's retained
        // runtime material before it can be rendered.
        Mesh cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        if (cubeMesh == null)
            throw new System.InvalidOperationException(
                "WebGL에서 사용할 Unity 기본 Cube.fbx 메시를 불러오지 못했습니다.");

        var block = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
        block.transform.SetParent(parent, false);
        block.transform.position = position;
        block.transform.localScale = scale;
        block.GetComponent<MeshFilter>().sharedMesh = cubeMesh;
        block.GetComponent<MeshRenderer>().sharedMaterial = material;
        return block;
    }

    private static Material MakeMaterial(Color color, float smoothness, bool emission = false)
    {
        string templatePath = emission
            ? "Silence/RuntimeLitEmissionTemplate"
            : "Silence/RuntimeLitTemplate";
        SilenceWebGLDiagnostics.Trace("MATERIAL|template-load|begin|" + templatePath);
        Material template = Resources.Load<Material>(templatePath);
        if (template == null)
        {
            templatePath = emission
                ? "Silence/RuntimeUnlitEmissionTemplate"
                : "Silence/RuntimeUnlitTemplate";
            template = Resources.Load<Material>(templatePath);
        }
        SilenceWebGLDiagnostics.Trace("MATERIAL|template-load|result|path=" + templatePath +
            "|found=" + (template != null) +
            "|shader=" + (template != null && template.shader != null ? template.shader.name : "<null>"));

        if (template == null)
            throw new System.InvalidOperationException(
                "런타임 재질 템플릿을 Resources에서 불러오지 못했습니다: " + templatePath +
                ". 빌드 전 Resources 자산 생성·가져오기 검증이 필요합니다.");

        Shader shader = template.shader;
        if (shader == null)
            throw new System.InvalidOperationException(
                "런타임 재질 템플릿의 셰이더 참조가 빌드에서 누락되었습니다: " +
                templatePath + ". Unity 빌드의 셰이더 포함 설정을 확인하세요.");

        // Keep a runtime-only trace so the WebGL browser log identifies the
        // exact Resources asset and shader immediately before native Material
        // construction. Editor preflight cannot prove the player-side object
        // graph is identical after shader stripping and serialization.
        Debug.Log("[SILENCE MATERIAL TRACE] template=" + templatePath +
            ", shader=" + shader.name +
            ", shaderSupported=" + shader.isSupported);

        SilenceWebGLDiagnostics.Trace("MATERIAL|constructor|begin|path=" + templatePath +
            "|shader=" + shader.name + "|supported=" + shader.isSupported);
        var material = new Material(template);
        SilenceWebGLDiagnostics.Trace("MATERIAL|constructor|complete|path=" + templatePath +
            "|material=" + (material != null) +
            "|shader=" + (material != null && material.shader != null ? material.shader.name : "<null>"));
        if (material == null || material.shader == null)
            throw new System.InvalidOperationException(
                "런타임 재질 생성 후 셰이더가 유효하지 않습니다: " + templatePath);
        if (runtimeAssetOwner != null) runtimeAssetOwner.Register(material);
        material.enableInstancing = true;
        material.color = color;
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 1f - smoothness);
        if (emission) material.EnableKeyword("_EMISSION");
        else material.DisableKeyword("_EMISSION");
        return material;
    }

    private static Material MakeEmissiveMaterial(Color baseColor, Color emissionColor,
        float emissionIntensity, float smoothness)
    {
        var material = MakeMaterial(baseColor, smoothness, true);
        if (material.HasProperty("_EmissionColor"))
            material.SetColor("_EmissionColor", emissionColor * emissionIntensity);
        return material;
    }

    public static void ReleaseRuntimeAssetOwner(SilencePrototypeRuntimeAssetOwner owner)
    {
        if (runtimeAssetOwner == owner)
            runtimeAssetOwner = null;
    }
}

public sealed class SilencePrototypeBootstrapMarker : MonoBehaviour { }

public sealed class SilencePrototypeNavDiagnostics : MonoBehaviour
{
    private void Start()
    {
        Invoke(nameof(ValidateNavigation), 1.25f);
    }

    private void ValidateNavigation()
    {
        try
        {
            SilencePrototypeBootstrap.ValidateRuntimeNavigation();
        }
        catch (System.Exception exception)
        {
            // A diagnostic pass must report a problem without interrupting
            // the already-running game loop.
            Debug.LogError("[SILENCE NAV DIAGNOSTICS] " + exception);
        }
    }
}

public sealed class SilencePrototypeRuntimeAssetOwner : MonoBehaviour
{
    private readonly List<UnityEngine.Object> ownedAssets = new List<UnityEngine.Object>();

    public void Register(UnityEngine.Object asset)
    {
        if (asset != null && !ownedAssets.Contains(asset))
            ownedAssets.Add(asset);
    }

    private void OnDestroy()
    {
        for (int i = ownedAssets.Count - 1; i >= 0; i--)
        {
            if (ownedAssets[i] == null) continue;
            if (Application.isPlaying)
                Destroy(ownedAssets[i]);
            else
                DestroyImmediate(ownedAssets[i]);
        }

        ownedAssets.Clear();
        SilencePrototypeBootstrap.ReleaseRuntimeAssetOwner(this);
    }
}

public sealed class SilencePrototypeApplicationLifecycle : MonoBehaviour
{
    private bool pausedByOperatingSystem;

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!Application.isMobilePlatform) return;

        if (!hasFocus && SilencePrototypeGameState.IsPlaying)
        {
            pausedByOperatingSystem = true;
            SilencePrototypeGameState.PauseGame();
        }
        else if (hasFocus && pausedByOperatingSystem)
        {
            pausedByOperatingSystem = false;
            SilencePrototypeObjectives.SetMessage("복귀했습니다. 재개 버튼을 눌러 계속하세요.", 4f);
        }
    }

    private void OnApplicationPause(bool paused)
    {
        if (!Application.isMobilePlatform) return;

        if (paused)
        {
            if (SilencePrototypeGameState.IsPlaying)
            {
                pausedByOperatingSystem = true;
                SilencePrototypeGameState.PauseGame();
            }
            return;
        }

        // Do not resume gameplay automatically after returning from another
        // app. Keep the pause screen active so the player explicitly resumes.
        if (pausedByOperatingSystem)
        {
            pausedByOperatingSystem = false;
            SilencePrototypeObjectives.SetMessage("복귀했습니다. 재개 버튼을 눌러 계속하세요.", 4f);
        }
    }
}
