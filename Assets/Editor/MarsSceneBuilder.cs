#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using MarsOutpost.Core;
using MarsOutpost.Data;
using MarsOutpost.Gameplay;
using MarsOutpost.UI;
using MarsOutpost.World3D;

namespace MarsOutpost.Editor
{
    [InitializeOnLoad]
    public static class MarsSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/MainScene.unity";
        private const string KitPath = "Assets/Models/SpaceKit/";
        private static Font _uiFont;
        private static Font _uiBoldFont;

        static MarsSceneBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode && !File.Exists(ScenePath))
                {
                    BuildCompleteMarsScene();
                }
            };
        }

        [MenuItem("Mars Outpost/Build Complete 3D Mars Scene")]
        public static void BuildCompleteMarsScene()
        {
            Directory.CreateDirectory("Assets/Scenes");
            if (PlayerSettings.colorSpace != ColorSpace.Linear)
                PlayerSettings.colorSpace = ColorSpace.Linear;
            MarsUIAssets.EnsureAllGenerated();
            MarsPbrTextures.EnsureAllGenerated();
            AstronautRigSetup.EnsureAllReady();
            LoadUiFonts();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Core Manager Root
            var sysGo = new GameObject("_MarsGameSystems");
            var nasaClient = sysGo.AddComponent<NasaDataClient>();
            var resources = sysGo.AddComponent<OutpostResourceSystem>();
            var dilemmaEngine = sysGo.AddComponent<MarsDilemmaEngine>();
            var fieldMissions = sysGo.AddComponent<FieldMissionSystem>();
            var sfx = sysGo.AddComponent<SfxPlayer>();
            var ambience = sysGo.AddComponent<MarsAmbienceAudio>();
            var cinema = sysGo.AddComponent<MissionCinemaDirector>();
            var gm = sysGo.AddComponent<MarsGameManager>();
            gm.nasaClient = nasaClient;
            gm.resources = resources;
            gm.dilemmaEngine = dilemmaEngine;
            gm.fieldMissions = fieldMissions;
            gm.sfx = sfx;
            gm.ambienceAudio = ambience;
            gm.cinemaDirector = cinema;

            // 2. Lighting & Mars Atmosphere (Ultra-crisp daylight, razor-sharp shadows, reflection probe)
            QualitySettings.antiAliasing = 8;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.shadowProjection = ShadowProjection.CloseFit;
            QualitySettings.shadowCascades = 4;
            QualitySettings.shadowDistance = 95f;
            QualitySettings.lodBias = 2.5f;
            QualitySettings.globalTextureMipmapLimit = 0;

            var sunGo = new GameObject("MarsSunLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowResolution = UnityEngine.Rendering.LightShadowResolution.VeryHigh;
            sun.shadowStrength = 0.92f;
            sun.shadowBias = 0.008f;
            sun.shadowNormalBias = 0.05f;
            sun.intensity = 1.72f;
            sun.color = MarsPalette.SunDay;
            sunGo.transform.rotation = Quaternion.Euler(42f, 38f, 0f);

            // Soft sky bounce fill light so human astronauts & shadows remain crisp & sculpted
            var fillGo = new GameObject("MarsSkyFillLight");
            var fillLight = fillGo.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.shadows = LightShadows.None;
            fillLight.intensity = 0.24f;
            fillLight.color = new Color(0.76f, 0.84f, 1.0f);
            fillGo.transform.rotation = Quaternion.Euler(28f, -142f, 0f);

            // Realtime reflection probe so metallic gold trims, visors, windows & solar panels glisten sharply
            var probeGo = new GameObject("OutpostReflectionProbe");
            probeGo.transform.position = new Vector3(0f, 12f, 4f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.size = new Vector3(170f, 65f, 170f);
            probe.resolution = 256;
            probe.hdr = true;
            probe.intensity = 0.95f;

            var atmoGo = new GameObject("MarsAtmosphere");
            var atmosphere = atmoGo.AddComponent<MarsAtmosphere>();
            atmosphere.sunLight = sun;
            atmosphere.marsSkybox = CreateAndSaveMarsSkybox();
            RenderSettings.skybox = atmosphere.marsSkybox;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = MarsPalette.AmbientSkyDay;
            RenderSettings.ambientEquatorColor = MarsPalette.AmbientEquatorDay;
            RenderSettings.ambientGroundColor = MarsPalette.AmbientGroundDay;
            atmosphere.dustStormParticles = CreateDustParticleSystem(atmoGo.transform);
            atmosphere.solarFlareParticles = CreateSolarFlareParticleSystem(atmoGo.transform);
            gm.atmosphere = atmosphere;

            // 3. Terrain, Craters & Mars Rocks
            var worldRoot = new GameObject("MarsWorld");
            var terrainGo = MarsTerrainBuilder.CreateTerrain(worldRoot.transform);
            PersistTerrainAssets(terrainGo);
            ScatterMarsCratersAndRocks(worldRoot.transform);

            // 4. Outpost Base Modules (using Kenney Space Kit FBX + living visuals)
            var outpostCenter = new GameObject("OutpostCenter");
            outpostCenter.transform.SetParent(worldRoot.transform, false);

            var habVis = BuildHabitatModule(outpostCenter.transform);
            var ghVis = BuildGreenhouseModule(outpostCenter.transform);
            var solVis = BuildSolarFieldModule(outpostCenter.transform);
            var shVis = BuildShieldTowerModule(outpostCenter.transform);
            var labVis = BuildCommsLabAndRocket(outpostCenter.transform);
            BuildExpandedOutpostFacilities(outpostCenter.transform);
            gm.moduleVisuals = new[] { habVis, ghVis, solVis, shVis, labVis };
            gm.landmarks = BuildCraterFieldLandmarks(worldRoot.transform);
            var nightVfx = SetupNightAndVfx(outpostCenter.transform);
            BuildCrystalScanOutcrops(worldRoot.transform);
            BuildOutdoorEngineeringTargets(worldRoot.transform, nightVfx);
            gm.nightVfx = nightVfx;

            // 5. Selectable Human Astronaut Player, Live 3D Showcase Stage, Companion Mars Rover & Autonomous Crew
            var astro = BuildAstronaut(worldRoot.transform);
            var showcase = BuildHeroShowcaseStage(worldRoot.transform);
            var rover = BuildRover(worldRoot.transform);
            BuildAutonomousCrew(worldRoot.transform, astro.transform);
            gm.astronaut = astro;
            gm.heroShowcase = showcase;
            gm.rover = rover;

            // 6. Hybrid Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 52f;
            cam.allowMSAA = true;
            cam.allowHDR = true;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 380f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CrispCameraPostFX>();
            var camCtrl = camGo.AddComponent<HybridCameraController>();
            camCtrl.astronautTarget = astro.transform;
            camCtrl.heroShowcaseTarget = showcase.transform;
            camCtrl.outpostCenter = outpostCenter.transform;
            gm.cameraController = camCtrl;

            // 7. Complete UI Canvas + EventSystem
            BuildCanvasUI(gm);

            // 8. Save Scene & Register in Build Settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[MarsSceneBuilder] Built Assets/Scenes/MainScene.unity successfully!");
        }

        private static void LoadUiFonts()
        {
            _uiFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/PlusJakartaSans-SemiBold.ttf");
            _uiBoldFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/PlusJakartaSans-Bold.ttf");

            if (_uiFont == null)
            {
                try { _uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
                if (_uiFont == null)
                {
                    try { _uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
                }
            }
            if (_uiBoldFont == null) _uiBoldFont = _uiFont;
        }

        // -------------------- 3D MODULES --------------------

        private static OutpostModuleVisual BuildHabitatModule(Transform parent)
        {
            var root = CreateModuleRoot("Module_Habitat", ModuleType.Habitat, new Vector3(0f, 0f, 2f), new Vector3(-5.8f, 0f, -13.2f), 2.8f, 4.0f, 2.8f, parent, useSeparateInteractKiosk: true);
            var vis = root.GetComponent<OutpostModuleVisual>();

            // Grand Interconnected 8-Pod Walkable Colony (Exact 0/45/90-deg octagon face alignment!)
            Vector3 pCenter = new Vector3(0f, 0f, 2f);
            Vector3 pNorth  = new Vector3(0f, 0f, 30f);
            Vector3 pEast   = new Vector3(28f, 0f, 2f);
            Vector3 pWest   = new Vector3(-28f, 0f, 2f);
            Vector3 pNw     = new Vector3(-28f, 0f, 30f);
            Vector3 pNe     = new Vector3(28f, 0f, 30f);
            Vector3 pSw     = new Vector3(-22f, 0f, -20f);
            Vector3 pCargo  = new Vector3(46f, 0f, -16f);

            // 1. Central Command Atrium (R=9.0m, 4 portals: N, E, W, SW + Sliding Airlock South!)
            var centerPod = BuildOctagonalMarsPod(
                root.transform, "Pod_CentralCommand", Vector3.zero, 9.0f, 6.2f,
                withSkylight: true,
                tunnelAngles: new[] { 0, 90, 225, 270 },
                airlockAngles: new[] { 180 });
            PopulateCommandPodInterior(centerPod.transform);

            var crewGo = SpawnAnimatedAstronaut(AstronautRigSetup.MedicFbxPath, root.transform, AstronautRigSetup.GetControllerForFbx(AstronautRigSetup.MedicFbxPath), 3.20f, MarsPalette.LifeGreen);
            crewGo.transform.localPosition = new Vector3(-4.2f, crewGo.transform.localPosition.y, -2.5f);
            crewGo.transform.localRotation = Quaternion.Euler(0f, 150f, 0f);
            var indoorCrewCol = crewGo.AddComponent<CapsuleCollider>();
            indoorCrewCol.center = new Vector3(0f, 1.60f, 0f);
            indoorCrewCol.radius = 0.62f;
            indoorCrewCol.height = 3.20f;

            // World-parented wing complex for exact alignment
            var wingGroup = new GameObject("ConnectedBaseComplex");
            wingGroup.transform.SetParent(parent, false);

            // 2. South-West Suit & EVA Airlock Pod (R=8.0m, tunnel NE=45, airlocks South=180 & West=270)
            var swPod = BuildOctagonalMarsPod(wingGroup.transform, "Pod_SouthWestAirlock", pSw, 8.0f, 5.8f, true, new[] { 45 }, new[] { 180, 270 });
            PopulateSuitAirlockInterior(swPod.transform);

            // 3. West MedBay Pod (R=8.4m, tunnels N=0, E=90, airlock West=270)
            var westPod = BuildOctagonalMarsPod(wingGroup.transform, "Pod_WestMedBay", pWest, 8.4f, 5.9f, true, new[] { 0, 90 }, new[] { 270 });
            PopulateMedBayInterior(westPod.transform);

            // 4. North-West Geology & Crystal Lab (R=8.2m, tunnels E=90, S=180, airlock North=0)
            var nwPod = BuildOctagonalMarsPod(wingGroup.transform, "Pod_NorthWestResearch", pNw, 8.2f, 5.8f, true, new[] { 90, 180 }, new[] { 0 });
            PopulateGeoLabInterior(nwPod.transform);

            // 5. East Crew Quarters Pod (R=8.4m, tunnels N=0, SE=135, W=270, airlock South=180)
            var eastPod = BuildOctagonalMarsPod(wingGroup.transform, "Pod_EastCrewQuarters", pEast, 8.4f, 5.9f, true, new[] { 0, 135, 270 }, new[] { 180 });
            PopulateCrewQuartersInterior(eastPod.transform);

            // 6. Far-East Cargo & Power Airlock Pod (R=7.4m, tunnel NW=315, airlock East=90)
            var cargoPod = BuildOctagonalMarsPod(wingGroup.transform, "Pod_EastCargoAirlock", pCargo, 7.4f, 5.5f, true, new[] { 315 }, new[] { 90 });
            PopulateCargoBayInterior(cargoPod.transform);

            // Hollow Walk-Through Pressurized Glass-Roof Tunnels connecting ALL 8 Pods!
            BuildPressurizedTunnel(wingGroup.transform, "Tunnel_Center_North", pCenter, 9.0f, pNorth, 8.8f);
            BuildPressurizedTunnel(wingGroup.transform, "Tunnel_Center_East",  pCenter, 9.0f, pEast,  8.4f);
            BuildPressurizedTunnel(wingGroup.transform, "Tunnel_Center_West",  pCenter, 9.0f, pWest,  8.4f);
            BuildPressurizedTunnel(wingGroup.transform, "Tunnel_Center_SW",    pCenter, 9.0f, pSw,    8.0f);
            BuildPressurizedTunnel(wingGroup.transform, "Tunnel_West_NW",      pWest,   8.4f, pNw,    8.2f);
            BuildPressurizedTunnel(wingGroup.transform, "Tunnel_NW_North",     pNw,     8.2f, pNorth, 8.8f);
            BuildPressurizedTunnel(wingGroup.transform, "Tunnel_North_NE",     pNorth,  8.8f, pNe,    8.4f);
            BuildPressurizedTunnel(wingGroup.transform, "Tunnel_East_NE",      pEast,   8.4f, pNe,    8.4f);
            BuildPressurizedTunnel(wingGroup.transform, "Tunnel_East_Cargo",   pEast,   8.4f, pCargo, 7.4f);

            var beacon = MakePrim(PrimitiveType.Sphere, "HabBeacon", root.transform, new Vector3(-5.8f, 4.4f, -13.2f), Vector3.one * 0.50f, MakeEmissiveMat(MarsPalette.LifeGreen));
            var walk = centerPod.GetComponent<WalkablePodInterior>();
            vis.interiorLight = walk != null ? walk.interiorLight : null;
            vis.statusBeacons = new[] { beacon.GetComponent<Renderer>() };
            vis.ringRenderer = CreateGroundRing(root.transform, 11.2f, MarsPalette.LifeGreen);
            return vis;
        }

        private static OutpostModuleVisual BuildGreenhouseModule(Transform parent)
        {
            var root = CreateModuleRoot("Module_Greenhouse", ModuleType.Greenhouse, new Vector3(0f, 0f, 30f), new Vector3(5.8f, 0f, -11.5f), 2.8f, 4.0f, 2.8f, parent, useSeparateInteractKiosk: true);
            var vis = root.GetComponent<OutpostModuleVisual>();

            // Walkable Octagonal Bio-Dome Base (tunnels E=90, S=180, W=270, sliding Airlock North=0) + Glass Roof Dome
            var ghPod = BuildOctagonalMarsPod(root.transform, "Pod_BioGreenhouse", Vector3.zero, 8.8f, 5.2f, withSkylight: false, tunnelAngles: new[] { 90, 180, 270 }, airlockAngles: new[] { 0 });
            var walk = ghPod.GetComponent<WalkablePodInterior>();
            if (walk != null && walk.roofGroup != null)
            {
                // Transparent Glass Bio-Dome ceiling mounted in roofGroup so it lifts cleanly when inspecting inside
                var dome = SpawnKit("hangar_roundGlass.fbx", walk.roofGroup.transform, new Vector3(0f, 1.8f, 0f), Vector3.zero, 5.2f);
                foreach (var c in dome.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            }

            // 12 living hydroponic plants arranged in 4 corner quadrants leaving a wide walkable "+" corridor aisle!
            var plantTransforms = new Transform[12];
            var plantRenderers = new Renderer[12];
            var soilMat = MakeMat(MarsPalette.MetalDark);
            Vector3[] quadCenters =
            {
                new Vector3(-4.2f, 0.35f, -4.2f),
                new Vector3( 4.2f, 0.35f, -4.2f),
                new Vector3(-4.2f, 0.35f,  4.2f),
                new Vector3( 4.2f, 0.35f,  4.2f)
            };
            Vector3[] subOffsets =
            {
                new Vector3(-1.0f, 0f, -0.9f),
                new Vector3( 1.0f, 0f, -0.9f),
                new Vector3( 0.0f, 0f,  1.0f)
            };

            var potTitaniumMat = MakeCeramicMat(MarsPalette.MetalDark);
            var collarSilverMat = MakeCeramicMat(MarsPalette.MetalCeramic);
            var uvGlowMat = MakeEmissiveMat(new Color(0.72f, 0.42f, 1.0f), 1.4f);

            int idx = 0;
            for (int q = 0; q < quadCenters.Length; q++)
            {
                // Sleek overhead UV Hydroponic Grow-Light Arch & irrigation pipe for each quadrant
                var uvBar = MakePrim(PrimitiveType.Cylinder, $"HydroUvBar_{q}", ghPod.transform, quadCenters[q] + new Vector3(0f, 3.15f, 0f), new Vector3(0.10f, 1.65f, 0.10f), uvGlowMat);
                uvBar.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                Object.DestroyImmediate(uvBar.GetComponent<Collider>());
                SpawnKit("pipe_straight.fbx", ghPod.transform, quadCenters[q] + new Vector3(0f, 0.10f, 0f), new Vector3(0f, 45f * q, 0f), 1.6f);

                for (int s = 0; s < subOffsets.Length; s++)
                {
                    Vector3 pos = quadCenters[q] + subOffsets[s];
                    var pot = MakePrim(PrimitiveType.Cylinder, $"AeroponicDrum_{idx}", ghPod.transform, pos + new Vector3(0f, 0.30f, 0f), new Vector3(1.18f, 0.30f, 1.18f), potTitaniumMat);
                    var rim = MakePrim(PrimitiveType.Cylinder, $"AeroponicRim_{idx}", ghPod.transform, pos + new Vector3(0f, 0.58f, 0f), new Vector3(1.26f, 0.05f, 1.26f), collarSilverMat);
                    var soilDisc = MakePrim(PrimitiveType.Cylinder, $"Substrate_{idx}", ghPod.transform, pos + new Vector3(0f, 0.62f, 0f), new Vector3(1.06f, 0.03f, 1.06f), soilMat);
                    Object.DestroyImmediate(rim.GetComponent<Collider>());
                    Object.DestroyImmediate(soilDisc.GetComponent<Collider>());

                    var plantPivot = new GameObject($"HydroPlant_{idx}");
                    plantPivot.transform.SetParent(ghPod.transform, false);
                    plantPivot.transform.localPosition = pos + new Vector3(0f, 0.64f, 0f);

                    var leafMat = MakeEmissiveMat(MarsPalette.LifeGreen, 0.25f);
                    var stem = MakePrim(PrimitiveType.Capsule, "Stalk", plantPivot.transform, new Vector3(0f, 0.58f, 0f), new Vector3(0.32f, 0.62f, 0.32f), leafMat);
                    var canopyA = MakePrim(PrimitiveType.Sphere, "CanopyMain", plantPivot.transform, new Vector3(0f, 1.08f, 0f), new Vector3(0.95f, 0.52f, 0.95f), leafMat);
                    var canopyB = MakePrim(PrimitiveType.Sphere, "CanopySideA", plantPivot.transform, new Vector3(0.32f, 0.78f, 0.18f), new Vector3(0.55f, 0.36f, 0.55f), leafMat);
                    var canopyC = MakePrim(PrimitiveType.Sphere, "CanopySideB", plantPivot.transform, new Vector3(-0.30f, 0.82f, -0.20f), new Vector3(0.52f, 0.34f, 0.52f), leafMat);
                    Object.DestroyImmediate(stem.GetComponent<Collider>());
                    Object.DestroyImmediate(canopyA.GetComponent<Collider>());
                    Object.DestroyImmediate(canopyB.GetComponent<Collider>());
                    Object.DestroyImmediate(canopyC.GetComponent<Collider>());

                    plantTransforms[idx] = plantPivot.transform;
                    plantRenderers[idx] = canopyA.GetComponent<Renderer>();
                    idx++;
                }
            }

            // Indoor Interactive Hydro Nutrient Workstation
            var hWs = CreateWorkstation(ghPod.transform, InteriorTaskKind.HydroControl, new Vector3(0f, 0.14f, 0f), MarsPalette.LifeGreen, 0f, 9f, 0f, 2f);
            SpawnKit("machine_wireless.fbx", hWs.transform, new Vector3(1.6f, 0f, 0.4f), new Vector3(0f, -35f, 0f), 1.6f);

            var beacon = MakePrim(PrimitiveType.Sphere, "GhBeacon", root.transform, new Vector3(5.8f, 4.4f, -11.5f), Vector3.one * 0.50f, MakeEmissiveMat(MarsPalette.LifeGreen));
            vis.plantTransforms = plantTransforms;
            vis.plantRenderers = plantRenderers;
            vis.interiorLight = walk != null ? walk.interiorLight : null;
            if (vis.interiorLight != null) vis.interiorLight.color = MarsPalette.LifeGreen;
            vis.statusBeacons = new[] { beacon.GetComponent<Renderer>() };
            vis.ringRenderer = CreateGroundRing(root.transform, 10.6f, MarsPalette.LifeGreen);
            return vis;
        }

        private static OutpostModuleVisual BuildSolarFieldModule(Transform parent)
        {
            var root = CreateModuleRoot("Module_SolarField", ModuleType.SolarField, new Vector3(0f, 0f, 50f), new Vector3(0f, 0f, -10.5f), 26f, 8f, 15f, parent);
            var vis = root.GetComponent<OutpostModuleVisual>();

            SpawnKit("machine_generatorLarge.fbx", root.transform, new Vector3(-11.5f, 0f, -2.5f), new Vector3(0f, 90f, 0f), 3.0f);
            SpawnKit("machine_generator.fbx", root.transform, new Vector3(11.5f, 0f, -2.5f), new Vector3(0f, -90f, 0f), 2.8f);

            var tilts = new Transform[12];
            var dusts = new Renderer[12];
            var frameMat = MakeCeramicMat(MarsPalette.MetalCeramic);
            var cellMat = MakeSolarCellMat(MarsPalette.SolarBlue);

            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 4; c++)
                {
                    int i = r * 4 + c;
                    Vector3 offset = new Vector3(-7.8f + c * 5.2f, 0f, -4.6f + r * 4.8f);
                    MakePrim(PrimitiveType.Cylinder, $"SolarMast_{i}", root.transform, offset + new Vector3(0f, 1.85f, 0f), new Vector3(0.42f, 1.85f, 0.42f), frameMat);

                    var wingPivot = new GameObject($"SolarWing_{i}");
                    wingPivot.transform.SetParent(root.transform, false);
                    wingPivot.transform.localPosition = offset + new Vector3(0f, 3.7f, 0f);

                    MakePrim(PrimitiveType.Cube, "PanelFrame", wingPivot.transform, Vector3.zero, new Vector3(4.5f, 0.16f, 2.9f), frameMat);
                    MakePrim(PrimitiveType.Cube, "PanelCells", wingPivot.transform, new Vector3(0f, 0.09f, 0f), new Vector3(4.25f, 0.08f, 2.65f), cellMat);

                    var dustMat = MakeTransparentMat(MarsPalette.StormFog, 0.15f);
                    var dustLayer = MakePrim(PrimitiveType.Cube, "DustOverlay", wingPivot.transform, new Vector3(0f, 0.15f, 0f), new Vector3(4.28f, 0.03f, 2.68f), dustMat);

                    tilts[i] = wingPivot.transform;
                    dusts[i] = dustLayer.GetComponent<Renderer>();
                }
            }

            vis.solarTilts = tilts;
            vis.dustOverlays = dusts;
            vis.ringRenderer = CreateGroundRing(root.transform, 11.5f, MarsPalette.PowerGold);
            return vis;
        }

        private static OutpostModuleVisual BuildShieldTowerModule(Transform parent)
        {
            var root = CreateModuleRoot("Module_ShieldTower", ModuleType.ShieldTower, new Vector3(-43f, 0f, 10f), new Vector3(9.5f, 0f, -2.5f), 14f, 13f, 14f, parent);
            var vis = root.GetComponent<OutpostModuleVisual>();

            SpawnKit("platform_high.fbx", root.transform, Vector3.zero, Vector3.zero, 4.4f);
            SpawnKit("machine_wireless.fbx", root.transform, new Vector3(0f, 0.8f, 0f), Vector3.zero, 6.2f);
            SpawnKit("machine_wirelessCable.fbx", root.transform, new Vector3(5.8f, 0f, 0f), new Vector3(0f, 90f, 0f), 3.6f);
            SpawnKit("machine_barrelLarge.fbx", root.transform, new Vector3(-5.6f, 0.45f, -4.0f), Vector3.zero, 3.2f);
            SpawnKit("satelliteDish.fbx", root.transform, new Vector3(-4.0f, 1.0f, 0f), new Vector3(0f, -60f, 0f), 3.4f);

            // Companion Relay Lattice Towers framing the perimeter (like NASA concept reference)
            SpawnKit("machine_wireless.fbx", parent, new Vector3(-40f, 0f, 44f), new Vector3(0f, 25f, 0f), 6.0f);
            SpawnKit("machine_wireless.fbx", parent, new Vector3(43f, 0f, 34f), new Vector3(0f, -30f, 0f), 6.0f);

            var emitter = MakePrim(PrimitiveType.Sphere, "ShieldOrb", root.transform, new Vector3(0f, 9.6f, 0f), Vector3.one * 0.95f, MakeEmissiveMat(MarsPalette.ShieldCyan, 1.4f));

            // Crisp ground-level shield perimeter ring circling the huge walkable mega-base
            var perimGo = new GameObject("ShieldPerimeterRing");
            perimGo.transform.SetParent(root.transform, false);
            perimGo.transform.localPosition = new Vector3(43f, 0.09f, 2f);
            var perimMf = perimGo.AddComponent<MeshFilter>();
            var perimMr = perimGo.AddComponent<MeshRenderer>();
            Mesh perimMesh = BuildHollowRingMesh(56.0f, 57.5f, 96);
            const string perimMeshPath = "Assets/Generated/Ring_ShieldPerimeter.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(perimMeshPath) != null) AssetDatabase.DeleteAsset(perimMeshPath);
            AssetDatabase.CreateAsset(perimMesh, perimMeshPath);
            perimMf.sharedMesh = perimMesh;
            perimMr.sharedMaterial = MakeTransparentMat(MarsPalette.ShieldCyan, 0.34f);
            perimMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 4 Rover-hauled Mars Regolith defense walls
            var regBlocks = new GameObject[4];
            var regMat = MakeMat(MarsPalette.TerrainRim);
            for (int i = 0; i < 4; i++)
            {
                var wall = MakePrim(PrimitiveType.Cube, $"RegolithShieldWall_{i}", root.transform, new Vector3(7.5f, 1.35f, -5.5f + i * 3.8f), new Vector3(2.4f, 2.7f, 3.2f), regMat);
                wall.transform.localRotation = Quaternion.Euler(0f, i * 11f, 0f);
                regBlocks[i] = wall;
            }

            vis.shieldDome = perimGo.transform;
            vis.shieldDomeRenderer = perimMr;
            vis.regolithBlocks = regBlocks;
            vis.statusBeacons = new[] { emitter.GetComponent<Renderer>() };
            vis.ringRenderer = CreateGroundRing(root.transform, 9.4f, MarsPalette.ShieldCyan);
            return vis;
        }

        private static OutpostModuleVisual BuildCommsLabAndRocket(Transform parent)
        {
            var root = CreateModuleRoot("Module_CommsLab", ModuleType.CommsLab, new Vector3(28f, 0f, 30f), new Vector3(11.5f, 0f, -5.5f), 2.8f, 4.0f, 2.8f, parent, useSeparateInteractKiosk: true);
            var vis = root.GetComponent<OutpostModuleVisual>();

            // Walkable Octagonal NASA Comms Pod with closed roof & Deep-Space Satellite Dish mounted cleanly on top!
            var nePod = BuildOctagonalMarsPod(root.transform, "Pod_NorthEastComms", Vector3.zero, 8.4f, 5.9f, withSkylight: true, tunnelAngles: new[] { 180, 270 }, airlockAngles: new[] { 90 });
            PopulateCommsLabInterior(nePod.transform);
            SpawnKit("satelliteDish_detailed.fbx", root.transform, new Vector3(8.0f, 0f, 8.2f), new Vector3(0f, 35f, 0f), 3.4f);

            var dishPivot = new GameObject("CommsDishPivot");
            var neWalk = nePod.GetComponent<WalkablePodInterior>();
            Transform dishParent = (neWalk != null && neWalk.roofGroup != null) ? neWalk.roofGroup.transform : root.transform;
            dishPivot.transform.SetParent(dishParent, false);
            dishPivot.transform.localPosition = new Vector3(0f, 7.65f, 0f);
            SpawnKit("satelliteDish_large.fbx", dishPivot.transform, Vector3.zero, new Vector3(0f, 25f, 0f), 4.6f);

            var pulse = MakePrim(PrimitiveType.Sphere, "EarthRadioPulse", root.transform, new Vector3(0f, 12.2f, 0f), Vector3.one * 1.5f, MakeEmissiveMat(MarsPalette.SciencePurple, 1.8f));
            Object.DestroyImmediate(pulse.GetComponent<Collider>());
            pulse.SetActive(false);

            var beacon = MakePrim(PrimitiveType.Sphere, "LabBeacon", root.transform, new Vector3(11.5f, 4.4f, -5.5f), Vector3.one * 0.50f, MakeEmissiveMat(MarsPalette.SciencePurple));

            // Towering Artemis Mars Ascent Rocket on grand Launch Pad at (38, 0, -34)
            var pad = new GameObject("MarsLandingPad");
            pad.transform.SetParent(parent, false);
            pad.transform.position = new Vector3(38f, 0f, -34f);
            SpawnKit("platform_large.fbx", pad.transform, Vector3.zero, Vector3.zero, 5.8f);
            SpawnKit("stairs.fbx", pad.transform, new Vector3(-8.8f, 0f, 0f), new Vector3(0f, -90f, 0f), 3.2f);
            SpawnKit("machine_barrel.fbx", pad.transform, new Vector3(-6.8f, 0.5f, 5.4f), Vector3.zero, 3.1f);
            SpawnKit("machine_barrelLarge.fbx", pad.transform, new Vector3(7.4f, 0.5f, -4.8f), Vector3.zero, 3.2f);
            SpawnKit("rocket_baseA.fbx", pad.transform, new Vector3(0f, 0.5f, 0f), Vector3.zero, 4.8f);
            SpawnKit("rocket_finsA.fbx", pad.transform, new Vector3(0f, 0.5f, 0f), Vector3.zero, 4.8f);
            SpawnKit("rocket_fuelA.fbx", pad.transform, new Vector3(0f, 5.3f, 0f), Vector3.zero, 4.8f);
            SpawnKit("rocket_sidesA.fbx", pad.transform, new Vector3(0f, 10.1f, 0f), Vector3.zero, 4.8f);
            SpawnKit("rocket_topA.fbx", pad.transform, new Vector3(0f, 14.9f, 0f), Vector3.zero, 4.8f);

            vis.dishHead = dishPivot.transform;
            vis.radioPulseSphere = pulse.transform;
            vis.statusBeacons = new[] { beacon.GetComponent<Renderer>() };
            vis.ringRenderer = CreateGroundRing(root.transform, 9.2f, MarsPalette.SciencePurple);
            return vis;
        }

        private static void BuildExpandedOutpostFacilities(Transform parent)
        {
            // 1. Supply Cargo Dropship Pad (East of Cargo Airlock Pod)
            var cargoPad = new GameObject("CargoDropshipPad");
            cargoPad.transform.SetParent(parent, false);
            cargoPad.transform.position = new Vector3(60f, 0f, -16f);
            SpawnKit("platform_large.fbx", cargoPad.transform, Vector3.zero, Vector3.zero, 5.2f);
            SpawnKit("craft_cargoA.fbx", cargoPad.transform, new Vector3(0f, 0.65f, 0f), new Vector3(0f, -35f, 0f), 4.6f);
            SpawnKit("stairs.fbx", cargoPad.transform, new Vector3(-8.4f, 0f, 3.2f), new Vector3(0f, -90f, 0f), 3.0f);
            SpawnKit("machine_barrelLarge.fbx", cargoPad.transform, new Vector3(6.8f, 0.5f, 5.4f), Vector3.zero, 3.1f);
            SpawnKit("machine_barrel.fbx", cargoPad.transform, new Vector3(4.8f, 0.5f, 6.4f), Vector3.zero, 3.1f);

            // 2. North-West Ice & Crystal Field Outpost Pod
            var nwPod = new GameObject("IceFieldResearchPod");
            nwPod.transform.SetParent(parent, false);
            float nwY = MarsTerrainBuilder.SampleHeight(-40f, 34f);
            nwPod.transform.position = new Vector3(-40f, nwY, 34f);
            SpawnKit("platform_low.fbx", nwPod.transform, Vector3.zero, new Vector3(0f, 25f, 0f), 4.3f);
            SpawnKit("hangar_smallA.fbx", nwPod.transform, new Vector3(0f, 0.35f, 0f), new Vector3(0f, 130f, 0f), 4.0f);
            SpawnKit("desk_computer.fbx", nwPod.transform, new Vector3(5.2f, 0.35f, -3.4f), new Vector3(0f, -45f, 0f), 2.8f);
            SpawnKit("machine_generator.fbx", nwPod.transform, new Vector3(-5.4f, 0.35f, 3.6f), Vector3.zero, 2.8f);

            // 3. North-East Meteor Crater Science Camp
            var metPod = new GameObject("MeteorScienceCamp");
            metPod.transform.SetParent(parent, false);
            float metY = MarsTerrainBuilder.SampleHeight(37f, 36f);
            metPod.transform.position = new Vector3(37f, metY, 36f);
            SpawnKit("platform_low.fbx", metPod.transform, Vector3.zero, new Vector3(0f, -30f, 0f), 4.0f);
            SpawnKit("hangar_smallA.fbx", metPod.transform, new Vector3(0f, 0.35f, 0f), new Vector3(0f, 40f, 0f), 3.7f);
            SpawnKit("satelliteDish.fbx", metPod.transform, new Vector3(-4.6f, 0.35f, -3.2f), new Vector3(0f, 180f, 0f), 2.7f);

            // 4. Base Perimeter Walkway Light Pylons
            Vector3[] pylonCoords =
            {
                new Vector3(13.5f, 0f, 14.5f),
                new Vector3(-16.0f, 0f, 19.0f),
                new Vector3(22.0f, 0f, -11.5f),
                new Vector3(-13.5f, 0f, -17.5f),
                new Vector3(38.0f, 0f, -17.0f),
                new Vector3(38.0f, 0f, -1.5f),
                new Vector3(-32.0f, 0f, 26.0f),
                new Vector3(14.0f, 0f, 30.0f),
                new Vector3(25.0f, 0f, 28.0f),
                new Vector3(-25.0f, 0f, -6.0f)
            };
            var poleMat = MakeMat(MarsPalette.MetalDark);
            var glowMat = MakeEmissiveMat(MarsPalette.AccentOrange, 1.6f);
            for (int i = 0; i < pylonCoords.Length; i++)
            {
                Vector3 p = pylonCoords[i];
                p.y = MarsTerrainBuilder.SampleHeight(p.x, p.z);
                var lamp = new GameObject($"BaseLightPylon_{i}");
                lamp.transform.SetParent(parent, false);
                lamp.transform.position = p;
                MakePrim(PrimitiveType.Cylinder, "Pole", lamp.transform, new Vector3(0f, 2.3f, 0f), new Vector3(0.26f, 2.3f, 0.26f), poleMat);
                var head = MakePrim(PrimitiveType.Sphere, "BeaconHead", lamp.transform, new Vector3(0f, 4.8f, 0f), Vector3.one * 0.65f, glowMat);
                foreach (var c in lamp.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                var lGo = new GameObject("NightFloodLight");
                lGo.transform.SetParent(head.transform, false);
                var pt = lGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.range = 20f;
                pt.intensity = 2.4f;
                pt.color = new Color(1.0f, 0.86f, 0.62f);
                pt.enabled = false;
            }
        }

        private static BaseNightAndVfxController SetupNightAndVfx(Transform outpostCenter)
        {
            var ctrl = outpostCenter.gameObject.AddComponent<BaseNightAndVfxController>();

            var nightLights = new System.Collections.Generic.List<Light>();
            var winRenderers = new System.Collections.Generic.List<Renderer>();
            foreach (Transform t in outpostCenter.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "NightFloodLight")
                {
                    var l = t.GetComponent<Light>();
                    if (l != null) nightLights.Add(l);
                }
                else if (t.name == "WindowGlass")
                {
                    var r = t.GetComponent<Renderer>();
                    if (r != null) winRenderers.Add(r);
                }
                else if (t.name == "CommsDishPivot")
                {
                    ctrl.commsDishPivot = t;
                }
            }
            ctrl.exteriorNightLights = nightLights.ToArray();
            ctrl.litWindowRenderers = winRenderers.ToArray();

            var laserGo = new GameObject("SuperCamLaserBeam");
            laserGo.transform.SetParent(outpostCenter, false);
            var lr = laserGo.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.startWidth = 0.14f;
            lr.endWidth = 0.05f;
            lr.material = MakeEmissiveMat(new Color(0.15f, 0.95f, 1.0f), 2.5f);
            lr.enabled = false;
            ctrl.laserLine = lr;

            var meteorGo = MakePrim(PrimitiveType.Sphere, "MeteorFireball", outpostCenter, new Vector3(11.5f, 45f, -2.5f), Vector3.one * 1.6f, MakeEmissiveMat(new Color(1.0f, 0.42f, 0.08f), 3.0f));
            Object.DestroyImmediate(meteorGo.GetComponent<Collider>());
            var mLight = meteorGo.AddComponent<Light>();
            mLight.type = LightType.Point;
            mLight.range = 24f;
            mLight.intensity = 4.0f;
            mLight.color = new Color(1f, 0.48f, 0.12f);
            meteorGo.SetActive(false);
            ctrl.meteorFireball = meteorGo.transform;
            ctrl.meteorFlashLight = mLight;

            return ctrl;
        }

        private static void BuildCrystalScanOutcrops(Transform root)
        {
            var crystalCoords = new (Vector3 pos, string uz, string en, bool ice, string fbx)[]
            {
                (new Vector3(22f, 0f, -10f), "Sulfat Kristali (Jezero)", "Hydrated Sulfate Crystal", false, "rock_crystals.fbx"),
                (new Vector3(-26f, 0f, 22f), "Muzlik Kvarsi Tomiri", "Subsurface Ice Quartz", true, "rock_crystalsLargeA.fbx"),
                (new Vector3(-38f, 0f, -28f), "Magmatik Olivin Kristali", "Igneous Olivine Crystal", false, "rock_crystals.fbx"),
                (new Vector3(34f, 0f, 16f), "Yer Osti Muz Qatlami", "Frost-Locked Siltstone", true, "rock_crystalsLargeA.fbx"),
                (new Vector3(0f, 0f, 39f), "Ko'l Karbonat Kristali", "Ancient Lake Carbonate", true, "rock_crystals.fbx")
            };

            var grp = new GameObject("JezeroCrystals");
            grp.transform.SetParent(root, false);

            for (int i = 0; i < crystalCoords.Length; i++)
            {
                var c = crystalCoords[i];
                var go = new GameObject($"CrystalOutcrop_{i}");
                go.transform.SetParent(grp.transform, false);
                float y = MarsTerrainBuilder.SampleHeight(c.pos.x, c.pos.z);
                go.transform.position = new Vector3(c.pos.x, y, c.pos.z);

                var bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 1.5f, 0f);
                bc.size = new Vector3(4.2f, 3.0f, 4.2f);

                SpawnKit(c.fbx, go.transform, Vector3.zero, new Vector3(0f, i * 57f, 0f), 3.1f);
                var spot = new GameObject("ApproachSpot");
                spot.transform.SetParent(go.transform, false);
                spot.transform.localPosition = new Vector3(0f, 0f, -3.4f);

                var target = go.AddComponent<CrystalScanTarget>();
                target.sampleNameUz = c.uz;
                target.sampleNameEn = c.en;
                target.yieldsWaterIce = c.ice;
                target.approachSpot = spot.transform;
                target.ringRenderer = CreateGroundRing(go.transform, 3.4f, c.ice ? MarsPalette.ShieldCyan : MarsPalette.SciencePurple);
            }
        }

        private static void BuildOutdoorEngineeringTargets(Transform root, BaseNightAndVfxController nightVfx)
        {
            var grp = new GameObject("OutdoorEngineeringTargets");
            grp.transform.SetParent(root, false);

            // 1. Manual Antenna Spacewalk Alignment Kiosk
            var ant = CreateEngineeringProp(grp.transform, "AntennaRepairKiosk", OutdoorToolKind.AntennaManualAlign,
                new Vector3(38.5f, 0f, 24.5f), new Vector3(-3.0f, 0f, -2.8f), MarsPalette.ShieldCyan);
            SpawnKit("machine_wireless.fbx", ant.transform, Vector3.zero, Vector3.zero, 2.8f);
            ant.indicatorRenderer = MakePrim(PrimitiveType.Sphere, "AntBeacon", ant.transform, new Vector3(0f, 3.6f, 0f), Vector3.one * 0.55f, MakeEmissiveMat(MarsPalette.ShieldCyan, 1.4f)).GetComponent<Renderer>();

            // 2. Meteor Hull Impact Repair Site
            var met = CreateEngineeringProp(grp.transform, "MeteorRepairSite", OutdoorToolKind.MeteorRepairSite,
                new Vector3(11.5f, 0f, -2.5f), new Vector3(-3.2f, 0f, -2.5f), MarsPalette.AccentOrange);
            SpawnKit("crater.fbx", met.transform, new Vector3(0f, 0.05f, 0f), Vector3.zero, 2.5f);
            SpawnKit("meteor_detailed.fbx", met.transform, new Vector3(0.4f, 0.35f, 0.2f), new Vector3(18f, 40f, -15f), 1.6f);
            var spark = MakePrim(PrimitiveType.Sphere, "MeteorWarningSpark", met.transform, new Vector3(0f, 1.9f, 0f), Vector3.one * 0.72f, MakeEmissiveMat(new Color(1f, 0.28f, 0.10f), 2.4f));
            Object.DestroyImmediate(spark.GetComponent<Collider>());
            spark.SetActive(false);
            met.indicatorRenderer = spark.GetComponent<Renderer>();
            if (nightVfx != null) nightVfx.meteorWarningSpark = spark;

            // 3. NASA Golden Historical Time Capsule Monument (Central Plaza)
            var cap = CreateEngineeringProp(grp.transform, "GoldenTimeCapsuleMonument", OutdoorToolKind.TimeCapsuleMonument,
                new Vector3(-7.0f, 0f, -14.8f), new Vector3(0f, 0f, -3.4f), MarsPalette.PowerGold);
            SpawnKit("platform_low.fbx", cap.transform, Vector3.zero, Vector3.zero, 1.8f);
            var goldPed = MakePrim(PrimitiveType.Cylinder, "Pedestal", cap.transform, new Vector3(0f, 0.9f, 0f), new Vector3(1.1f, 0.8f, 1.1f), MakeMat(MarsPalette.MetalDark));
            var capsule = MakePrim(PrimitiveType.Capsule, "GoldenCapsule", cap.transform, new Vector3(0f, 2.35f, 0f), new Vector3(0.85f, 0.95f, 0.85f), MakeEmissiveMat(MarsPalette.PowerGold, 1.5f));
            Object.DestroyImmediate(goldPed.GetComponent<Collider>());
            Object.DestroyImmediate(capsule.GetComponent<Collider>());
            cap.indicatorRenderer = capsule.GetComponent<Renderer>();

            // 4. Outdoor Sabatier Return-Rocket Fuel Plant beside Launch Pad
            var sab = CreateEngineeringProp(grp.transform, "SabatierFuelReactor", OutdoorToolKind.SabatierFuelPlant,
                new Vector3(26.5f, 0f, -29.0f), new Vector3(-3.6f, 0f, 1.0f), new Color(1.0f, 0.52f, 0.16f));
            SpawnKit("machine_generatorLarge.fbx", sab.transform, Vector3.zero, new Vector3(0f, 45f, 0f), 2.9f);
            var tankA = MakePrim(PrimitiveType.Cylinder, "MethaneTankA", sab.transform, new Vector3(-1.4f, 1.5f, 1.4f), new Vector3(0.9f, 1.4f, 0.9f), MakeMat(MarsPalette.AccentOrange));
            var tankB = MakePrim(PrimitiveType.Cylinder, "LoxTankB", sab.transform, new Vector3(1.4f, 1.5f, -1.4f), new Vector3(0.9f, 1.4f, 0.9f), MakeMat(MarsPalette.ShieldCyan));
            Object.DestroyImmediate(tankA.GetComponent<Collider>());
            Object.DestroyImmediate(tankB.GetComponent<Collider>());
            sab.indicatorRenderer = MakePrim(PrimitiveType.Sphere, "SabatierBeacon", sab.transform, new Vector3(0f, 3.8f, 0f), Vector3.one * 0.55f, MakeEmissiveMat(MarsPalette.PowerGold, 1.5f)).GetComponent<Renderer>();
        }

        private static OutdoorEngineeringTarget CreateEngineeringProp(
            Transform parent, string goName, OutdoorToolKind kind, Vector3 xzPos, Vector3 approachOffset, Color ringColor)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);
            float y = MarsTerrainBuilder.SampleHeight(xzPos.x, xzPos.z);
            go.transform.position = new Vector3(xzPos.x, y, xzPos.z);

            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 1.8f, 0f);
            bc.size = new Vector3(4.8f, 3.6f, 4.8f);

            var spot = new GameObject("ApproachSpot");
            spot.transform.SetParent(go.transform, false);
            spot.transform.localPosition = approachOffset;

            var eng = go.AddComponent<OutdoorEngineeringTarget>();
            eng.toolKind = kind;
            eng.approachSpot = spot.transform;
            eng.ringRenderer = CreateGroundRing(go.transform, 3.8f, ringColor);
            return eng;
        }

        // -------------------- ENVIRONMENT & CHARACTERS --------------------

        private static void ScatterMarsCratersAndRocks(Transform root)
        {
            // Ice Mining Crater (-50, 36)
            float iceY = MarsTerrainBuilder.SampleHeight(-50f, 36f);
            SpawnKit("craterLarge.fbx", root, new Vector3(-50f, iceY + 0.1f, 36f), Vector3.zero, 4.4f);
            SpawnKit("rock_crystalsLargeA.fbx", root, new Vector3(-50f, iceY + 0.25f, 36f), new Vector3(0f, 25f, 0f), 3.4f);
            SpawnKit("rock_crystals.fbx", root, new Vector3(-45.5f, iceY + 0.35f, 32.5f), new Vector3(0f, 110f, 0f), 2.7f);
            SpawnKit("rock_crystals.fbx", root, new Vector3(-54.0f, iceY + 0.35f, 38.5f), new Vector3(0f, 210f, 0f), 2.5f);

            // Regolith Dig Crater (50, -32)
            float regY = MarsTerrainBuilder.SampleHeight(50f, -32f);
            SpawnKit("craterLarge.fbx", root, new Vector3(50f, regY + 0.1f, -32f), new Vector3(0f, 40f, 0f), 4.2f);
            SpawnKit("rock_largeA.fbx", root, new Vector3(50.5f, regY + 0.25f, -32.2f), Vector3.zero, 3.1f);
            SpawnKit("rock_largeB.fbx", root, new Vector3(45.5f, regY + 0.35f, -29.2f), new Vector3(0f, 70f, 0f), 2.6f);

            // Meteor Impact Site (44, 42)
            float metY = MarsTerrainBuilder.SampleHeight(44f, 42f);
            SpawnKit("craterLarge.fbx", root, new Vector3(44f, metY + 0.1f, 42f), new Vector3(0f, 80f, 0f), 4.0f);
            SpawnKit("meteor_detailed.fbx", root, new Vector3(44f, metY + 0.45f, 42f), new Vector3(14f, 30f, -10f), 3.1f);
            SpawnKit("rock_crystalsLargeA.fbx", root, new Vector3(40.5f, metY + 0.30f, 39.2f), new Vector3(0f, 50f, 0f), 2.3f);

            // Wide Jezero Crater rocks, crystals & crater formations (r = 58m..98m)
            string[] rockModels = { "rock.fbx", "rock_largeA.fbx", "rock_largeB.fbx", "rocks_smallA.fbx", "rocks_smallB.fbx", "crater.fbx", "rock_crystals.fbx" };
            Random.InitState(2026);
            for (int i = 0; i < 68; i++)
            {
                float angle = (i / 68f) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                float radius = Random.Range(58f, 98f);
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                float y = MarsTerrainBuilder.SampleHeight(x, z);
                string model = rockModels[i % rockModels.Length];
                float scale = Random.Range(2.0f, 4.6f);
                SpawnKit(model, root, new Vector3(x, y - 0.1f, z), new Vector3(0f, Random.Range(0f, 360f), 0f), scale);
            }
        }

        private static AstronautController BuildAstronaut(Transform root)
        {
            var go = new GameObject("AstronautPlayer");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(-2.0f, 0.15f, -13.2f);

            var cc = go.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 1.68f, 0f);
            cc.radius = 0.72f;
            cc.height = 3.35f;
            cc.stepOffset = 0.42f;
            cc.slopeLimit = 48f;
            cc.skinWidth = 0.06f;
            cc.minMoveDistance = 0f;

            var visPivot = new GameObject("VisualRoot");
            visPivot.transform.SetParent(go.transform, false);

            Color[] heroVisors =
            {
                MarsPalette.PowerGold,
                MarsPalette.ShieldCyan,
                MarsPalette.AccentOrange,
                MarsPalette.LifeGreen
            };

            var heroModels = new GameObject[AstronautRigSetup.HeroPaths.Length];
            var heroAnims = new Animator[AstronautRigSetup.HeroPaths.Length];
            for (int i = 0; i < AstronautRigSetup.HeroPaths.Length; i++)
            {
                string fbx = AstronautRigSetup.HeroPaths[i];
                var m = SpawnAnimatedAstronaut(fbx, visPivot.transform, AstronautRigSetup.GetControllerForFbx(fbx), 3.35f, heroVisors[i]);
                m.name = $"HeroVariant_{i}";
                m.SetActive(i == 0);
                heroModels[i] = m;
                heroAnims[i] = m.GetComponent<Animator>();
            }

            var dust = CreateFootDustParticles(go.transform);
            var marker = MakePrim(PrimitiveType.Cylinder, "MoveClickMarker", root, Vector3.zero, new Vector3(1.55f, 0.06f, 1.55f), MakeEmissiveMat(MarsPalette.PowerGold, 1.2f));
            Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.SetActive(false);

            var ctrl = go.AddComponent<AstronautController>();
            ctrl.visualRoot = visPivot.transform;
            ctrl.heroModels = heroModels;
            ctrl.heroAnimators = heroAnims;
            ctrl.animator = heroAnims[0];
            ctrl.footDustParticles = dust;
            ctrl.clickMarker = marker.transform;
            return ctrl;
        }

        private static HeroShowcaseStage BuildHeroShowcaseStage(Transform root)
        {
            var stageGo = new GameObject("HeroShowcaseStage");
            stageGo.transform.SetParent(root, false);
            float y = MarsTerrainBuilder.SampleHeight(-9.5f, -35.5f);
            stageGo.transform.position = new Vector3(-9.5f, y + 0.05f, -35.5f);
            stageGo.transform.rotation = Quaternion.Euler(0f, 200f, 0f);

            var stage = stageGo.AddComponent<HeroShowcaseStage>();

            Color[] heroAccents =
            {
                MarsPalette.PowerGold,
                MarsPalette.ShieldCyan,
                MarsPalette.AccentOrange,
                MarsPalette.LifeGreen
            };
            stage.heroAccentColors = heroAccents;

            // Slight curved semi-circle lineup facing the registration camera cleanly on the RIGHT side of screen
            Vector3[] slots =
            {
                new Vector3(-2.65f, 0.20f, 0.35f),
                new Vector3(-0.90f, 0.20f, -0.10f),
                new Vector3(0.90f, 0.20f, -0.10f),
                new Vector3(2.65f, 0.20f, 0.35f)
            };

            var metalMat = MakeMat(MarsPalette.MetalDark);
            for (int i = 0; i < AstronautRigSetup.HeroPaths.Length && i < 4; i++)
            {
                // Glowing circular Mars turntable pedestal
                var padGo = MakePrim(PrimitiveType.Cylinder, $"HeroPad_{i}", stageGo.transform,
                    new Vector3(slots[i].x, 0.08f, slots[i].z), new Vector3(1.55f, 0.08f, 1.55f), metalMat);
                Object.DestroyImmediate(padGo.GetComponent<Collider>());

                var ringGo = MakePrim(PrimitiveType.Cylinder, $"HeroPadRing_{i}", stageGo.transform,
                    new Vector3(slots[i].x, 0.14f, slots[i].z), new Vector3(1.66f, 0.025f, 1.66f), MakeEmissiveMat(heroAccents[i], 1.4f));
                Object.DestroyImmediate(ringGo.GetComponent<Collider>());
                stage.padRings[i] = ringGo.GetComponent<Renderer>();

                // Spinning astronaut holder
                var spinner = new GameObject($"ShowcaseHero_{i}");
                spinner.transform.SetParent(stageGo.transform, false);
                spinner.transform.localPosition = slots[i];
                spinner.transform.localRotation = Quaternion.Euler(0f, (i - 1.5f) * -10f, 0f);

                string fbx = AstronautRigSetup.HeroPaths[i];
                SpawnAnimatedAstronaut(fbx, spinner.transform, AstronautRigSetup.GetControllerForFbx(fbx), 3.30f, heroAccents[i]);

                var bc = spinner.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 1.65f, 0f);
                bc.size = new Vector3(1.35f, 3.35f, 1.35f);

                stage.heroSpinners[i] = spinner.transform;
                stage.heroAnimators[i] = spinner.GetComponentInChildren<Animator>();
                stage.hitColliders[i] = bc;
                stage.baseLocalPositions[i] = slots[i];
            }

            // Dedicated key light + rim light highlighting the selected Astronaut on stage
            var spotGo = new GameObject("ShowcaseKeyLight");
            spotGo.transform.SetParent(stageGo.transform, false);
            spotGo.transform.localPosition = slots[0] + new Vector3(0f, 4.4f, 1.4f);
            var pt = spotGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.range = 12f;
            pt.intensity = 3.2f;
            pt.color = new Color(1.0f, 0.96f, 0.90f);
            stage.selectionSpotlight = pt;

            var rimGo = new GameObject("ShowcaseRimLight");
            rimGo.transform.SetParent(stageGo.transform, false);
            rimGo.transform.localPosition = new Vector3(0f, 4.2f, -2.4f);
            var rimPt = rimGo.AddComponent<Light>();
            rimPt.type = LightType.Point;
            rimPt.range = 14f;
            rimPt.intensity = 2.4f;
            rimPt.color = new Color(0.50f, 0.86f, 1.0f);

            return stage;
        }

        private static FieldLandmarkInteractable[] BuildCraterFieldLandmarks(Transform root)
        {
            var list = new System.Collections.Generic.List<FieldLandmarkInteractable>();

            list.Add(CreateLandmark(root, "Landmark_IceCoreDrill", FieldLandmarkType.IceCoreDrill,
                new Vector3(-44f, 0f, 27f), new Vector3(3.8f, 0f, -3.5f),
                "machine_wireless.fbx", 2.4f, MarsPalette.ShieldCyan, 0f, 5f, 0f, 8f, false));

            list.Add(CreateLandmark(root, "Landmark_MeteorSite", FieldLandmarkType.MeteorSampleSite,
                new Vector3(41f, 0f, 38f), new Vector3(-3.8f, 0f, -3.2f),
                "meteor_detailed.fbx", 2.8f, MarsPalette.SciencePurple, 0f, 0f, 4f, 10f, false));

            list.Add(CreateLandmark(root, "Landmark_LakebedFossil", FieldLandmarkType.AncientLakebedFossil,
                new Vector3(12f, 0f, 47f), new Vector3(-2.5f, 0f, -3.8f),
                "rock_crystalsLargeA.fbx", 2.8f, MarsPalette.LifeGreen, 0f, 2f, 0f, 9f, false));

            list.Add(CreateLandmark(root, "Landmark_WeatherMast", FieldLandmarkType.MarsWeatherMast,
                new Vector3(-42f, 0f, -12f), new Vector3(4.0f, 0f, 1.5f),
                "satelliteDish_detailed.fbx", 2.6f, MarsPalette.PowerGold, 6f, 0f, 0f, 6f, false));

            list.Add(CreateLandmark(root, "Landmark_RegolithQuarry", FieldLandmarkType.RegolithQuarry,
                new Vector3(46f, 0f, -26f), new Vector3(-4.0f, 0f, 2.5f),
                "rock_largeA.fbx", 3.0f, MarsPalette.AccentOrange, 0f, 0f, 8f, 5f, true));

            list.Add(CreateLandmark(root, "Landmark_SupplyCrate", FieldLandmarkType.SupplyDropCrate,
                new Vector3(41f, 0f, -4f), new Vector3(-3.5f, 0f, 2.0f),
                "machine_barrelLarge.fbx", 2.8f, MarsPalette.PowerGold, 8f, 6f, 0f, 4f, false));

            return list.ToArray();
        }

        private static FieldLandmarkInteractable CreateLandmark(
            Transform parent, string goName, FieldLandmarkType type, Vector3 xzPos, Vector3 approachOffset,
            string propFbx, float propScale, Color glowColor,
            float rPower, float rLife, float rShield, float rScience, bool grantRegolith)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);
            float y = MarsTerrainBuilder.SampleHeight(xzPos.x, xzPos.z);
            go.transform.position = new Vector3(xzPos.x, y, xzPos.z);

            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 2.2f, 0f);
            bc.size = new Vector3(5.5f, 4.4f, 5.5f);

            SpawnKit("platform_low.fbx", go.transform, Vector3.zero, Vector3.zero, 2.2f);
            SpawnKit(propFbx, go.transform, new Vector3(0f, 0.25f, 0f), Vector3.zero, propScale);

            var spinPivot = new GameObject("ScannerSpinner");
            spinPivot.transform.SetParent(go.transform, false);
            spinPivot.transform.localPosition = new Vector3(0f, 3.8f, 0f);
            var barMat = MakeMat(MarsPalette.MetalCeramic);
            MakePrim(PrimitiveType.Cube, "CrossBar", spinPivot.transform, Vector3.zero, new Vector3(1.8f, 0.14f, 0.18f), barMat);
            var orb = MakePrim(PrimitiveType.Sphere, "LandmarkBeacon", spinPivot.transform, new Vector3(0f, 0.45f, 0f), Vector3.one * 0.65f, MakeEmissiveMat(glowColor, 1.5f));
            foreach (var c in spinPivot.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            var spot = new GameObject("ApproachSpot");
            spot.transform.SetParent(go.transform, false);
            spot.transform.localPosition = approachOffset;

            var lm = go.AddComponent<FieldLandmarkInteractable>();
            lm.landmarkType = type;
            lm.interactionSpot = spot.transform;
            lm.animatedSpinner = spinPivot.transform;
            lm.beaconRenderer = orb.GetComponent<Renderer>();
            lm.ringRenderer = CreateGroundRing(go.transform, 4.2f, glowColor);
            lm.rewardPower = rPower;
            lm.rewardLife = rLife;
            lm.rewardShield = rShield;
            lm.rewardScience = rScience;
            lm.grantRegolithBlock = grantRegolith;
            return lm;
        }

        private static MarsRoverController BuildRover(Transform root)
        {
            var go = new GameObject("MarsRover");
            go.transform.SetParent(root, false);
            float y = MarsTerrainBuilder.SampleHeight(-27f, -33f);
            go.transform.position = new Vector3(-27f, y + 0.1f, -33f);
            go.transform.rotation = Quaternion.Euler(0f, 38f, 0f);

            SpawnKit("rover.fbx", go.transform, Vector3.zero, Vector3.zero, 3.6f);

            // Companion parked Colony Rovers around the courtyard
            SpawnKit("rover.fbx", root, new Vector3(22f, 0.1f, -22f), new Vector3(0f, -48f, 0f), 3.4f);
            SpawnKit("rover.fbx", root, new Vector3(-40f, 0.1f, -4f), new Vector3(0f, 115f, 0f), 3.3f);

            var beam = go.AddComponent<LineRenderer>();
            beam.positionCount = 2;
            beam.startWidth = 0.20f;
            beam.endWidth = 0.09f;
            beam.material = MakeEmissiveMat(MarsPalette.ShieldCyan, 2f);
            beam.enabled = false;

            var wheelDust = CreateFootDustParticles(go.transform);
            var ctrl = go.AddComponent<MarsRoverController>();
            ctrl.workBeam = beam;
            ctrl.wheelDust = wheelDust;
            return ctrl;
        }

        private static void BuildAutonomousCrew(Transform root, Transform playerTarget)
        {
            var crewGroup = new GameObject("MarsCrewmates");
            crewGroup.transform.SetParent(root, false);

            // 10 Lively Human Crew Astronauts patrolling cleanly along courtyards OUTSIDE the bigger 8-pod network
            SpawnCrewMember(crewGroup.transform, "Crew_FrontAirlock_Lyra", AstronautRigSetup.MedicFbxPath, playerTarget,
                new[] { new Vector3(-9.5f, 0f, -12.0f), new Vector3(0f, 0f, -15.5f), new Vector3(11.0f, 0f, -11.5f), new Vector3(12.5f, 0f, -18.5f) }, 3.8f, MarsPalette.LifeGreen);

            SpawnCrewMember(crewGroup.transform, "Crew_CourtyardSW_Marco", AstronautRigSetup.TechFbxPath, playerTarget,
                new[] { new Vector3(-26.0f, 0f, -32.0f), new Vector3(-16.0f, 0f, -32.5f), new Vector3(-11.0f, 0f, -22.5f), new Vector3(-34.0f, 0f, -22.0f) }, 4.0f, MarsPalette.PowerGold);

            SpawnCrewMember(crewGroup.transform, "Crew_ShieldRelay_Orion", AstronautRigSetup.RangerFbxPath, playerTarget,
                new[] { new Vector3(-39.0f, 0f, 15.0f), new Vector3(-39.5f, 0f, 27.0f), new Vector3(-49.0f, 0f, 18.0f), new Vector3(-39.5f, 0f, 1.0f) }, 4.1f, MarsPalette.ShieldCyan);

            SpawnCrewMember(crewGroup.transform, "Crew_PadOps_Vega", AstronautRigSetup.PilotFbxPath, playerTarget,
                new[] { new Vector3(22.0f, 0f, -15.5f), new Vector3(26.5f, 0f, -30.0f), new Vector3(36.0f, 0f, -21.5f), new Vector3(29.0f, 0f, -11.5f) }, 4.0f, MarsPalette.AccentOrange);

            SpawnCrewMember(crewGroup.transform, "Crew_NorthPlaza_Nova", AstronautRigSetup.ScienceFbxPath, playerTarget,
                new[] { new Vector3(-14.0f, 0f, 13.0f), new Vector3(-14.0f, 0f, 22.0f), new Vector3(-5.0f, 0f, 16.5f), new Vector3(-9.5f, 0f, 11.5f) }, 3.9f, MarsPalette.SciencePurple);

            SpawnCrewMember(crewGroup.transform, "Crew_CargoAirlock_Leo", AstronautRigSetup.TechFbxPath, playerTarget,
                new[] { new Vector3(52.0f, 0f, -4.5f), new Vector3(55.0f, 0f, -22.5f), new Vector3(64.0f, 0f, -24.5f), new Vector3(57.0f, 0f, -2.5f) }, 4.0f, MarsPalette.PowerGold);

            SpawnCrewMember(crewGroup.transform, "Crew_IceGeo_Atlas", AstronautRigSetup.CommanderFbxPath, playerTarget,
                new[] { new Vector3(-32.5f, 0f, 42.5f), new Vector3(-42.0f, 0f, 48.0f), new Vector3(-50.0f, 0f, 38.0f), new Vector3(-39.0f, 0f, 30.0f) }, 3.9f, MarsPalette.ShieldCyan);

            SpawnCrewMember(crewGroup.transform, "Crew_SolarTech_Elena", AstronautRigSetup.ScienceFbxPath, playerTarget,
                new[] { new Vector3(-16.0f, 0f, 41.0f), new Vector3(-14.0f, 0f, 59.0f), new Vector3(15.0f, 0f, 59.5f), new Vector3(16.0f, 0f, 41.0f) }, 3.8f, MarsPalette.PowerGold);

            SpawnCrewMember(crewGroup.transform, "Crew_CommsEng_Kael", AstronautRigSetup.RangerFbxPath, playerTarget,
                new[] { new Vector3(39.0f, 0f, 10.5f), new Vector3(41.5f, 0f, 29.5f), new Vector3(35.0f, 0f, 41.0f), new Vector3(44.5f, 0f, 20.5f) }, 4.0f, MarsPalette.SciencePurple);

            SpawnCrewMember(crewGroup.transform, "Crew_MedBayOuter_Sora", AstronautRigSetup.MedicFbxPath, playerTarget,
                new[] { new Vector3(11.0f, 0f, 12.5f), new Vector3(16.5f, 0f, 21.0f), new Vector3(6.5f, 0f, 20.5f), new Vector3(7.0f, 0f, 12.0f) }, 3.7f, MarsPalette.LifeGreen);
        }

        private static void SpawnCrewMember(Transform parent, string crewName, string fbxPath, Transform playerTarget, Vector3[] route, float walkSpeed, Color visorColor)
        {
            var go = new GameObject(crewName);
            go.transform.SetParent(parent, false);
            Vector3 startPos = route[0];
            startPos.y = MarsTerrainBuilder.SampleHeight(startPos.x, startPos.z);
            go.transform.position = startPos;

            var cc = go.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 1.60f, 0f);
            cc.radius = 0.62f;
            cc.height = 3.20f;
            cc.stepOffset = 0.45f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.06f;

            var model = SpawnAnimatedAstronaut(fbxPath, go.transform, AstronautRigSetup.GetControllerForFbx(fbxPath), 3.20f, visorColor);
            var ai = go.AddComponent<CrewAstronautAI>();
            ai.waypoints = route;
            ai.walkSpeed = walkSpeed;
            ai.jogSpeed = walkSpeed + 2.2f;
            ai.animator = model.GetComponent<Animator>();
            ai.playerTarget = playerTarget;
        }

        // -------------------- UI BUILDER --------------------

        private static void BuildCanvasUI(MarsGameManager gm)
        {
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();

            var canvasGo = new GameObject("MarsCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false; // Allow silky-smooth bilinear 0.5x text supersampling
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // 1. HUD (Clean rounded cards, crisp 2x supersampled typography, wide non-cramped buttons)
            var hudGo = CreatePanel("HUD", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            var hud = hudGo.AddComponent<HudController>();

            var topBar = CreatePanel("TopBar", hudGo.transform, new Vector2(0.015f, 0.880f), new Vector2(0.985f, 0.985f), Vector2.zero, Vector2.zero, MarsPalette.PanelBg, true);

            BuildBar(topBar.transform, "PowerBar", new Vector2(0.008f, 0.14f), new Vector2(0.160f, 0.86f), MarsPalette.PowerGold, MarsUIAssets.IconPower, out hud.powerFill, out hud.powerText);
            BuildBar(topBar.transform, "LifeBar", new Vector2(0.166f, 0.14f), new Vector2(0.318f, 0.86f), MarsPalette.LifeGreen, MarsUIAssets.IconLife, out hud.lifeFill, out hud.lifeText);
            BuildBar(topBar.transform, "ShieldBar", new Vector2(0.324f, 0.14f), new Vector2(0.476f, 0.86f), MarsPalette.ShieldCyan, MarsUIAssets.IconShield, out hud.shieldFill, out hud.shieldText);
            BuildBar(topBar.transform, "ScienceBar", new Vector2(0.482f, 0.14f), new Vector2(0.634f, 0.86f), MarsPalette.SciencePurple, MarsUIAssets.IconScience, out hud.scienceFill, out hud.scienceText);

            hud.solClockText = CreateText("SolClock", topBar.transform, "SOL 1/7", 15, FontStyle.Bold, TextAnchor.MiddleLeft, MarsPalette.TextLight, new Vector2(0.644f, 0.50f), new Vector2(0.820f, 0.92f), Vector2.zero, Vector2.zero);
            hud.weatherText = CreateText("WeatherTxt", topBar.transform, "Jezero", 13, FontStyle.Normal, TextAnchor.MiddleLeft, MarsPalette.TextMuted, new Vector2(0.644f, 0.10f), new Vector2(0.820f, 0.50f), Vector2.zero, Vector2.zero);

            var nasaBgGo = CreatePanel("NasaBadge", topBar.transform, new Vector2(0.826f, 0.54f), new Vector2(0.992f, 0.90f), Vector2.zero, Vector2.zero, new Color(0.20f, 0.34f, 0.52f, 0.96f), true, true);
            hud.nasaBadgeBg = nasaBgGo.GetComponent<Image>();
            hud.nasaBadgeText = CreateText("NasaTxt", nasaBgGo.transform, "ARXIV NASA", 12, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one, new Vector2(6, 0), new Vector2(-6, 0));

            var langBtn = CreateButton("LangBtn", topBar.transform, "UZ", new Vector2(0.826f, 0.10f), new Vector2(0.898f, 0.48f), MarsPalette.CardBg, out hud.langBtnText, 13, null, true);
            UnityEventTools.AddPersistentListener(langBtn.onClick, gm.ToggleLanguage);

            var dataBtn = CreateButton("DataBtn", topBar.transform, "NASA", new Vector2(0.904f, 0.10f), new Vector2(0.992f, 0.48f), MarsPalette.AccentOrange, out hud.dataBtnText, 12, MarsUIAssets.IconInfo, true);
            UnityEventTools.AddPersistentListener(dataBtn.onClick, gm.OpenDataModal);

            // 15-Feature Systems Strip right under TopBar (taller & wider so buttons never squeeze text!)
            var sysBar = CreatePanel("SystemsBar", hudGo.transform, new Vector2(0.320f, 0.806f), new Vector2(0.985f, 0.872f), Vector2.zero, Vector2.zero, MarsPalette.PanelBg, true);
            hud.fuelChipText = CreateText("FuelChipTxt", sysBar.transform, "RAKETA YOQILG'I: 25%/100%", 12, FontStyle.Bold, TextAnchor.MiddleCenter, MarsPalette.PowerGold, new Vector2(0.008f, 0.10f), new Vector2(0.222f, 0.90f), Vector2.zero, Vector2.zero);
            hud.moraleChipText = CreateText("MoraleChipTxt", sysBar.transform, "KAYFIYAT: 75%", 12, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, new Vector2(0.226f, 0.10f), new Vector2(0.405f, 0.90f), Vector2.zero, Vector2.zero);

            var heatBtn = CreateButton("HeaterBtn", sysBar.transform, "ISITISH: O'CHIQ", new Vector2(0.410f, 0.12f), new Vector2(0.602f, 0.88f), new Color(0.16f, 0.22f, 0.34f, 0.96f), out hud.heaterBtnText, 12, null, true);
            hud.heaterBtnBg = heatBtn.GetComponent<Image>();
            UnityEventTools.AddPersistentListener(heatBtn.onClick, gm.ToggleHeaters);

            var teleBtn = CreateButton("TelescopeBtn", sysBar.transform, "TELESKOP REJIMI", new Vector2(0.608f, 0.12f), new Vector2(0.800f, 0.88f), new Color(0.15f, 0.20f, 0.34f, 0.96f), out hud.telescopeBtnText, 12, null, true);
            hud.telescopeBtnBg = teleBtn.GetComponent<Image>();
            UnityEventTools.AddPersistentListener(teleBtn.onClick, gm.ToggleTelescopeMode);

            var bunkerBtn = CreateButton("BunkerBtn", sysBar.transform, "QUTQARUV BUNKERI", new Vector2(0.806f, 0.12f), new Vector2(0.992f, 0.88f), new Color(0.56f, 0.16f, 0.16f, 0.96f), out hud.bunkerBtnText, 12, null, true);
            hud.bunkerBtnBg = bunkerBtn.GetComponent<Image>();
            UnityEventTools.AddPersistentListener(bunkerBtn.onClick, gm.ActivateEmergencyBunker);

            // Live Field Quests (Zadaniyalar) Card Top-Left
            var questCard = CreatePanel("QuestTrackerCard", hudGo.transform, new Vector2(0.015f, 0.560f), new Vector2(0.312f, 0.872f), Vector2.zero, Vector2.zero, MarsPalette.PanelBg, true);
            hud.questHeaderText = CreateText("QuestHdr", questCard.transform, "ZADANIYALAR", 16, FontStyle.Bold, TextAnchor.MiddleLeft, MarsPalette.PowerGold, new Vector2(0.05f, 0.78f), new Vector2(0.95f, 0.95f), Vector2.zero, Vector2.zero);
            hud.questBodyText = CreateText("QuestBody", questCard.transform, "", 14, FontStyle.Normal, TextAnchor.UpperLeft, MarsPalette.TextLight, new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.76f), Vector2.zero, Vector2.zero);
            hud.questBodyText.lineSpacing = 1.28f;

            // NASA Real-Time Sol Telemetry Comparison Card Bottom-Left (above BottomBar)
            var cmpCard = CreatePanel("PerseveranceCompareCard", hudGo.transform, new Vector2(0.015f, 0.118f), new Vector2(0.320f, 0.252f), Vector2.zero, Vector2.zero, MarsPalette.PanelBg, true);
            hud.nasaCompareTitleText = CreateText("CmpTitle", cmpCard.transform, "NASA REAL-VAQT TAQQOSLASH", 13, FontStyle.Bold, TextAnchor.MiddleLeft, MarsPalette.ShieldCyan, new Vector2(0.04f, 0.70f), new Vector2(0.96f, 0.95f), Vector2.zero, Vector2.zero);
            hud.nasaCompareBodyText = CreateText("CmpBody", cmpCard.transform, "", 12, FontStyle.Normal, TextAnchor.UpperLeft, MarsPalette.TextLight, new Vector2(0.04f, 0.06f), new Vector2(0.96f, 0.69f), Vector2.zero, Vector2.zero);

            // Discovery & Quest Complete Toast Banner Top-Center (clears SystemsBar & ModuleInspector)
            var toastGo = CreatePanel("DiscoveryToast", hudGo.transform, new Vector2(0.320f, 0.728f), new Vector2(0.680f, 0.798f), Vector2.zero, Vector2.zero, new Color(0.11f, 0.36f, 0.58f, 0.96f), true, true);
            hud.toastPanelGo = toastGo;
            hud.toastText = CreateText("ToastTxt", toastGo.transform, "", 14, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one, new Vector2(14, 2), new Vector2(-14, -2));
            toastGo.SetActive(false);

            // Walk-up Interact Prompt (sits cleanly above JudgeQuickDock at y=0.115..0.165)
            var promptGo = CreatePanel("InteractPrompt", hudGo.transform, new Vector2(0.355f, 0.178f), new Vector2(0.665f, 0.242f), Vector2.zero, Vector2.zero, MarsPalette.AccentOrange, true, true);
            hud.interactPromptGo = promptGo;
            hud.interactPromptText = CreateText("PromptTxt", promptGo.transform, "[E] Inspect", 15, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one, new Vector2(12, 0), new Vector2(-12, 0));
            promptGo.SetActive(false);

            // Bottom Action Bar
            var botBar = CreatePanel("BottomBar", hudGo.transform, new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.105f), Vector2.zero, Vector2.zero, MarsPalette.PanelBg, true);
            hud.controlsHintText = CreateText("HintTxt", botBar.transform, "WASD / Space / Click", 12, FontStyle.Normal, TextAnchor.MiddleLeft, MarsPalette.TextMuted, new Vector2(0.015f, 0.1f), new Vector2(0.365f, 0.9f), Vector2.zero, Vector2.zero);

            var camBtn = CreateButton("CamBtn", botBar.transform, "Camera", new Vector2(0.372f, 0.14f), new Vector2(0.515f, 0.86f), MarsPalette.CardBg, out hud.cameraBtnText, 12, MarsUIAssets.IconCamera, true);
            UnityEventTools.AddPersistentListener(camBtn.onClick, gm.ToggleCameraMode);

            var rovBtn = CreateButton("RoverBtn", botBar.transform, "Rover", new Vector2(0.522f, 0.14f), new Vector2(0.670f, 0.86f), new Color(0.16f, 0.40f, 0.64f, 0.98f), out hud.roverBtnText, 12, MarsUIAssets.IconRover, true);
            UnityEventTools.AddPersistentListener(rovBtn.onClick, gm.CycleRoverTask);

            var solBtn = CreateButton("NextSolBtn", botBar.transform, "Keyingi Sol >>", new Vector2(0.677f, 0.14f), new Vector2(0.825f, 0.86f), MarsPalette.AccentOrange, out hud.nextSolBtnText, 13, null, true);
            UnityEventTools.AddPersistentListener(solBtn.onClick, gm.ForceAdvanceSol);

            var finBtn = CreateButton("FinishBtn", botBar.transform, "Yakunlash [F9]", new Vector2(0.832f, 0.14f), new Vector2(0.990f, 0.86f), new Color(0.11f, 0.56f, 0.36f, 0.98f), out hud.finishBtnText, 13, null, true);
            UnityEventTools.AddPersistentListener(finBtn.onClick, gm.TriggerOutroVictoryNow);

            gm.hud = hud;

            // 2. Module Inspector UI (Sleek compact rounded card)
            var inspGo = CreatePanel("ModuleInspector", canvasGo.transform, new Vector2(0.685f, 0.135f), new Vector2(0.98f, 0.808f), Vector2.zero, Vector2.zero, MarsPalette.PanelBg, true);
            var insp = inspGo.AddComponent<ModuleInspectorUI>();
            insp.panelRoot = inspGo;
            insp.titleText = CreateText("InspTitle", inspGo.transform, "Module", 19, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white, new Vector2(0.06f, 0.85f), new Vector2(0.80f, 0.96f), Vector2.zero, Vector2.zero);
            var closeInsp = CreateButton("CloseInsp", inspGo.transform, "X", new Vector2(0.82f, 0.86f), new Vector2(0.95f, 0.95f), MarsPalette.DangerRed, out _, 15, null, true);
            UnityEventTools.AddPersistentListener(closeInsp.onClick, insp.Hide);

            insp.descText = CreateText("InspDesc", inspGo.transform, "", 14, FontStyle.Normal, TextAnchor.UpperLeft, MarsPalette.TextLight, new Vector2(0.06f, 0.66f), new Vector2(0.94f, 0.84f), Vector2.zero, Vector2.zero);
            insp.statusText = CreateText("InspStatus", inspGo.transform, "", 15, FontStyle.Bold, TextAnchor.MiddleLeft, MarsPalette.PowerGold, new Vector2(0.06f, 0.54f), new Vector2(0.94f, 0.65f), Vector2.zero, Vector2.zero);

            var pwrGrp = CreatePanel("PowerCtrlGrp", inspGo.transform, new Vector2(0.06f, 0.35f), new Vector2(0.94f, 0.52f), Vector2.zero, Vector2.zero, MarsPalette.CardBg, true);
            insp.powerControlsGroup = pwrGrp;
            var minusBtn = CreateButton("MinusBtn", pwrGrp.transform, "-", new Vector2(0.06f, 0.18f), new Vector2(0.28f, 0.82f), MarsPalette.MetalDark, out _, 24, null, true);
            UnityEventTools.AddIntPersistentListener(minusBtn.onClick, insp.OnPowerDelta, -1);
            insp.powerLevelText = CreateText("PwrVal", pwrGrp.transform, "2 / 3", 22, FontStyle.Bold, TextAnchor.MiddleCenter, MarsPalette.ShieldCyan, new Vector2(0.30f, 0.15f), new Vector2(0.70f, 0.85f), Vector2.zero, Vector2.zero);
            var plusBtn = CreateButton("PlusBtn", pwrGrp.transform, "+", new Vector2(0.72f, 0.18f), new Vector2(0.94f, 0.82f), MarsPalette.AccentOrange, out _, 24, null, true);
            UnityEventTools.AddIntPersistentListener(plusBtn.onClick, insp.OnPowerDelta, 1);

            insp.tradeOffHintText = CreateText("TradeOffTxt", inspGo.transform, "", 13, FontStyle.Italic, TextAnchor.UpperLeft, MarsPalette.TextMuted, new Vector2(0.06f, 0.18f), new Vector2(0.94f, 0.33f), Vector2.zero, Vector2.zero);
            var rovDisp = CreateButton("DispatchRoverBtn", inspGo.transform, "Rover", new Vector2(0.06f, 0.04f), new Vector2(0.94f, 0.15f), new Color(0.16f, 0.44f, 0.72f, 1f), out insp.roverDispatchBtnText, 14, MarsUIAssets.IconRover, true);
            UnityEventTools.AddPersistentListener(rovDisp.onClick, insp.OnDispatchRoverClicked);

            inspGo.SetActive(false);
            gm.inspectorUI = insp;

            // 3. Dilemma Modal UI
            var dilGo = CreatePanel("DilemmaModal", canvasGo.transform, new Vector2(0.18f, 0.14f), new Vector2(0.82f, 0.88f), Vector2.zero, Vector2.zero, MarsPalette.PanelBg, true);
            var dil = dilGo.AddComponent<DilemmaModalUI>();
            dil.modalRoot = dilGo;
            dil.tagText = CreateText("DilTag", dilGo.transform, "ALERT", 13, FontStyle.Bold, TextAnchor.MiddleLeft, MarsPalette.PowerGold, new Vector2(0.04f, 0.89f), new Vector2(0.50f, 0.97f), Vector2.zero, Vector2.zero);
            dil.sourceText = CreateText("DilSrc", dilGo.transform, "Source", 12, FontStyle.Normal, TextAnchor.MiddleRight, MarsPalette.TextMuted, new Vector2(0.50f, 0.89f), new Vector2(0.96f, 0.97f), Vector2.zero, Vector2.zero);
            dil.titleText = CreateText("DilTitle", dilGo.transform, "Event", 22, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white, new Vector2(0.04f, 0.78f), new Vector2(0.96f, 0.89f), Vector2.zero, Vector2.zero);
            dil.descText = CreateText("DilDesc", dilGo.transform, "", 15, FontStyle.Normal, TextAnchor.UpperLeft, MarsPalette.TextLight, new Vector2(0.04f, 0.60f), new Vector2(0.96f, 0.78f), Vector2.zero, Vector2.zero);
            dil.commDelayText = CreateText("CommTxt", dilGo.transform, "", 13, FontStyle.Bold, TextAnchor.MiddleLeft, MarsPalette.WarningAmber, new Vector2(0.04f, 0.52f), new Vector2(0.96f, 0.59f), Vector2.zero, Vector2.zero);
            dil.scienceLessonText = CreateText("LessonTxt", dilGo.transform, "", 13, FontStyle.Italic, TextAnchor.MiddleLeft, MarsPalette.ShieldCyan, new Vector2(0.04f, 0.43f), new Vector2(0.96f, 0.52f), Vector2.zero, Vector2.zero);

            dil.optionButtons = new Button[3];
            dil.optionLabels = new Text[3];
            dil.optionHints = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                float yMax = 0.41f - i * 0.125f;
                float yMin = yMax - 0.11f;
                var optBtn = CreateButton($"Opt_{i}", dilGo.transform, "", new Vector2(0.04f, yMin), new Vector2(0.96f, yMax), MarsPalette.CardBg, out _, 14, null, true);
                dil.optionButtons[i] = optBtn;
                dil.optionLabels[i] = CreateText("Lbl", optBtn.transform, "", 15, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white, new Vector2(0.03f, 0.46f), new Vector2(0.97f, 0.94f), Vector2.zero, Vector2.zero);
                dil.optionHints[i] = CreateText("Hint", optBtn.transform, "", 13, FontStyle.Normal, TextAnchor.MiddleLeft, MarsPalette.PowerGold, new Vector2(0.03f, 0.06f), new Vector2(0.97f, 0.46f), Vector2.zero, Vector2.zero);
            }
            dilGo.SetActive(false);
            gm.dilemmaUI = dil;

            // 4. NASA Data & Glossary Modal
            var dataGo = CreatePanel("DataGlossaryModal", canvasGo.transform, new Vector2(0.12f, 0.10f), new Vector2(0.88f, 0.90f), Vector2.zero, Vector2.zero, MarsPalette.PanelBg, true);
            var dataUI = dataGo.AddComponent<DataGlossaryModalUI>();
            dataUI.modalRoot = dataGo;
            dataUI.titleText = CreateText("DataTitle", dataGo.transform, "NASA Data", 20, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white, new Vector2(0.03f, 0.89f), new Vector2(0.75f, 0.97f), Vector2.zero, Vector2.zero);
            var closeData = CreateButton("CloseData", dataGo.transform, "Close", new Vector2(0.80f, 0.89f), new Vector2(0.97f, 0.97f), MarsPalette.DangerRed, out dataUI.closeBtnText, 14, null, true);
            UnityEventTools.AddPersistentListener(closeData.onClick, dataUI.Hide);
            dataUI.bodyText = CreateText("DataBody", dataGo.transform, "", 13, FontStyle.Normal, TextAnchor.UpperLeft, MarsPalette.TextLight, new Vector2(0.03f, 0.04f), new Vector2(0.97f, 0.87f), Vector2.zero, Vector2.zero);
            dataUI.bodyText.supportRichText = true;
            dataGo.SetActive(false);
            gm.dataModalUI = dataUI;

            // 5. Title & Debrief Screens
            var tdRoot = new GameObject("TitleAndDebrief");
            tdRoot.transform.SetParent(canvasGo.transform, false);
            var tdRect = tdRoot.AddComponent<RectTransform>();
            tdRect.anchorMin = Vector2.zero;
            tdRect.anchorMax = Vector2.one;
            tdRect.offsetMin = Vector2.zero;
            tdRect.offsetMax = Vector2.zero;
            var td = tdRoot.AddComponent<TitleAndDebriefUI>();

            // Left-side sleek NASA Cadet Registration Panel (compact 43% width so all 4 3D Heroes shine clearly on Right!)
            var titleGo = CreatePanel("TitlePanel", tdRoot.transform, new Vector2(0.018f, 0.025f), new Vector2(0.455f, 0.975f), Vector2.zero, Vector2.zero, new Color(0.045f, 0.068f, 0.125f, 0.96f), true);
            td.titlePanel = titleGo;
            td.titleHeading = CreateText("TitleH", titleGo.transform, "MARS OUTPOST: SOL-7", 24, FontStyle.Bold, TextAnchor.MiddleLeft, MarsPalette.PowerGold, new Vector2(0.04f, 0.905f), new Vector2(0.71f, 0.975f), Vector2.zero, Vector2.zero);
            var tLangBtn = CreateButton("TitleLangBtn", titleGo.transform, "Til: O'ZBEKCHA", new Vector2(0.72f, 0.91f), new Vector2(0.965f, 0.97f), new Color(0.14f, 0.24f, 0.40f, 1f), out td.titleLangBtnText, 13, null, true);
            UnityEventTools.AddPersistentListener(tLangBtn.onClick, gm.ToggleLanguage);

            td.titleSub = CreateText("TitleSub", titleGo.transform, "KADET RO'YXATI", 15, FontStyle.Bold, TextAnchor.UpperLeft, Color.white, new Vector2(0.04f, 0.835f), new Vector2(0.96f, 0.90f), Vector2.zero, Vector2.zero);

            // 1. Cadet Name Input (Big crisp box + bright cyan caret + raycastTarget off on text children)
            td.nameLabelText = CreateText("NameLbl", titleGo.transform, "1. ISMINGIZ / CHAQIRUV NOMI:", 15, FontStyle.Bold, TextAnchor.MiddleLeft, MarsPalette.ShieldCyan, new Vector2(0.04f, 0.78f), new Vector2(0.96f, 0.83f), Vector2.zero, Vector2.zero);
            var inputBg = CreatePanel("CadetNameInput", titleGo.transform, new Vector2(0.04f, 0.695f), new Vector2(0.96f, 0.775f), Vector2.zero, Vector2.zero, new Color(0.12f, 0.20f, 0.34f, 1f), true, true);
            var inputBgImg = inputBg.GetComponent<Image>();
            var inputOutline = inputBg.AddComponent<Outline>();
            inputOutline.effectColor = new Color(0.28f, 0.74f, 1.0f, 0.75f);
            inputOutline.effectDistance = new Vector2(2f, -2f);
            var inputComp = inputBg.AddComponent<InputField>();
            inputComp.targetGraphic = inputBgImg;

            var placeholderTxt = CreateText("Placeholder", inputBg.transform, "Ismingizni yozing (masalan: Ali)...", 16, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.72f, 0.80f, 0.92f, 0.85f), Vector2.zero, Vector2.one, new Vector2(18, 2), new Vector2(-18, -2), false);
            placeholderTxt.raycastTarget = false;
            var entryTxt = CreateText("Text", inputBg.transform, "", 18, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white, Vector2.zero, Vector2.one, new Vector2(18, 2), new Vector2(-18, -2), false);
            entryTxt.supportRichText = false;
            entryTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            entryTxt.verticalOverflow = VerticalWrapMode.Truncate;
            entryTxt.raycastTarget = false;

            inputComp.textComponent = entryTxt;
            inputComp.placeholder = placeholderTxt;
            inputComp.characterLimit = 18;
            inputComp.customCaretColor = true;
            inputComp.caretColor = new Color(0.32f, 0.88f, 1.0f, 1f);
            inputComp.caretWidth = 3;
            inputComp.selectionColor = new Color(0.20f, 0.56f, 0.92f, 0.48f);
            td.cadetNameInput = inputComp;
            td.namePlaceholderText = placeholderTxt;

            // 2. Interest / Specialization Selection (2x2 wide readable grid!)
            td.specSectionLabel = CreateText("SpecLbl", titleGo.transform, "2. NIMAGA QIZIQASIZ? (BONUS):", 15, FontStyle.Bold, TextAnchor.MiddleLeft, MarsPalette.ShieldCyan, new Vector2(0.04f, 0.635f), new Vector2(0.96f, 0.685f), Vector2.zero, Vector2.zero);
            td.specButtons = new Button[4];
            td.specLabels = new Text[4];
            td.specCardBgs = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float xMin = 0.04f + col * 0.47f;
                float xMax = xMin + 0.45f;
                float yMax = 0.630f - row * 0.082f;
                float yMin = yMax - 0.072f;
                var sBtn = CreateButton($"SpecCard_{i}", titleGo.transform, "Spec", new Vector2(xMin, yMin), new Vector2(xMax, yMax), MarsPalette.CardBg, out td.specLabels[i], 14, null, true);
                UnityEventTools.AddIntPersistentListener(sBtn.onClick, td.SelectSpecIndex, i);
                td.specButtons[i] = sBtn;
                td.specCardBgs[i] = sBtn.GetComponent<Image>();
            }

            // 3. Human Astronaut Selection (2x2 wide grid - live 3D showcase on right!)
            td.heroSectionLabel = CreateText("HeroLbl", titleGo.transform, "3. ASTRONAVTNI TANLANG (3D SAHNA):", 15, FontStyle.Bold, TextAnchor.MiddleLeft, MarsPalette.ShieldCyan, new Vector2(0.04f, 0.415f), new Vector2(0.96f, 0.465f), Vector2.zero, Vector2.zero);
            td.heroButtons = new Button[4];
            td.heroLabels = new Text[4];
            td.heroCardBgs = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float xMin = 0.04f + col * 0.47f;
                float xMax = xMin + 0.45f;
                float yMax = 0.410f - row * 0.090f;
                float yMin = yMax - 0.080f;
                var hBtn = CreateButton($"HeroCard_{i}", titleGo.transform, "Hero", new Vector2(xMin, yMin), new Vector2(xMax, yMax), MarsPalette.CardBg, out td.heroLabels[i], 14, null, true);
                UnityEventTools.AddIntPersistentListener(hBtn.onClick, td.SelectHero, i);
                td.heroButtons[i] = hBtn;
                td.heroCardBgs[i] = hBtn.GetComponent<Image>();
            }

            td.selectedBioText = CreateText("HeroBio", titleGo.transform, "", 14, FontStyle.Normal, TextAnchor.MiddleLeft, Color.white, new Vector2(0.04f, 0.145f), new Vector2(0.96f, 0.235f), Vector2.zero, Vector2.zero);

            var launchBtn = CreateButton("LaunchBtn", titleGo.transform, "CONFIRM MISSION  >>", new Vector2(0.06f, 0.025f), new Vector2(0.94f, 0.130f), MarsPalette.AccentOrange, out td.launchBtnText, 19, null, true);
            UnityEventTools.AddPersistentListener(launchBtn.onClick, td.TriggerLaunchClicked);

            // Launch Countdown Overlay
            var cdGo = CreatePanel("CountdownPanel", tdRoot.transform, new Vector2(0.22f, 0.36f), new Vector2(0.78f, 0.66f), Vector2.zero, Vector2.zero, MarsPalette.PanelBg, true);
            td.countdownPanel = cdGo;
            td.countdownBigText = CreateText("CountdownBig", cdGo.transform, "T - 3", 38, FontStyle.Bold, TextAnchor.MiddleCenter, MarsPalette.PowerGold, new Vector2(0.04f, 0.42f), new Vector2(0.96f, 0.90f), Vector2.zero, Vector2.zero);
            td.countdownSubText = CreateText("CountdownSub", cdGo.transform, "Preparing Mars Outpost...", 16, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, new Vector2(0.06f, 0.10f), new Vector2(0.94f, 0.40f), Vector2.zero, Vector2.zero);
            cdGo.SetActive(false);

            var debGo = CreatePanel("DebriefPanel", tdRoot.transform, new Vector2(0.08f, 0.06f), new Vector2(0.92f, 0.94f), Vector2.zero, Vector2.zero, new Color(0.03f, 0.05f, 0.11f, 0.96f), true);
            td.debriefPanel = debGo;
            td.debriefHeading = CreateText("DebH", debGo.transform, "JUNIOR MARS COMMANDER SERTIFIKATI", 22, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white, new Vector2(0.29f, 0.805f), new Vector2(0.935f, 0.875f), Vector2.zero, Vector2.zero);
            td.debriefRank = CreateText("DebRank", debGo.transform, "", 13, FontStyle.Bold, TextAnchor.MiddleLeft, MarsPalette.ShieldCyan, new Vector2(0.29f, 0.62f), new Vector2(0.935f, 0.72f), Vector2.zero, Vector2.zero);
            td.debriefReason = CreateText("DebReason", debGo.transform, "", 13, FontStyle.Normal, TextAnchor.MiddleLeft, MarsPalette.TextLight, new Vector2(0.29f, 0.745f), new Vector2(0.935f, 0.805f), Vector2.zero, Vector2.zero);
            td.debriefLogText = CreateText("DebLog", debGo.transform, "", 12, FontStyle.Normal, TextAnchor.UpperLeft, MarsPalette.TextLight, new Vector2(0.31f, 0.215f), new Vector2(0.92f, 0.575f), Vector2.zero, Vector2.zero);
            td.debriefLogText.supportRichText = true;
            td.debriefLogText.verticalOverflow = VerticalWrapMode.Truncate;
            var replayBtn = CreateButton("ReplayBtn", debGo.transform, "PLAY AGAIN", new Vector2(0.28f, 0.04f), new Vector2(0.72f, 0.14f), MarsPalette.AccentOrange, out td.replayBtnText, 16, null, true);
            UnityEventTools.AddPersistentListener(replayBtn.onClick, gm.EnterTitleState);
            debGo.SetActive(false);

            gm.titleDebriefUI = td;
        }

        // -------------------- HELPERS --------------------

        private static GameObject CreateModuleRoot(
            string name, ModuleType type, Vector3 pos, Vector3 interactOffset,
            float colX, float colY, float colZ, Transform parent, bool useSeparateInteractKiosk = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var spot = new GameObject("ApproachSpot");
            spot.transform.SetParent(go.transform, false);
            spot.transform.localPosition = interactOffset;

            var vis = go.AddComponent<OutpostModuleVisual>();
            vis.moduleType = type;

            if (useSeparateInteractKiosk)
            {
                // Sleek exterior Control Kiosk Pylon next to the airlock so the entire pod interior stays 100% walkable!
                var kiosk = new GameObject("ModuleControlKiosk");
                kiosk.transform.SetParent(go.transform, false);
                kiosk.transform.localPosition = interactOffset;

                var bc = kiosk.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, colY * 0.5f, 0f);
                bc.size = new Vector3(colX, colY, colZ);

                var darkMat = MakeMat(MarsPalette.MetalDark);
                var screenMat = MakeEmissiveMat(MarsPalette.ShieldCyan, 1.3f);
                MakePrim(PrimitiveType.Cube, "PylonBody", kiosk.transform, new Vector3(0f, 1.3f, 0f), new Vector3(1.1f, 2.6f, 0.9f), darkMat);
                MakePrim(PrimitiveType.Cube, "ScreenFace", kiosk.transform, new Vector3(0f, 1.9f, -0.48f), new Vector3(0.88f, 0.72f, 0.08f), screenMat);

                var inter = kiosk.AddComponent<ModuleInteractable>();
                inter.moduleType = type;
                inter.visual = vis;
                inter.interactionSpot = spot.transform;
            }
            else
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, colY * 0.5f, 0f);
                bc.size = new Vector3(colX, colY, colZ);

                var inter = go.AddComponent<ModuleInteractable>();
                inter.moduleType = type;
                inter.visual = vis;
                inter.interactionSpot = spot.transform;
            }

            return go;
        }

        private static GameObject SpawnAnimatedAstronaut(string fbxPath, Transform parent, RuntimeAnimatorController controller, float targetHeight, Color visorColor)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[MarsSceneBuilder] Missing animated Astronaut FBX: {fbxPath}, falling back to SpaceKit astronautA.");
                return SpawnKit("astronautA.fbx", parent, Vector3.zero, Vector3.zero, 1.65f);
            }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            // Remove any non-exploration weapon/hat/camping-pack meshes from modular packs so all astronauts are unified NASA explorers
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t == inst.transform) continue;
                string lower = t.name.ToLowerInvariant();
                if (lower.Contains("pistol") || lower.Contains("gun") || lower.Contains("sword") || lower.Contains("knife") || lower.Contains("hat") || lower.Contains("backpack") || lower.Contains("weapon"))
                {
                    t.gameObject.SetActive(false);
                }
            }

            var renderers = inst.GetComponentsInChildren<Renderer>(false);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
                float h = b.size.y;
                if (h > 0.05f)
                {
                    float s = targetHeight / h;
                    inst.transform.localScale = Vector3.one * s;
                    float localMinY = (b.min.y - inst.transform.position.y) * s;
                    inst.transform.localPosition = new Vector3(0f, -localMinY, 0f);
                }
            }

            AttachSpaceHelmet(inst, targetHeight, visorColor);
            AttachNasaJetpack(inst, targetHeight, visorColor);

            var anim = inst.GetComponent<Animator>();
            if (anim == null) anim = inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            return inst;
        }

        private static bool HasChildNamedContains(Transform root, string substr)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t.name.ToLowerInvariant().Contains(substr))
                    return true;
            }
            return false;
        }

        private static Material MakeGlassDomeMat(Color accent)
        {
            var mat = new Material(Shader.Find("Standard"));
            Color tint = Color.Lerp(new Color(0.76f, 0.94f, 1.0f), accent, 0.16f);
            tint.a = 0.13f;
            mat.color = tint;
            mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
            mat.SetFloat("_Metallic", 0.25f);
            mat.SetFloat("_Glossiness", 0.98f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", tint * 0.10f);
            return mat;
        }

        private static void AttachSpaceHelmet(GameObject inst, float targetHeight, Color visorColor)
        {
            Transform headBone = null;
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Equals("Head", System.StringComparison.OrdinalIgnoreCase))
                {
                    headBone = t;
                    break;
                }
            }

            bool hasBuiltInHelmet = HasChildNamedContains(inst.transform, "spacesuit_head");

            float footY = inst.transform.position.y;
            float topY = footY + targetHeight;
            float headBaseY = headBone != null ? headBone.position.y : (footY + targetHeight * 0.74f);
            float helmetCenterY = Mathf.Lerp(headBaseY, topY, 0.48f);
            float headSize = Mathf.Clamp((topY - headBaseY) * 1.24f, 0.54f, targetHeight * 0.24f);

            var helmetRoot = new GameObject("NASA_SpaceHelmet");
            helmetRoot.transform.position = new Vector3(
                headBone != null ? headBone.position.x : inst.transform.position.x,
                helmetCenterY,
                headBone != null ? headBone.position.z : inst.transform.position.z);
            helmetRoot.transform.rotation = inst.transform.rotation;

            var darkMat = MakeMat(MarsPalette.MetalDark);
            var collarMat = MakeMat(MarsPalette.MetalCeramic);
            collarMat.SetFloat("_Glossiness", 0.75f);
            var accentMat = MakeEmissiveMat(visorColor, 1.35f);
            var ledMat = MakeEmissiveMat(MarsPalette.ShieldCyan, 1.7f);

            if (!hasBuiltInHelmet)
            {
                // Sleek titanium & glowing collar + crystal-clear glass astro-dome so real human face & hair shine through
                var glassMat = MakeGlassDomeMat(visorColor);
                MakePrim(PrimitiveType.Sphere, "GlassAstroDome", helmetRoot.transform, Vector3.zero, new Vector3(headSize * 0.96f, headSize * 0.96f, headSize * 1.02f), glassMat);
                MakePrim(PrimitiveType.Cylinder, "NeckSealWhite", helmetRoot.transform, new Vector3(0f, -headSize * 0.40f, 0f), new Vector3(headSize * 0.60f, headSize * 0.055f, headSize * 0.60f), collarMat);
                MakePrim(PrimitiveType.Cylinder, "NeckSealGlow", helmetRoot.transform, new Vector3(0f, -headSize * 0.35f, 0f), new Vector3(headSize * 0.62f, headSize * 0.022f, headSize * 0.62f), accentMat);
            }

            // Side micro-headlamp + comms antenna (works cleanly both on built-in helmet and glass dome)
            MakePrim(PrimitiveType.Cube, "HeadlampPod", helmetRoot.transform, new Vector3(headSize * 0.45f, 0.04f * headSize, 0.06f * headSize), new Vector3(headSize * 0.11f, headSize * 0.10f, headSize * 0.18f), darkMat);
            MakePrim(PrimitiveType.Sphere, "HeadlampLens", helmetRoot.transform, new Vector3(headSize * 0.45f, 0.04f * headSize, 0.15f * headSize), Vector3.one * (headSize * 0.075f), ledMat);
            MakePrim(PrimitiveType.Cylinder, "CommsAntenna", helmetRoot.transform, new Vector3(-headSize * 0.44f, headSize * 0.24f, -0.04f * headSize), new Vector3(headSize * 0.032f, headSize * 0.22f, headSize * 0.032f), darkMat);
            MakePrim(PrimitiveType.Sphere, "CommsTip", helmetRoot.transform, new Vector3(-headSize * 0.44f, headSize * 0.46f, -0.04f * headSize), Vector3.one * (headSize * 0.055f), accentMat);

            foreach (var c in helmetRoot.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            helmetRoot.transform.SetParent(headBone != null ? headBone : inst.transform, true);
        }

        private static void AttachNasaJetpack(GameObject inst, float targetHeight, Color accentColor)
        {
            Transform chestBone = null;
            string[] chestNames = { "Chest", "UpperChest", "Torso", "Spine2", "Spine1", "Spine" };
            foreach (string candidate in chestNames)
            {
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                {
                    if (t != null && t.name.Equals(candidate, System.StringComparison.OrdinalIgnoreCase))
                    {
                        chestBone = t;
                        break;
                    }
                }
                if (chestBone != null) break;
            }

            float k = targetHeight / 3.35f;
            float packY = chestBone != null
                ? chestBone.position.y + 0.08f * k
                : inst.transform.position.y + targetHeight * 0.57f;
            Vector3 backDir = -inst.transform.forward;
            Vector3 basePos = chestBone != null ? chestBone.position : inst.transform.position;
            Vector3 packPos = new Vector3(basePos.x, packY, basePos.z) + backDir * (0.28f * k);

            var packRoot = new GameObject("NASA_PLSS_Jetpack");
            packRoot.transform.position = packPos;
            packRoot.transform.rotation = inst.transform.rotation;

            var ceramicMat = MakeCeramicMat(new Color(0.95f, 0.96f, 0.98f));
            var darkMat = MakeMat(MarsPalette.MetalDark);
            var glowMat = MakeEmissiveMat(accentColor, 1.8f);

            // Main life-support housing
            MakePrim(PrimitiveType.Cube, "PLSS_Core", packRoot.transform, Vector3.zero, new Vector3(0.46f * k, 0.62f * k, 0.24f * k), ceramicMat);
            MakePrim(PrimitiveType.Cube, "PLSS_Frame", packRoot.transform, new Vector3(0f, 0f, -0.02f * k), new Vector3(0.50f * k, 0.14f * k, 0.27f * k), darkMat);
            MakePrim(PrimitiveType.Cube, "PLSS_TelemetryBar", packRoot.transform, new Vector3(0f, 0.16f * k, -0.13f * k), new Vector3(0.28f * k, 0.07f * k, 0.03f * k), glowMat);

            // Dual ion thruster pods + glowing exhaust cones
            foreach (float side in new[] { -0.17f, 0.17f })
            {
                MakePrim(PrimitiveType.Cylinder, "ThrusterCowl", packRoot.transform, new Vector3(side * k, -0.14f * k, -0.04f * k), new Vector3(0.14f * k, 0.22f * k, 0.14f * k), darkMat);
                MakePrim(PrimitiveType.Cylinder, "ThrusterIonGlow", packRoot.transform, new Vector3(side * k, -0.37f * k, -0.04f * k), new Vector3(0.10f * k, 0.07f * k, 0.10f * k), glowMat);
            }

            // Dorsal EVA antenna mast
            MakePrim(PrimitiveType.Cylinder, "PLSS_Antenna", packRoot.transform, new Vector3(0.16f * k, 0.45f * k, 0.02f * k), new Vector3(0.025f * k, 0.22f * k, 0.025f * k), darkMat);
            MakePrim(PrimitiveType.Sphere, "PLSS_Beacon", packRoot.transform, new Vector3(0.16f * k, 0.68f * k, 0.02f * k), Vector3.one * (0.06f * k), glowMat);

            foreach (var c in packRoot.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            packRoot.transform.SetParent(chestBone != null ? chestBone : inst.transform, true);
        }

        private static GameObject SpawnKit(string fbxName, Transform parent, Vector3 localPos, Vector3 localEuler, float uniformScale)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitPath + fbxName);
            if (prefab == null)
            {
                Debug.LogWarning($"[MarsSceneBuilder] Missing FBX: {KitPath + fbxName}");
                return new GameObject("Missing_" + fbxName);
            }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            inst.transform.localPosition = localPos;
            inst.transform.localRotation = Quaternion.Euler(localEuler);
            inst.transform.localScale = Vector3.one * uniformScale;
            AttachSolidKitColliderIfNeeded(fbxName, inst);
            return inst;
        }

        private static void AttachSolidKitColliderIfNeeded(string fbxName, GameObject inst)
        {
            string lower = fbxName.ToLowerInvariant();
            if (lower.StartsWith("platform") || lower.StartsWith("stairs") || lower.StartsWith("crater")
                || lower.Contains("glass") || lower.StartsWith("astronaut"))
                return;

            if (inst.GetComponent<Collider>() != null) return;

            var mfs = inst.GetComponentsInChildren<MeshFilter>(true);
            if (mfs == null || mfs.Length == 0) return;

            bool hasBounds = false;
            Bounds localBounds = default;
            for (int i = 0; i < mfs.Length; i++)
            {
                var mf = mfs[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 c = mb.center;
                Vector3 e = mb.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 worldCorner = mf.transform.TransformPoint(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                    Vector3 localCorner = inst.transform.InverseTransformPoint(worldCorner);
                    if (!hasBounds)
                    {
                        localBounds = new Bounds(localCorner, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        localBounds.Encapsulate(localCorner);
                    }
                }
            }

            if (!hasBounds || localBounds.size.x < 0.05f || localBounds.size.z < 0.05f) return;

            var bc = inst.AddComponent<BoxCollider>();
            bc.center = localBounds.center;
            bc.size = new Vector3(
                Mathf.Max(0.20f, localBounds.size.x * 0.86f),
                Mathf.Max(0.65f, localBounds.size.y * 0.94f),
                Mathf.Max(0.20f, localBounds.size.z * 0.86f));
        }

        private static GameObject MakePrim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Renderer CreateGroundRing(Transform parent, float radius, Color color)
        {
            var go = new GameObject("HighlightRing");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.08f, 0f);

            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            Mesh ringMesh = BuildHollowRingMesh(radius * 0.86f, radius, 40);
            Directory.CreateDirectory("Assets/Generated");
            string path = $"Assets/Generated/Ring_{parent.name}.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(ringMesh, path);
            mf.sharedMesh = ringMesh;
            mr.sharedMaterial = MakeTransparentMat(color, 0.16f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mr;
        }

        private static Mesh BuildHollowRingMesh(float innerR, float outerR, int segs)
        {
            var verts = new Vector3[segs * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * innerR, 0f, s * innerR);
                verts[i * 2 + 1] = new Vector3(c * outerR, 0f, s * outerR);

                int next = (i + 1) % segs;
                int b0 = i * 2;
                int b1 = i * 2 + 1;
                int n0 = next * 2;
                int n1 = next * 2 + 1;

                tris[i * 6 + 0] = b0;
                tris[i * 6 + 1] = b1;
                tris[i * 6 + 2] = n1;
                tris[i * 6 + 3] = b0;
                tris[i * 6 + 4] = n1;
                tris[i * 6 + 5] = n0;
            }
            var m = new Mesh();
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // -------------------- GRAND WALKABLE CONNECTED OCTAGONAL BASE HELPERS --------------------

        private static GameObject BuildOctagonalMarsPod(
            Transform parent, string podName, Vector3 localPos, float radius, float wallHeight,
            bool withSkylight, int[] tunnelAngles, int[] airlockAngles)
        {
            var pod = new GameObject(podName);
            pod.transform.SetParent(parent, false);
            pod.transform.localPosition = localPos;

            var whiteMat = MakeCeramicMat(new Color(0.95f, 0.96f, 0.98f));
            var goldMat = MakeGoldTrimMat(new Color(0.96f, 0.72f, 0.14f));
            var darkMat = MakeDeckFloorMat(MarsPalette.MetalDark);
            var deckMat = MakeDeckFloorMat(new Color(0.24f, 0.28f, 0.35f));
            var glassMat = MakeMat(new Color(0.22f, 0.42f, 0.62f));
            glassMat.SetFloat("_Glossiness", 0.90f);
            glassMat.SetFloat("_Metallic", 0.35f);

            // 1. Walkable Interior Octagon Deck Floor (collidable so player walks seamlessly inside)
            var floorGo = MakeOctagonPart(pod.transform, "WalkableDeckFloor", $"Oct_{podName}_Floor", radius * 0.99f, radius * 0.99f, 0.14f, 0f, deckMat);
            var mc = floorGo.AddComponent<MeshCollider>();
            mc.sharedMesh = floorGo.GetComponent<MeshFilter>().sharedMesh;

            // 2. Build 8 Individual Perimeter Wall Panels (each 45 deg apart: 0=N, 45=NE, 90=E, ... 315=NW)
            float apothem = radius * 0.92388f; // cos(22.5 deg)
            float faceWidth = 2f * radius * 0.38268f; // 2 * R * sin(22.5 deg)
            float mainWallH = wallHeight - 0.9f;

            var tunnelSet = new System.Collections.Generic.HashSet<int>(tunnelAngles ?? new int[0]);
            var airlockSet = new System.Collections.Generic.HashSet<int>(airlockAngles ?? new int[0]);

            for (int w = 0; w < 8; w++)
            {
                int yaw = w * 45;
                float rad = yaw * Mathf.Deg2Rad;
                Vector3 wallCenter = new Vector3(Mathf.Sin(rad) * apothem, 0f, Mathf.Cos(rad) * apothem);

                var wallGo = new GameObject($"Wall_{yaw}");
                wallGo.transform.SetParent(pod.transform, false);
                wallGo.transform.localPosition = wallCenter;
                wallGo.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

                bool isTunnelPortal = tunnelSet.Contains(yaw);
                bool isAirlockDoor = airlockSet.Contains(yaw);

                if (isTunnelPortal || isAirlockDoor)
                {
                    // Open 4.2m wide walkable portal archway (left jamb, right jamb, header lintel)
                    float doorHalfW = 2.15f;
                    float jambW = Mathf.Max(0.55f, faceWidth * 0.5f - doorHalfW);
                    float jambCenter = doorHalfW + jambW * 0.5f;

                    foreach (float sign in new[] { -1f, 1f })
                    {
                        MakePrim(PrimitiveType.Cube, "JambDark", wallGo.transform, new Vector3(sign * jambCenter, 0.22f, 0f), new Vector3(jambW + 0.12f, 0.44f, 0.48f), darkMat);
                        MakePrim(PrimitiveType.Cube, "JambGoldLow", wallGo.transform, new Vector3(sign * jambCenter, 0.65f, 0f), new Vector3(jambW + 0.08f, 0.42f, 0.46f), goldMat);
                        MakePrim(PrimitiveType.Cube, "JambWhite", wallGo.transform, new Vector3(sign * jambCenter, 0.86f + (mainWallH - 0.86f) * 0.5f, 0f), new Vector3(jambW, mainWallH - 0.86f, 0.42f), whiteMat);
                    }
                    // Header above 4.0m doorway
                    float lintelH = Mathf.Max(0.6f, wallHeight - 4.05f);
                    MakePrim(PrimitiveType.Cube, "PortalHeader", wallGo.transform, new Vector3(0f, 4.05f + lintelH * 0.5f, 0f), new Vector3(doorHalfW * 2f + 0.2f, lintelH, 0.44f), whiteMat);
                    MakePrim(PrimitiveType.Cube, "GoldTopTrim", wallGo.transform, new Vector3(0f, wallHeight - 0.25f, 0f), new Vector3(faceWidth + 0.16f, 0.50f, 0.50f), goldMat);

                    if (isAirlockDoor)
                        BuildSlidingAirlockDoor(wallGo.transform, pod.transform, goldMat, whiteMat, darkMat);
                }
                else
                {
                    // Solid exterior white-and-gold octagonal wall with recessed blue glass viewport
                    MakePrim(PrimitiveType.Cube, "WallBase", wallGo.transform, new Vector3(0f, 0.22f, 0f), new Vector3(faceWidth + 0.18f, 0.44f, 0.48f), darkMat);
                    MakePrim(PrimitiveType.Cube, "WallGoldLow", wallGo.transform, new Vector3(0f, 0.65f, 0f), new Vector3(faceWidth + 0.14f, 0.42f, 0.46f), goldMat);
                    MakePrim(PrimitiveType.Cube, "WallMain", wallGo.transform, new Vector3(0f, 0.86f + (mainWallH - 0.86f) * 0.5f, 0f), new Vector3(faceWidth + 0.10f, mainWallH - 0.86f, 0.42f), whiteMat);
                    MakePrim(PrimitiveType.Cube, "WallGoldTop", wallGo.transform, new Vector3(0f, wallHeight - 0.25f, 0f), new Vector3(faceWidth + 0.18f, 0.50f, 0.50f), goldMat);
                    MakePrim(PrimitiveType.Cube, "WindowFrame", wallGo.transform, new Vector3(0f, 2.75f, 0f), new Vector3(3.1f, 1.55f, 0.52f), darkMat);
                    MakePrim(PrimitiveType.Cube, "WindowGlass", wallGo.transform, new Vector3(0f, 2.75f, 0f), new Vector3(2.75f, 1.25f, 0.56f), glassMat);
                }
            }

            // 3. Detachable Cutaway Roof Group (lifts smoothly when Astronaut enters the room!)
            var roofGroup = new GameObject("RoofGroup");
            roofGroup.transform.SetParent(pod.transform, false);
            if (withSkylight)
            {
                float roofY = wallHeight - 0.05f;
                float roofH = 1.75f;
                MakeOctagonPart(roofGroup.transform, "RoofCone", $"Oct_{podName}_Roof", radius * 1.02f, radius * 0.60f, roofH, roofY, whiteMat);
                MakeOctagonPart(roofGroup.transform, "SkylightFrame", $"Oct_{podName}_SkyF", radius * 0.58f, radius * 0.58f, 0.24f, roofY + roofH, whiteMat);
                MakeOctagonPart(roofGroup.transform, "SkylightGlass", $"Oct_{podName}_SkyG", radius * 0.46f, radius * 0.46f, 0.14f, roofY + roofH + 0.14f, glassMat);
                MakePrim(PrimitiveType.Cylinder, "RoofMast", roofGroup.transform, new Vector3(radius * 0.36f, roofY + roofH + 1.0f, -radius * 0.20f), new Vector3(0.09f, 1.0f, 0.09f), darkMat);
            }

            // Warm bright interior ceiling light
            var lGo = new GameObject("InteriorLight");
            lGo.transform.SetParent(pod.transform, false);
            lGo.transform.localPosition = new Vector3(0f, wallHeight - 0.5f, 0f);
            var pt = lGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.range = radius * 2.4f;
            pt.intensity = 1.6f;
            pt.color = new Color(0.95f, 0.97f, 1.0f);

            var walkInterior = pod.AddComponent<WalkablePodInterior>();
            walkInterior.roofGroup = roofGroup;
            walkInterior.interiorLight = pt;
            walkInterior.innerRevealRadius = radius * 0.88f;

            return pod;
        }

        private static void BuildSlidingAirlockDoor(Transform wallFrame, Transform podRoot, Material goldMat, Material whiteMat, Material darkMat)
        {
            var doorRoot = new GameObject("SlidingAirlockDoor");
            doorRoot.transform.SetParent(wallFrame, false);
            doorRoot.transform.localPosition = new Vector3(0f, 0f, 0.55f);

            // Airlock Vestibule Archway + Exterior Steps
            MakePrim(PrimitiveType.Cube, "SideJambL", doorRoot.transform, new Vector3(-2.15f, 1.95f, 0.35f), new Vector3(0.45f, 3.9f, 1.6f), whiteMat);
            MakePrim(PrimitiveType.Cube, "SideJambR", doorRoot.transform, new Vector3( 2.15f, 1.95f, 0.35f), new Vector3(0.45f, 3.9f, 1.6f), whiteMat);
            MakePrim(PrimitiveType.Cube, "ArchRoof",  doorRoot.transform, new Vector3(0f, 3.95f, 0.35f), new Vector3(4.75f, 0.45f, 1.75f), goldMat);
            SpawnKit("stairs.fbx", doorRoot.transform, new Vector3(0f, 0f, 1.75f), Vector3.zero, 2.75f);

            // Motorized Left & Right Sliding Door Leaves
            var leftLeaf = MakePrim(PrimitiveType.Cube, "DoorLeafLeft", doorRoot.transform, new Vector3(-0.98f, 1.85f, 0f), new Vector3(1.94f, 3.55f, 0.22f), whiteMat);
            MakePrim(PrimitiveType.Cube, "StripeL", leftLeaf.transform, new Vector3(0f, 0.05f, 0f), new Vector3(0.92f, 0.14f, 1.15f), goldMat);
            var rightLeaf = MakePrim(PrimitiveType.Cube, "DoorLeafRight", doorRoot.transform, new Vector3(0.98f, 1.85f, 0f), new Vector3(1.94f, 3.55f, 0.22f), whiteMat);
            MakePrim(PrimitiveType.Cube, "StripeR", rightLeaf.transform, new Vector3(0f, 0.05f, 0f), new Vector3(0.92f, 0.14f, 1.15f), goldMat);

            // Glowing Status LED Bar above door frame
            var led = MakePrim(PrimitiveType.Cube, "DoorStatusLED", doorRoot.transform, new Vector3(0f, 3.72f, 0.25f), new Vector3(1.8f, 0.18f, 0.22f), MakeEmissiveMat(MarsPalette.WarningAmber, 2f));

            // Door Blocker Collider when closed + Click Hit Box on the door itself
            var blocker = doorRoot.AddComponent<BoxCollider>();
            blocker.center = new Vector3(0f, 1.85f, 0f);
            blocker.size = new Vector3(3.9f, 3.6f, 0.45f);

            var outSpot = new GameObject("ApproachOutside");
            outSpot.transform.SetParent(doorRoot.transform, false);
            outSpot.transform.localPosition = new Vector3(0f, 0.1f, 3.2f);

            var inSpot = new GameObject("ApproachInside");
            inSpot.transform.SetParent(doorRoot.transform, false);
            inSpot.transform.localPosition = new Vector3(0f, 0.1f, -3.0f);

            var interact = doorRoot.AddComponent<AirlockDoorInteractable>();
            interact.leftDoorLeaf = leftLeaf.transform;
            interact.rightDoorLeaf = rightLeaf.transform;
            interact.doorBlockerCollider = blocker;
            interact.statusLedRenderer = led.GetComponent<Renderer>();
            interact.approachOutside = outSpot.transform;
            interact.approachInside = inSpot.transform;
        }

        private static void BuildPressurizedTunnel(Transform parent, string tunnelName, Vector3 posA, float radA, Vector3 posB, float radB)
        {
            Vector3 flatA = new Vector3(posA.x, 0f, posA.z);
            Vector3 flatB = new Vector3(posB.x, 0f, posB.z);
            Vector3 delta = flatB - flatA;
            float dist = delta.magnitude;
            if (dist < 4f) return;

            float insetA = radA * 0.90f;
            float insetB = radB * 0.90f;
            float span = Mathf.Max(2.5f, dist - insetA - insetB + 0.8f);
            Vector3 dir = delta.normalized;
            Vector3 mid = flatA + dir * (insetA + (dist - insetA - insetB) * 0.5f);

            var tGo = new GameObject(tunnelName);
            tGo.transform.SetParent(parent, false);
            tGo.transform.position = mid;
            tGo.transform.rotation = Quaternion.LookRotation(dir);

            var whiteMat = MakeCeramicMat(new Color(0.95f, 0.96f, 0.98f));
            var darkMat = MakeDeckFloorMat(MarsPalette.MetalDark);
            var goldMat = MakeGoldTrimMat(new Color(0.96f, 0.72f, 0.14f));
            var skylightMat = MakeTransparentMat(new Color(0.55f, 0.82f, 0.96f), 0.22f);

            // Hollow Walk-Through Deck Floor + Side Pressurized Walls + Translucent Skylight Roof
            MakePrim(PrimitiveType.Cube, "TunnelFloorDeck", tGo.transform, new Vector3(0f, 0.08f, 0f), new Vector3(4.1f, 0.16f, span), darkMat);
            foreach (float side in new[] { -1f, 1f })
            {
                MakePrim(PrimitiveType.Cube, "SideWallWhite", tGo.transform, new Vector3(side * 2.08f, 2.05f, 0f), new Vector3(0.26f, 3.8f, span), whiteMat);
                MakePrim(PrimitiveType.Cube, "SideGoldTrim",  tGo.transform, new Vector3(side * 2.12f, 0.65f, 0f), new Vector3(0.32f, 0.42f, span), goldMat);
            }
            // See-through pressurized top canopy so you can watch the Astronaut walk inside tunnels!
            var canopy = MakePrim(PrimitiveType.Cube, "SkylightCanopy", tGo.transform, new Vector3(0f, 3.92f, 0f), new Vector3(4.1f, 0.14f, span), skylightMat);
            Object.DestroyImmediate(canopy.GetComponent<Collider>());

            // Structural Arch Ribs framing the transparent roof canopy
            int ribs = Mathf.Clamp(Mathf.RoundToInt(span / 3.0f), 2, 6);
            for (int i = 0; i < ribs; i++)
            {
                float zOff = Mathf.Lerp(-span * 0.44f, span * 0.44f, ribs == 1 ? 0.5f : i / (float)(ribs - 1));
                var topArch = MakePrim(PrimitiveType.Cube, $"ArchRib_{i}", tGo.transform, new Vector3(0f, 4.02f, zOff), new Vector3(4.48f, 0.22f, 0.30f), darkMat);
                Object.DestroyImmediate(topArch.GetComponent<Collider>());
            }

            // Keep First-Person Eye-View active seamlessly while walking through pressurized tunnels
            var tunnelZone = tGo.AddComponent<WalkablePodInterior>();
            tunnelZone.isTunnelZone = true;
            tunnelZone.tunnelHalfExtents = new Vector2(2.35f, span * 0.56f);
        }

        // -------------------- FURNISHED INTERIORS & INTERACTIVE TASKS --------------------

        private static GameObject MakePropPrim(PrimitiveType pType, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, Vector3 localEuler = default)
        {
            var go = MakePrim(pType, name, parent, localPos, localScale, mat);
            go.transform.localEulerAngles = localEuler;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            return go;
        }

        private static GameObject CreateWorkstation(
            Transform parent, InteriorTaskKind kind, Vector3 localPos, Color accentColor,
            float rPower, float rLife, float rShield, float rScience, bool spawnDefaultOrb = true)
        {
            var go = new GameObject($"Workstation_{kind}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 1.25f, 0f);
            bc.size = new Vector3(2.4f, 2.5f, 2.4f);

            var darkMat = MakeCeramicMat(MarsPalette.MetalDark);
            var ceramicMat = MakeCeramicMat(MarsPalette.MetalCeramic);
            var glowMat = MakeEmissiveMat(accentColor, 1.5f);

            // SpaceKit octagonal base platform + sleek cylindrical console column + terminal monitor
            SpawnKit("platform_low.fbx", go.transform, Vector3.zero, Vector3.zero, 1.25f);
            MakePropPrim(PrimitiveType.Cylinder, "ConsoleBase", go.transform, new Vector3(0f, 0.36f, 0f), new Vector3(1.15f, 0.28f, 1.15f), darkMat);
            MakePropPrim(PrimitiveType.Cylinder, "TrimCollar", go.transform, new Vector3(0f, 0.66f, 0f), new Vector3(1.22f, 0.04f, 1.22f), glowMat);
            MakePropPrim(PrimitiveType.Cylinder, "EmitterLens", go.transform, new Vector3(0f, 0.72f, 0f), new Vector3(0.68f, 0.04f, 0.68f), ceramicMat);

            // Sleek Holographic Energy Spinner Pivot (no ugly floating blocks!)
            var holoPivot = new GameObject("HoloSpinner");
            holoPivot.transform.SetParent(go.transform, false);
            holoPivot.transform.localPosition = new Vector3(0f, 1.48f, 0f);

            if (spawnDefaultOrb)
            {
                MakePropPrim(PrimitiveType.Sphere, "HoloEnergyCore", holoPivot.transform, Vector3.zero, Vector3.one * 0.44f, glowMat);
                MakePropPrim(PrimitiveType.Cylinder, "OrbitRingA", holoPivot.transform, Vector3.zero, new Vector3(0.95f, 0.018f, 0.95f), glowMat, new Vector3(28f, 0f, 18f));
                MakePropPrim(PrimitiveType.Cylinder, "OrbitRingB", holoPivot.transform, Vector3.zero, new Vector3(1.12f, 0.015f, 1.12f), ceramicMat, new Vector3(-32f, 45f, -15f));
            }

            var spot = new GameObject("ApproachSpot");
            spot.transform.SetParent(go.transform, false);
            spot.transform.localPosition = new Vector3(0f, 0.1f, -2.0f);

            var ws = go.AddComponent<InteriorWorkstation>();
            ws.taskKind = kind;
            ws.approachSpot = spot.transform;
            ws.animatedSpinner = holoPivot.transform;
            ws.ringRenderer = CreateGroundRing(go.transform, 1.85f, accentColor);
            ws.rewardPower = rPower;
            ws.rewardLife = rLife;
            ws.rewardShield = rShield;
            ws.rewardScience = rScience;
            return go;
        }

        private static void PopulateCommandPodInterior(Transform pod)
        {
            // Central 3D Holographic Mars Globe with glowing orbital trajectory rings + 4 radial NASA Mission Control Stations
            var holoTable = CreateWorkstation(pod, InteriorTaskKind.CommandMap, new Vector3(0f, 0.14f, 0.4f), MarsPalette.AccentOrange, 5f, 0f, 0f, 6f, false);
            var spinner = holoTable.GetComponent<InteriorWorkstation>().animatedSpinner;
            MakePropPrim(PrimitiveType.Sphere, "MarsHoloGlobe", spinner, Vector3.zero, Vector3.one * 0.88f, MakeEmissiveMat(MarsPalette.AccentOrange, 1.35f));
            MakePropPrim(PrimitiveType.Cylinder, "HoloOrbitRing", spinner, Vector3.zero, new Vector3(1.38f, 0.02f, 1.38f), MakeEmissiveMat(MarsPalette.ShieldCyan, 1.5f), new Vector3(22f, 0f, -16f));

            SpawnKit("desk_computerScreen.fbx", pod, new Vector3(-4.0f, 0.14f, 3.6f), new Vector3(0f, 140f, 0f), 2.5f);
            SpawnKit("desk_chair.fbx", pod, new Vector3(-3.0f, 0.14f, 2.5f), new Vector3(0f, 145f, 0f), 2.5f);
            SpawnKit("desk_computerScreen.fbx", pod, new Vector3(4.0f, 0.14f, 3.6f), new Vector3(0f, -140f, 0f), 2.5f);
            SpawnKit("desk_chair.fbx", pod, new Vector3(3.0f, 0.14f, 2.5f), new Vector3(0f, -145f, 0f), 2.5f);
            SpawnKit("desk_computer.fbx", pod, new Vector3(-4.4f, 0.14f, -3.4f), new Vector3(0f, 45f, 0f), 2.3f);

            // Underground Emergency Bunker Vault Hatch inside Central Command
            var bHatch = CreateWorkstation(pod, InteriorTaskKind.EmergencyBunker, new Vector3(3.8f, 0.14f, -3.5f), MarsPalette.DangerRed, 0f, 0f, 12f, 0f, false);
            var vaultRim = MakeCeramicMat(MarsPalette.MetalDark);
            var hazardRed = MakeEmissiveMat(MarsPalette.DangerRed, 1.3f);
            MakePropPrim(PrimitiveType.Cylinder, "BunkerVaultRim", bHatch.transform, new Vector3(0f, 0.22f, 0f), new Vector3(2.05f, 0.14f, 2.05f), vaultRim);
            MakePropPrim(PrimitiveType.Cylinder, "BunkerVaultLid", bHatch.transform, new Vector3(0f, 0.34f, 0f), new Vector3(1.65f, 0.08f, 1.65f), hazardRed);
            var wheel = bHatch.GetComponent<InteriorWorkstation>().animatedSpinner;
            wheel.localPosition = new Vector3(0f, 0.68f, 0f);
            MakePropPrim(PrimitiveType.Cylinder, "VaultWheelRim", wheel, Vector3.zero, new Vector3(0.75f, 0.06f, 0.75f), MakeCeramicMat(MarsPalette.MetalCeramic));
            SpawnKit("pipe_entrance.fbx", bHatch.transform, new Vector3(0.95f, 0.12f, 0.95f), new Vector3(0f, 225f, 0f), 1.5f);
        }

        private static void PopulateSuitAirlockInterior(Transform pod)
        {
            CreateWorkstation(pod, InteriorTaskKind.SuitLocker, new Vector3(0f, 0.14f, 0.4f), MarsPalette.ShieldCyan, 0f, 8f, 5f, 0f);
            SpawnKit("machine_barrelLarge.fbx", pod, new Vector3(-4.2f, 0.14f, 3.2f), Vector3.zero, 2.8f);
            SpawnKit("machine_barrel.fbx", pod, new Vector3(-2.6f, 0.14f, 4.0f), Vector3.zero, 2.6f);
            SpawnKit("pipe_cornerRound.fbx", pod, new Vector3(-4.0f, 0.14f, -3.2f), new Vector3(0f, 45f, 0f), 2.2f);
            SpawnKit("desk_computerScreen.fbx", pod, new Vector3(3.8f, 0.14f, -3.2f), new Vector3(0f, -45f, 0f), 2.3f);

            // 3 Sculpted NASA Artemis EVA Suit Dock Bays (no giant grey boxes!)
            var tiMat = MakeCeramicMat(MarsPalette.MetalCeramic);
            var visorMat = MakeEmissiveMat(MarsPalette.PowerGold, 1.1f);
            var suitWhite = MakeCeramicMat(Color.white);
            var dockBlue = MakeEmissiveMat(MarsPalette.ShieldCyan, 1.2f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 bayPos = new Vector3(2.8f + i * 1.15f, 0.14f, 3.4f - i * 1.15f);
                var bay = new GameObject($"EvaSuitBay_{i}");
                bay.transform.SetParent(pod, false);
                bay.transform.localPosition = bayPos;
                bay.transform.localEulerAngles = new Vector3(0f, -135f, 0f);

                MakePropPrim(PrimitiveType.Cylinder, "DockBase", bay.transform, new Vector3(0f, 0.12f, 0f), new Vector3(1.1f, 0.12f, 1.1f), tiMat);
                MakePropPrim(PrimitiveType.Cylinder, "FrameLeft", bay.transform, new Vector3(-0.45f, 1.25f, 0f), new Vector3(0.08f, 1.25f, 0.08f), tiMat);
                MakePropPrim(PrimitiveType.Cylinder, "FrameRight", bay.transform, new Vector3(0.45f, 1.25f, 0f), new Vector3(0.08f, 1.25f, 0.08f), tiMat);
                MakePropPrim(PrimitiveType.Cylinder, "StatusStrip", bay.transform, new Vector3(0f, 2.45f, 0f), new Vector3(0.10f, 0.50f, 0.10f), dockBlue, new Vector3(0f, 0f, 90f));
                MakePropPrim(PrimitiveType.Capsule, "SuitTorso", bay.transform, new Vector3(0f, 1.28f, 0f), new Vector3(0.56f, 0.48f, 0.42f), suitWhite);
                MakePropPrim(PrimitiveType.Sphere, "EvaHelmet", bay.transform, new Vector3(0f, 1.98f, 0.02f), Vector3.one * 0.46f, suitWhite);
                MakePropPrim(PrimitiveType.Sphere, "GoldVisor", bay.transform, new Vector3(0f, 1.99f, 0.16f), new Vector3(0.38f, 0.30f, 0.24f), visorMat);
            }
        }

        private static void PopulateMedBayInterior(Transform pod)
        {
            CreateWorkstation(pod, InteriorTaskKind.MedBay, new Vector3(0f, 0.14f, -0.5f), MarsPalette.LifeGreen, 0f, 9f, 0f, 4f);
            SpawnKit("machine_wireless.fbx", pod, new Vector3(4.0f, 0.14f, -3.2f), new Vector3(0f, -135f, 0f), 2.4f);
            SpawnKit("desk_computerScreen.fbx", pod, new Vector3(-3.8f, 0.14f, -3.5f), new Vector3(0f, 40f, 0f), 2.4f);

            // 2 Sleek Sculpted Bio-Recovery Stasis Cradles with overhead Cyan Bio-Scanner Arch & bedside monitor
            var cradleMat = MakeCeramicMat(MarsPalette.MetalCeramic);
            var cushionMat = MakeCeramicMat(new Color(0.16f, 0.34f, 0.52f));
            var scanGlow = MakeEmissiveMat(MarsPalette.ShieldCyan, 1.4f);
            foreach (float x in new[] { -4.2f, 4.2f })
            {
                var bioPod = new GameObject($"BioRecoveryPod_{(x < 0 ? "L" : "R")}");
                bioPod.transform.SetParent(pod, false);
                bioPod.transform.localPosition = new Vector3(x, 0.14f, 2.8f);

                MakePropPrim(PrimitiveType.Cylinder, "PedestalA", bioPod.transform, new Vector3(0f, 0.30f, -0.8f), new Vector3(1.1f, 0.30f, 0.8f), cradleMat);
                MakePropPrim(PrimitiveType.Cylinder, "PedestalB", bioPod.transform, new Vector3(0f, 0.30f, 0.8f), new Vector3(1.1f, 0.30f, 0.8f), cradleMat);
                MakePropPrim(PrimitiveType.Capsule, "BioShell", bioPod.transform, new Vector3(0f, 0.72f, 0f), new Vector3(1.35f, 1.55f, 0.58f), cradleMat, new Vector3(90f, 0f, 0f));
                MakePropPrim(PrimitiveType.Capsule, "BioCushion", bioPod.transform, new Vector3(0f, 0.94f, 0f), new Vector3(1.12f, 1.38f, 0.32f), cushionMat, new Vector3(90f, 0f, 0f));
                MakePropPrim(PrimitiveType.Cylinder, "ScannerArch", bioPod.transform, new Vector3(0f, 1.65f, 0f), new Vector3(1.55f, 0.18f, 0.18f), scanGlow, new Vector3(0f, 0f, 90f));
                SpawnKit("desk_computerScreen.fbx", pod, new Vector3(x * 0.72f, 0.14f, 4.4f), new Vector3(0f, 180f, 0f), 1.9f);
            }
        }

        private static void PopulateGeoLabInterior(Transform pod)
        {
            // Laser Spectrometer Containment Rig inside GeoLab
            var lab = CreateWorkstation(pod, InteriorTaskKind.GeoLab, new Vector3(0f, 0.14f, -0.4f), MarsPalette.SciencePurple, 0f, 0f, 0f, 10f, false);
            var spinner = lab.GetComponent<InteriorWorkstation>().animatedSpinner;
            spinner.localPosition = new Vector3(0f, 1.25f, 0f);
            SpawnKit("rock_crystalsLargeA.fbx", spinner, new Vector3(0f, -0.2f, 0f), new Vector3(0f, 25f, 0f), 1.45f);
            MakePropPrim(PrimitiveType.Cylinder, "SpecimenChamberRing", lab.transform, new Vector3(0f, 1.85f, 0f), new Vector3(1.25f, 0.05f, 1.25f), MakeEmissiveMat(MarsPalette.SciencePurple, 1.4f));
            MakePropPrim(PrimitiveType.Cylinder, "LaserEmitterTop", lab.transform, new Vector3(0f, 2.25f, 0f), new Vector3(0.32f, 0.25f, 0.32f), MakeCeramicMat(MarsPalette.MetalDark));

            SpawnKit("desk_computerScreen.fbx", pod, new Vector3(-4.2f, 0.14f, -3.2f), new Vector3(0f, 45f, 0f), 2.5f);
            SpawnKit("desk_chair.fbx", pod, new Vector3(-3.3f, 0.14f, -2.3f), new Vector3(0f, 45f, 0f), 2.4f);
            SpawnKit("desk_computer.fbx", pod, new Vector3(4.0f, 0.14f, 3.2f), new Vector3(0f, -140f, 0f), 2.4f);
            SpawnKit("machine_wirelessCable.fbx", pod, new Vector3(4.2f, 0.14f, -2.8f), new Vector3(0f, -40f, 0f), 2.4f);
            SpawnKit("machine_barrel.fbx", pod, new Vector3(-4.0f, 0.14f, 3.3f), Vector3.zero, 2.3f);
        }

        private static void PopulateCrewQuartersInterior(Transform pod)
        {
            CreateWorkstation(pod, InteriorTaskKind.CrewQuarters, new Vector3(-3.2f, 0.14f, -2.4f), MarsPalette.PowerGold, 4f, 7f, 0f, 0f);

            var alloyMat = MakeCeramicMat(MarsPalette.MetalCeramic);
            var darkMat = MakeCeramicMat(MarsPalette.MetalDark);
            var navyFabric = MakeCeramicMat(new Color(0.14f, 0.24f, 0.44f));
            var warmLamp = MakeEmissiveMat(new Color(1f, 0.78f, 0.36f), 1.3f);
            var cyanTrim = MakeEmissiveMat(MarsPalette.ShieldCyan, 1.2f);

            // Sleek Pedestal NASA Galley Table + Food Trays, Coffee Mugs & Tablet (replaces giant white disc!)
            var galley = new GameObject("NasaGalleyTable");
            galley.transform.SetParent(pod, false);
            galley.transform.localPosition = new Vector3(0.3f, 0.14f, 1.1f);
            MakePropPrim(PrimitiveType.Cylinder, "TableFoot", galley.transform, new Vector3(0f, 0.08f, 0f), new Vector3(1.1f, 0.08f, 1.1f), darkMat);
            MakePropPrim(PrimitiveType.Cylinder, "TableStem", galley.transform, new Vector3(0f, 0.44f, 0f), new Vector3(0.28f, 0.38f, 0.28f), alloyMat);
            MakePropPrim(PrimitiveType.Cylinder, "TableTop", galley.transform, new Vector3(0f, 0.84f, 0f), new Vector3(2.15f, 0.06f, 2.15f), alloyMat);
            MakePropPrim(PrimitiveType.Cylinder, "TableGlowInlay", galley.transform, new Vector3(0f, 0.89f, 0f), new Vector3(0.65f, 0.015f, 0.65f), cyanTrim);
            MakePropPrim(PrimitiveType.Cylinder, "CoffeeMugA", galley.transform, new Vector3(-0.55f, 0.96f, 0.25f), new Vector3(0.14f, 0.09f, 0.14f), MakeEmissiveMat(MarsPalette.AccentOrange, 0.5f));
            MakePropPrim(PrimitiveType.Cylinder, "CoffeeMugB", galley.transform, new Vector3(0.55f, 0.96f, -0.20f), new Vector3(0.14f, 0.09f, 0.14f), cyanTrim);
            SpawnKit("desk_chair.fbx", pod, new Vector3(-1.35f, 0.14f, 1.1f), new Vector3(0f, 90f, 0f), 2.35f);
            SpawnKit("desk_chair.fbx", pod, new Vector3(1.95f, 0.14f, 1.1f), new Vector3(0f, -90f, 0f), 2.35f);
            SpawnKit("desk_chair.fbx", pod, new Vector3(0.3f, 0.14f, 2.75f), new Vector3(0f, 180f, 0f), 2.35f);

            // 2 Sleek Curved Astronaut Cryo-Sleep Alcoves (ZERO big orange cubes!)
            foreach (float x in new[] { -4.4f, 4.4f })
            {
                var sleeper = new GameObject($"AstronautSleepPod_{(x < 0 ? "L" : "R")}");
                sleeper.transform.SetParent(pod, false);
                sleeper.transform.localPosition = new Vector3(x, 0.14f, 3.4f);
                sleeper.transform.localEulerAngles = new Vector3(0f, x < 0 ? 155f : -155f, 0f);

                MakePropPrim(PrimitiveType.Capsule, "SleepShell", sleeper.transform, new Vector3(0f, 0.55f, 0f), new Vector3(1.38f, 1.45f, 0.62f), alloyMat, new Vector3(90f, 0f, 0f));
                MakePropPrim(PrimitiveType.Capsule, "SleepMattress", sleeper.transform, new Vector3(0f, 0.80f, 0f), new Vector3(1.12f, 1.25f, 0.34f), navyFabric, new Vector3(90f, 0f, 0f));
                MakePropPrim(PrimitiveType.Capsule, "SleepPillow", sleeper.transform, new Vector3(0f, 0.96f, 0.72f), new Vector3(0.52f, 0.36f, 0.22f), MakeCeramicMat(Color.white), new Vector3(0f, 0f, 90f));
                MakePropPrim(PrimitiveType.Sphere, "ReadingLamp", sleeper.transform, new Vector3(0.45f, 1.25f, 0.88f), Vector3.one * 0.20f, warmLamp);
            }

            // Detailed 3D Cosmic Pizza / Burger Synthesizer (with oven chamber, nozzle & pepperoni pizza!)
            var printer = CreateWorkstation(pod, InteriorTaskKind.FoodPrinter, new Vector3(3.4f, 0.14f, -2.5f), new Color(1f, 0.55f, 0.16f), 0f, 8f, 0f, 2f, false);
            printer.GetComponent<InteriorWorkstation>().rewardMorale = 35f;
            var ovenGlow = MakeEmissiveMat(new Color(0.28f, 0.88f, 1.0f), 1.1f);
            MakePropPrim(PrimitiveType.Cylinder, "PrinterLeftRail", printer.transform, new Vector3(-0.48f, 1.28f, 0.15f), new Vector3(0.10f, 0.65f, 0.10f), alloyMat);
            MakePropPrim(PrimitiveType.Cylinder, "PrinterRightRail", printer.transform, new Vector3(0.48f, 1.28f, 0.15f), new Vector3(0.10f, 0.65f, 0.10f), alloyMat);
            MakePropPrim(PrimitiveType.Cylinder, "PrinterTopHood", printer.transform, new Vector3(0f, 1.92f, 0f), new Vector3(1.10f, 0.10f, 1.10f), darkMat);
            MakePropPrim(PrimitiveType.Cylinder, "OvenLightRing", printer.transform, new Vector3(0f, 1.82f, 0f), new Vector3(0.85f, 0.03f, 0.85f), ovenGlow);

            // Spinning 3D Cosmic Pizza sitting inside the Food Printer!
            var pizzaPivot = printer.GetComponent<InteriorWorkstation>().animatedSpinner;
            pizzaPivot.localPosition = new Vector3(0f, 0.95f, 0f);
            MakePropPrim(PrimitiveType.Cylinder, "PizzaTray", pizzaPivot, Vector3.zero, new Vector3(0.88f, 0.025f, 0.88f), alloyMat);
            MakePropPrim(PrimitiveType.Cylinder, "PizzaCrust", pizzaPivot, new Vector3(0f, 0.05f, 0f), new Vector3(0.76f, 0.04f, 0.76f), MakeCeramicMat(new Color(0.92f, 0.68f, 0.30f)));
            MakePropPrim(PrimitiveType.Cylinder, "PizzaCheese", pizzaPivot, new Vector3(0f, 0.08f, 0f), new Vector3(0.66f, 0.025f, 0.66f), MakeEmissiveMat(new Color(1.0f, 0.82f, 0.24f), 0.55f));
            var pepMat = MakeCeramicMat(new Color(0.82f, 0.18f, 0.12f));
            for (int p = 0; p < 5; p++)
            {
                float a = p * 72f * Mathf.Deg2Rad;
                MakePropPrim(PrimitiveType.Cylinder, $"Pep_{p}", pizzaPivot, new Vector3(Mathf.Cos(a) * 0.18f, 0.10f, Mathf.Sin(a) * 0.18f), new Vector3(0.14f, 0.015f, 0.14f), pepMat);
            }

            // Personal crew terminal desk
            SpawnKit("desk_computerScreen.fbx", pod, new Vector3(-3.8f, 0.14f, 0.2f), new Vector3(0f, 95f, 0f), 2.1f);
        }

        private static void PopulateCargoBayInterior(Transform pod)
        {
            CreateWorkstation(pod, InteriorTaskKind.CargoBay, new Vector3(-1.2f, 0.14f, 0.2f), MarsPalette.PowerGold, 10f, 0f, 0f, 0f);

            // Trash-to-Gas Bio-Reactor with glowing emerald plasma digestion tubes
            var trash = CreateWorkstation(pod, InteriorTaskKind.TrashReactor, new Vector3(3.6f, 0.14f, 0.2f), MarsPalette.LifeGreen, 0f, 6f, 0f, 3f);
            trash.GetComponent<InteriorWorkstation>().rewardFuel = 14f;
            var bioTubeMat = MakeEmissiveMat(MarsPalette.LifeGreen, 1.35f);
            MakePropPrim(PrimitiveType.Cylinder, "BioTubeL", trash.transform, new Vector3(-0.48f, 1.30f, 0.45f), new Vector3(0.28f, 0.62f, 0.28f), bioTubeMat);
            MakePropPrim(PrimitiveType.Cylinder, "BioTubeR", trash.transform, new Vector3(0.48f, 1.30f, 0.45f), new Vector3(0.28f, 0.62f, 0.28f), bioTubeMat);

            // Sabatier LOX/CH4 Rocket Fuel Synthesis Manifold with twin pressurized cryo spheres
            var fuelSt = CreateWorkstation(pod, InteriorTaskKind.SabatierFuel, new Vector3(-3.6f, 0.14f, 3.0f), new Color(1.0f, 0.52f, 0.16f), 0f, 0f, 0f, 3f);
            fuelSt.GetComponent<InteriorWorkstation>().rewardFuel = 22f;
            MakePropPrim(PrimitiveType.Sphere, "Ch4Tank", fuelSt.transform, new Vector3(-0.55f, 1.25f, 0.55f), Vector3.one * 0.62f, MakeCeramicMat(MarsPalette.AccentOrange));
            MakePropPrim(PrimitiveType.Sphere, "LoxTank", fuelSt.transform, new Vector3(0.55f, 1.25f, 0.55f), Vector3.one * 0.62f, MakeCeramicMat(MarsPalette.ShieldCyan));

            // SpaceKit Cargo & Pipe Engineering Hardware (no ugly orange crate blocks!)
            SpawnKit("machine_generatorLarge.fbx", pod, new Vector3(2.8f, 0.14f, 3.4f), new Vector3(0f, -135f, 0f), 2.1f);
            SpawnKit("machine_barrelLarge.fbx", pod, new Vector3(1.6f, 0.14f, -3.5f), Vector3.zero, 2.6f);
            SpawnKit("machine_barrel.fbx", pod, new Vector3(-3.8f, 0.14f, -3.2f), Vector3.zero, 2.6f);
            SpawnKit("pipe_straight.fbx", pod, new Vector3(0.8f, 0.14f, 3.5f), new Vector3(0f, 90f, 0f), 2.0f);
            SpawnKit("pipe_cornerRound.fbx", pod, new Vector3(-1.8f, 0.14f, -3.5f), Vector3.zero, 2.0f);
        }

        private static void PopulateCommsLabInterior(Transform pod)
        {
            CreateWorkstation(pod, InteriorTaskKind.TelemetryRack, new Vector3(0f, 0.14f, 0.4f), MarsPalette.SciencePurple, 0f, 0f, 0f, 10f);

            // SpaceKit Deep-Space Wireless Relay Arrays + Cylindrical Quantum Optical Server Columns
            SpawnKit("machine_wireless.fbx", pod, new Vector3(-4.2f, 0.14f, 3.2f), new Vector3(0f, 135f, 0f), 2.5f);
            SpawnKit("machine_wirelessCable.fbx", pod, new Vector3(4.2f, 0.14f, 3.2f), new Vector3(0f, -135f, 0f), 2.5f);

            var tiMat = MakeCeramicMat(MarsPalette.MetalDark);
            var ringBlue = MakeEmissiveMat(MarsPalette.ShieldCyan, 1.5f);
            foreach (float x in new[] { -2.2f, 2.2f })
            {
                MakePropPrim(PrimitiveType.Cylinder, "QuantumCoreColumn", pod, new Vector3(x, 1.55f, 3.8f), new Vector3(0.85f, 1.45f, 0.85f), tiMat);
                for (int r = 0; r < 3; r++)
                    MakePropPrim(PrimitiveType.Cylinder, $"FiberRing_{r}", pod, new Vector3(x, 0.9f + r * 0.72f, 3.8f), new Vector3(0.96f, 0.05f, 0.96f), ringBlue);
            }

            SpawnKit("desk_computerScreen.fbx", pod, new Vector3(-3.8f, 0.14f, -3.5f), new Vector3(0f, 35f, 0f), 2.4f);
            SpawnKit("desk_chair.fbx", pod, new Vector3(-2.9f, 0.14f, -2.5f), new Vector3(0f, 35f, 0f), 2.3f);
            SpawnKit("desk_computer.fbx", pod, new Vector3(3.8f, 0.14f, -3.3f), new Vector3(0f, -35f, 0f), 2.3f);
        }

        private static GameObject MakeOctagonPart(Transform parent, string name, string meshAssetKey, float rBottom, float rTop, float height, float yOffset, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, yOffset, 0f);

            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();

            Directory.CreateDirectory("Assets/Generated");
            string path = $"Assets/Generated/{meshAssetKey}.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            Mesh m = BuildOctagonFrustumMesh(rBottom, rTop, height);
            AssetDatabase.CreateAsset(m, path);

            mf.sharedMesh = m;
            mr.sharedMaterial = mat;
            return go;
        }

        private static Mesh BuildOctagonFrustumMesh(float rBottom, float rTop, float height)
        {
            const int sides = 8;
            float angleOffset = Mathf.PI / sides; // 22.5 deg so flat faces align N/S/E/W & diagonals
            var verts = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();

            // Flat-shaded 8 side quads with crisp UVs
            for (int i = 0; i < sides; i++)
            {
                float a0 = angleOffset + (i / (float)sides) * Mathf.PI * 2f;
                float a1 = angleOffset + ((i + 1) / (float)sides) * Mathf.PI * 2f;

                Vector3 b0 = new Vector3(Mathf.Cos(a0) * rBottom, 0f, Mathf.Sin(a0) * rBottom);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * rBottom, 0f, Mathf.Sin(a1) * rBottom);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * rTop, height, Mathf.Sin(a0) * rTop);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * rTop, height, Mathf.Sin(a1) * rTop);

                int idx = verts.Count;
                verts.Add(b0); verts.Add(b1); verts.Add(t1); verts.Add(t0);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
                // Clockwise outward winding in Unity left-handed space
                tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
                tris.Add(idx + 0); tris.Add(idx + 3); tris.Add(idx + 2);
            }

            // Top cap (upward normal = +Y) with planar XZ UVs so deck & roof textures tile cleanly
            int centerIdx = verts.Count;
            verts.Add(new Vector3(0f, height, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            float invScale = 1f / Mathf.Max(1f, rTop * 2f);
            for (int i = 0; i < sides; i++)
            {
                float a0 = angleOffset + (i / (float)sides) * Mathf.PI * 2f;
                float a1 = angleOffset + ((i + 1) / (float)sides) * Mathf.PI * 2f;
                int v0 = verts.Count;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * rTop, height, Mathf.Sin(a0) * rTop);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * rTop, height, Mathf.Sin(a1) * rTop);
                verts.Add(p0);
                verts.Add(p1);
                uvs.Add(new Vector2(p0.x * invScale + 0.5f, p0.z * invScale + 0.5f));
                uvs.Add(new Vector2(p1.x * invScale + 0.5f, p1.z * invScale + 0.5f));
                tris.Add(centerIdx); tris.Add(v0 + 1); tris.Add(v0);
            }

            var m = new Mesh();
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        private static Material MakeMat(Color color)
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.SetFloat("_Glossiness", 0.30f);
            return mat;
        }

        private static Material MakeCeramicMat(Color color)
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.SetFloat("_Metallic", 0.12f);
            mat.SetFloat("_Glossiness", 0.54f);
            if (MarsPbrTextures.CeramicAlbedo != null)
            {
                mat.mainTexture = MarsPbrTextures.CeramicAlbedo;
                mat.mainTextureScale = new Vector2(2f, 2f);
            }
            if (MarsPbrTextures.CeramicNormal != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", MarsPbrTextures.CeramicNormal);
                mat.SetFloat("_BumpScale", 0.72f);
            }
            return mat;
        }

        private static Material MakeGoldTrimMat(Color color)
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.SetFloat("_Metallic", 0.54f);
            mat.SetFloat("_Glossiness", 0.68f);
            if (MarsPbrTextures.GoldTrimAlbedo != null)
            {
                mat.mainTexture = MarsPbrTextures.GoldTrimAlbedo;
                mat.mainTextureScale = new Vector2(2f, 1f);
            }
            if (MarsPbrTextures.GoldTrimNormal != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", MarsPbrTextures.GoldTrimNormal);
                mat.SetFloat("_BumpScale", 0.65f);
            }
            return mat;
        }

        private static Material MakeDeckFloorMat(Color color)
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.SetFloat("_Metallic", 0.28f);
            mat.SetFloat("_Glossiness", 0.60f);
            if (MarsPbrTextures.TechDeckAlbedo != null)
            {
                mat.mainTexture = MarsPbrTextures.TechDeckAlbedo;
                mat.mainTextureScale = new Vector2(3f, 3f);
            }
            if (MarsPbrTextures.TechDeckNormal != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", MarsPbrTextures.TechDeckNormal);
                mat.SetFloat("_BumpScale", 0.75f);
            }
            return mat;
        }

        private static Material MakeSolarCellMat(Color color)
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.SetFloat("_Metallic", 0.44f);
            mat.SetFloat("_Glossiness", 0.88f);
            if (MarsPbrTextures.SolarCellAlbedo != null)
            {
                mat.mainTexture = MarsPbrTextures.SolarCellAlbedo;
                mat.mainTextureScale = new Vector2(2f, 2f);
            }
            if (MarsPbrTextures.SolarCellNormal != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", MarsPbrTextures.SolarCellNormal);
                mat.SetFloat("_BumpScale", 0.65f);
            }
            return mat;
        }

        private static Material MakeEmissiveMat(Color color, float emissionMul = 1f)
        {
            var mat = MakeMat(color);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * emissionMul);
            return mat;
        }

        private static Material MakeTransparentMat(Color color, float alpha)
        {
            var mat = new Material(Shader.Find("Standard"));
            color.a = alpha;
            mat.color = color;
            mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 0.5f);
            return mat;
        }

        private static ParticleSystem CreateDustParticleSystem(Transform parent)
        {
            var go = new GameObject("DustStormVFX");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 3f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 4.5f;
            main.startSpeed = 6.5f;
            main.startSize = 0.28f;
            main.startColor = new Color(MarsPalette.StormFog.r, MarsPalette.StormFog.g, MarsPalette.StormFog.b, 0.45f);
            main.maxParticles = 450;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(48f, 6f, 48f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = 5.5f;
            vel.z = 2.0f;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
            return ps;
        }

        private static ParticleSystem CreateSolarFlareParticleSystem(Transform parent)
        {
            var go = new GameObject("SolarFlareVFX");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 18f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.startLifetime = 2.2f;
            main.startSpeed = 11f;
            main.startSize = 0.35f;
            main.startColor = new Color(1f, 0.65f, 0.20f, 0.85f);
            main.maxParticles = 300;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(44f, 1f, 44f);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
            return ps;
        }

        private static ParticleSystem CreateFootDustParticles(Transform parent)
        {
            var go = new GameObject("FootDustVFX");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.startLifetime = 0.7f;
            main.startSpeed = 1.2f;
            main.startSize = 0.35f;
            main.startColor = new Color(MarsPalette.TerrainBasin.r, MarsPalette.TerrainBasin.g, MarsPalette.TerrainBasin.b, 0.55f);
            var em = ps.emission;
            em.rateOverTime = 16f;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
            return ps;
        }

        private static GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color bgColor, bool rounded = false, bool pill = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            if (bgColor.a > 0.001f)
            {
                var img = go.AddComponent<Image>();
                img.color = bgColor;
                if (rounded)
                {
                    img.sprite = pill ? MarsUIAssets.RoundedPillSprite : MarsUIAssets.RoundedCardSprite;
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = pill ? 2.0f : 1.75f;
                }
            }
            return go;
        }

        private static Text CreateText(string name, Transform parent, string content, int size, FontStyle style, TextAnchor align, Color col, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, bool supersample = true)
        {
            var go = CreatePanel(name, parent, anchorMin, anchorMax, offsetMin, offsetMax, Color.clear);
            var rt = go.GetComponent<RectTransform>();
            var t = go.AddComponent<Text>();

            // Prefer cleaner SemiBold glyph spacing on compact UI chips (size <= 13) so letters never touch
            bool preferSemiBold = (size <= 13 && _uiFont != null);
            bool useBoldFile = (style == FontStyle.Bold && _uiBoldFont != null);
            t.font = preferSemiBold ? _uiFont : (useBoldFile ? _uiBoldFont : _uiFont);
            t.text = content;
            t.fontStyle = (preferSemiBold || useBoldFile) ? FontStyle.Normal : style;
            t.lineSpacing = 1.20f;
            t.resizeTextForBestFit = false;
            t.alignment = align;
            t.color = col;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;

            if (supersample)
            {
                // 2x supersampling: double RectTransform box around center pivot, double fontSize, 0.5x localScale
                Vector2 aMid = (anchorMin + anchorMax) * 0.5f;
                Vector2 aHalf = (anchorMax - anchorMin) * 0.5f;
                rt.anchorMin = aMid - aHalf * 2f;
                rt.anchorMax = aMid + aHalf * 2f;
                Vector2 oMid = (offsetMin + offsetMax) * 0.5f;
                Vector2 oSize = offsetMax - offsetMin;
                rt.offsetMin = oMid - oSize;
                rt.offsetMax = oMid + oSize;
                rt.localScale = new Vector3(0.5f, 0.5f, 1f);
                t.fontSize = Mathf.RoundToInt(size * 2.90f);
            }
            else
            {
                rt.offsetMin = offsetMin * 1.45f;
                rt.offsetMax = offsetMax * 1.45f;
                t.fontSize = Mathf.RoundToInt(size * 1.55f);
            }

            // Keep small/body text razor-sharp without muddying black shadow halos; use subtle shadow only on big headers
            if (size >= 18)
            {
                var shadow = go.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
                shadow.effectDistance = supersample ? new Vector2(1.8f, -1.8f) : new Vector2(1.0f, -1.0f);
            }
            return t;
        }

        private static Button CreateButton(string name, Transform parent, string label, Vector2 anchorMin, Vector2 anchorMax, Color bgColor, out Text labelOut, int fontSize, Sprite icon = null, bool pill = false)
        {
            var go = CreatePanel(name, parent, anchorMin, anchorMax, Vector2.zero, Vector2.zero, bgColor, true, pill);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();

            if (icon != null)
            {
                var iconGo = CreatePanel("Icon", go.transform, new Vector2(0.06f, 0.22f), new Vector2(0.24f, 0.78f), Vector2.zero, Vector2.zero, Color.white);
                var iconImg = iconGo.GetComponent<Image>();
                iconImg.sprite = icon;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                labelOut = CreateText("Label", go.transform, label, fontSize, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, new Vector2(0.26f, 0.05f), new Vector2(0.95f, 0.95f), Vector2.zero, Vector2.zero);
            }
            else
            {
                labelOut = CreateText("Label", go.transform, label, fontSize, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one, new Vector2(8, 2), new Vector2(-8, -2));
            }
            return btn;
        }

        private static void BuildBar(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color fillCol, Sprite icon, out Image fillImg, out Text labelTxt)
        {
            var card = CreatePanel(name, parent, anchorMin, anchorMax, Vector2.zero, Vector2.zero, MarsPalette.CardBg, true);

            if (icon != null)
            {
                var iconGo = CreatePanel("Icon", card.transform, new Vector2(0.04f, 0.18f), new Vector2(0.21f, 0.82f), Vector2.zero, Vector2.zero, fillCol);
                var iconImg = iconGo.GetComponent<Image>();
                iconImg.sprite = icon;
                iconImg.preserveAspect = true;
            }

            labelTxt = CreateText("Label", card.transform, name, 14, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white, new Vector2(0.24f, 0.46f), new Vector2(0.97f, 0.96f), Vector2.zero, Vector2.zero);

            var track = CreatePanel("Track", card.transform, new Vector2(0.25f, 0.16f), new Vector2(0.94f, 0.42f), Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.10f, 1f), true, true);
            var fillGo = CreatePanel("Fill", track.transform, Vector2.zero, new Vector2(0.8f, 1f), Vector2.zero, Vector2.zero, fillCol, true, true);
            fillImg = fillGo.GetComponent<Image>();
        }

        private static Material CreateAndSaveMarsSkybox()
        {
            Directory.CreateDirectory("Assets/Generated");
            const string skyPath = "Assets/Generated/MarsProceduralSky.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (existing != null) AssetDatabase.DeleteAsset(skyPath);

            var shader = Shader.Find("Skybox/Procedural");
            if (shader == null) return null;

            var mat = new Material(shader);
            mat.SetFloat("_SunSize", 0.028f);
            mat.SetFloat("_SunSizeConvergence", 7f);
            mat.SetFloat("_AtmosphereThickness", 0.45f);
            mat.SetFloat("_Exposure", 1.02f);
            mat.SetColor("_SkyTint", MarsPalette.SkyDayTop);
            mat.SetColor("_GroundColor", MarsPalette.SkyDayHorizon);
            AssetDatabase.CreateAsset(mat, skyPath);
            return mat;
        }

        private static void PersistTerrainAssets(GameObject terrainGo)
        {
            Directory.CreateDirectory("Assets/Generated");
            var mf = terrainGo.GetComponent<MeshFilter>();
            var mr = terrainGo.GetComponent<MeshRenderer>();
            var mc = terrainGo.GetComponent<MeshCollider>();

            if (mf != null && mf.sharedMesh != null)
            {
                const string meshPath = "Assets/Generated/JezeroTerrainMesh.asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null) AssetDatabase.DeleteAsset(meshPath);
                AssetDatabase.CreateAsset(mf.sharedMesh, meshPath);
                if (mc != null) mc.sharedMesh = mf.sharedMesh;
            }

            if (mr != null && mr.sharedMaterial != null)
            {
                var mat = mr.sharedMaterial;
                if (mat.mainTexture is Texture2D tex)
                {
                    const string texPath = "Assets/Generated/MarsJezeroAlbedo.asset";
                    if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) != null) AssetDatabase.DeleteAsset(texPath);
                    AssetDatabase.CreateAsset(tex, texPath);
                }

                if (MarsPbrTextures.TerrainMacroNormal != null)
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", MarsPbrTextures.TerrainMacroNormal);
                    mat.SetFloat("_BumpScale", 0.72f);
                }
                if (MarsPbrTextures.TerrainDetailAlbedo != null)
                {
                    mat.EnableKeyword("_DETAIL_MULX2");
                    mat.SetTexture("_DetailAlbedoMap", MarsPbrTextures.TerrainDetailAlbedo);
                    mat.SetTextureScale("_DetailAlbedoMap", new Vector2(48f, 48f));
                }
                if (MarsPbrTextures.TerrainDetailNormal != null)
                {
                    mat.SetTexture("_DetailNormalMap", MarsPbrTextures.TerrainDetailNormal);
                    mat.SetTextureScale("_DetailNormalMap", new Vector2(48f, 48f));
                    mat.SetFloat("_DetailNormalMapScale", 0.90f);
                }

                const string matPath = "Assets/Generated/MarsTerrainLitMat.mat";
                if (AssetDatabase.LoadAssetAtPath<Material>(matPath) != null) AssetDatabase.DeleteAsset(matPath);
                AssetDatabase.CreateAsset(mat, matPath);
            }
        }
    }
}
#endif
