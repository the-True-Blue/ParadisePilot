using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using ParadisePilot.Core;
using ParadisePilot.Discovery;
using ParadisePilot.Flight;

public static class BuildPhase3Scene
{
    private const string MainScenePath = "Assets/Scenes/MainGlobe_Prototype.unity";
    private const string PlayerPrefabPath = "Assets/Prefabs/Player_Aircraft.prefab";
    private const string ShimmerRingPrefabPath = "Assets/Prefabs/ShimmerRing.prefab";
    private const string MeshesDir = "Assets/Meshes";
    private const string MatDir = "Assets/Materials/Phase3_VFX";
    private const string PCRendererPath = "Assets/Settings/PC_Renderer.asset";
    private const string PCRPAssetPath = "Assets/Settings/PC_RPAsset.asset";
    private const string VolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";

    public static string Run()
    {
        var sb = new StringBuilder();

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // Verify GoldenSky now compiles cleanly
        Shader skyShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/ParadisePilot_GoldenSky.shader");
        if (skyShader == null || ShaderUtil.ShaderHasError(skyShader))
            throw new Exception("ParadisePilot_GoldenSky.shader failed to compile!");
        sb.AppendLine("GoldenSky shader: OK (0 errors)");

        EnsureFolder(MeshesDir);
        EnsureFolder(MatDir);
        EnsureFolder("Assets/Prefabs");

        // 1. Procedural High-Density Meshes (Ocean 500m, Atmosphere 542m, ShimmerRing Torus 8m)
        Mesh oceanMesh = CreateOrUpdateSphereMesh($"{MeshesDir}/SM_GlobeOceanSphere.asset", 500f, 128, 64);
        Mesh atmoMesh = CreateOrUpdateSphereMesh($"{MeshesDir}/SM_AtmosphereSphere.asset", 542f, 96, 48);
        Mesh torusMesh = CreateOrUpdateTorusMesh($"{MeshesDir}/SM_ShimmerRingTorus.asset", 8.0f, 0.48f, 48, 16);
        Mesh shoalMesh = CreateOrUpdateCoastalShoalMesh($"{MeshesDir}/SM_IslandCoastalShoal.asset", 28f, 92f, 2.2f, -24f, 48);
        sb.AppendLine($"Meshes built: Ocean({oceanMesh.vertexCount}v), Atmo({atmoMesh.vertexCount}v), Torus({torusMesh.vertexCount}v), Shoal({shoalMesh.vertexCount}v)");

        // 2. Materials
        Shader oceanShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/StylizedCurvedOcean.shadergraph");
        Material oceanMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/M_StylizedOcean.mat");
        oceanMat.shader = oceanShader;
        oceanMat.SetColor("_ShallowColor", new Color(0.10f, 0.94f, 0.88f, 1f));
        oceanMat.SetColor("_DeepColor", new Color(0.05f, 0.34f, 0.76f, 1f));
        oceanMat.SetFloat("_DepthDistance", 26f);
        oceanMat.SetColor("_FoamColor", new Color(1.0f, 0.98f, 0.92f, 1f));
        oceanMat.SetFloat("_FoamDistance", 6.5f);
        oceanMat.SetFloat("_FoamCutoff", 0.30f);
        oceanMat.SetFloat("_RippleScale", 0.14f);
        oceanMat.SetFloat("_RippleSpeed", 1.15f);
        oceanMat.SetFloat("_RippleStrength", 0.42f);
        oceanMat.SetColor("_SunGlintColor", new Color(1.65f, 1.38f, 0.82f, 1f));
        oceanMat.SetFloat("_SunGlintPower", 72f);
        oceanMat.SetFloat("_SunGlintStrength", 0.85f);
        oceanMat.SetFloat("_WaveFrequency", 32f);
        oceanMat.SetFloat("_WaveSpeed", 1.1f);
        oceanMat.SetFloat("_WaveAmplitude", 0.38f);
        oceanMat.SetFloat("_ShallowAlpha", 0.80f);
        oceanMat.SetFloat("_DeepAlpha", 0.98f);
        EditorUtility.SetDirty(oceanMat);

        Material islandSGMat = CreateOrUpdateMat($"{MatDir}/M_Island_SG_Toon.mat", "Assets/Shaders/SG_ParadiseToon.shadergraph");
        islandSGMat.SetColor("_BaseColor", new Color(0.96f, 0.68f, 0.48f, 1f));
        islandSGMat.SetColor("_ShadowColor", new Color(0.46f, 0.38f, 0.68f, 1f));
        islandSGMat.SetFloat("_RampThreshold", 0.45f);
        islandSGMat.SetFloat("_RampSmoothness", 0.05f);
        islandSGMat.SetColor("_RimColor", new Color(1.15f, 0.90f, 0.56f, 1f));
        islandSGMat.SetFloat("_RimPower", 2.8f);
        islandSGMat.SetFloat("_RimStrength", 0.75f);
        islandSGMat.SetFloat("_SpecularStrength", 0.15f);
        islandSGMat.SetFloat("_UseGlobalRestoration", 1f);
        islandSGMat.SetFloat("_LocalRestoration", 1f);
        EditorUtility.SetDirty(islandSGMat);

        Material shoalMat = CreateOrUpdateMat($"{MatDir}/M_Island_SandShoal.mat", "Assets/Shaders/SG_ParadiseToon.shadergraph");
        shoalMat.SetColor("_BaseColor", new Color(0.98f, 0.86f, 0.62f, 1f));
        shoalMat.SetColor("_ShadowColor", new Color(0.32f, 0.46f, 0.64f, 1f));
        shoalMat.SetFloat("_RampThreshold", 0.45f);
        shoalMat.SetFloat("_RampSmoothness", 0.06f);
        shoalMat.SetColor("_RimColor", new Color(1.0f, 0.92f, 0.70f, 1f));
        shoalMat.SetFloat("_RimPower", 3.5f);
        shoalMat.SetFloat("_RimStrength", 0.35f);
        shoalMat.SetFloat("_SpecularStrength", 0.05f);
        shoalMat.SetFloat("_UseGlobalRestoration", 1f);
        shoalMat.SetFloat("_LocalRestoration", 1f);
        EditorUtility.SetDirty(shoalMat);

        Material atmoMat = CreateOrUpdateMat($"{MatDir}/M_AtmosphereRim.mat", "Assets/Shaders/SG_AtmosphereRim.shadergraph");
        atmoMat.SetColor("_RimColor", new Color(0.35f, 0.82f, 1.0f, 1f));
        atmoMat.SetFloat("_RimPower", 4.6f);
        atmoMat.SetFloat("_RimIntensity", 0.72f);
        atmoMat.SetFloat("_AlphaScale", 0.32f);
        EditorUtility.SetDirty(atmoMat);

        Material skyMat = CreateOrUpdateMat($"{MatDir}/M_GoldenHour_GradientSky.mat", "Assets/Shaders/ParadisePilot_GoldenSky.shader");
        skyMat.SetColor("_ZenithColor", new Color(0.11f, 0.36f, 0.76f, 1f));
        skyMat.SetColor("_MidSkyColor", new Color(0.36f, 0.74f, 0.90f, 1f));
        skyMat.SetColor("_HorizonColor", new Color(1.00f, 0.72f, 0.42f, 1f));
        skyMat.SetColor("_NadirColor", new Color(0.14f, 0.22f, 0.44f, 1f));
        skyMat.SetColor("_SunColor", new Color(2.5f, 1.95f, 1.2f, 1f));
        skyMat.SetColor("_SunHaloColor", new Color(1.0f, 0.68f, 0.34f, 1f));
        EditorUtility.SetDirty(skyMat);

        Material ringMat = CreateOrUpdateMat($"{MatDir}/M_ShimmerRing.mat", "Assets/Shaders/SG_ShimmerRing.shadergraph");
        ringMat.SetColor("_RingColor", new Color(0.06f, 1.25f, 1.75f, 1f));
        ringMat.SetColor("_AccentColor", new Color(1.75f, 1.18f, 0.18f, 1f));
        ringMat.SetFloat("_FresnelPower", 2.0f);
        ringMat.SetFloat("_NoiseScale", 14f);
        ringMat.SetFloat("_ScrollSpeed", 0.85f);
        ringMat.SetFloat("_PulseSpeed", 2.2f);
        EditorUtility.SetDirty(ringMat);

        Material speedLinesMat = CreateOrUpdateMat($"{MatDir}/M_SpeedLines_FullScreen.mat", "Assets/Shaders/ParadisePilot_SpeedLinesFullScreen.shader");
        speedLinesMat.SetColor("_LineColor", new Color(1.0f, 0.96f, 0.84f, 1f));
        speedLinesMat.SetFloat("_SpeedLineIntensity", 0f);
        EditorUtility.SetDirty(speedLinesMat);

        Material shockwaveMat = CreateOrUpdateMat($"{MatDir}/M_RestorationShockwave.mat", "Assets/Shaders/ParadisePilot_RestorationShockwave.shader");
        shockwaveMat.SetFloat("_Alpha", 0f);
        EditorUtility.SetDirty(shockwaveMat);

        Material sprayParticleMat = CreateOrUpdateParticleMat($"{MatDir}/M_WaterSpray_Particle.mat", new Color(0.92f, 0.98f, 1f, 0.78f));
        Material burstParticleMat = CreateOrUpdateParticleMat($"{MatDir}/M_RingBurst_Particle.mat", new Color(1.6f, 1.35f, 0.55f, 0.95f));

        // 3. Configure URP Asset & Renderer Feature (Speed Lines Full Screen Pass)
        ConfigureURPAssetAndRenderer(speedLinesMat, sb);

        // 4. Configure Global Volume Profile (ACES, Bloom ~1.5 / ~1.0, light Vignette, saturated golden-hour)
        ConfigureVolumeProfile(sb);

        // 5. Open MainGlobe_Prototype & assemble Ocean, Shoal, Atmosphere, Lighting, ShimmerRing, RestorationBurst, Player VFX
        Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

        // Skybox + Trilight Ambient (purple-blue ground shadows, never black!) + warm haze fog
        RenderSettings.skybox = skyMat;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.42f, 0.69f, 0.94f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.96f, 0.78f, 0.58f, 1f);
        RenderSettings.ambientGroundColor = new Color(0.24f, 0.21f, 0.42f, 1f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.68f, 0.82f, 0.92f, 1f);
        RenderSettings.fogDensity = 0.00028f;

        // Golden-hour Directional Light (angled upper-right ahead so sun disc + island rim light pop cleanly!)
        Light dirLight = UnityEngine.Object.FindAnyObjectByType<Light>();
        if (dirLight != null && dirLight.type == LightType.Directional)
        {
            dirLight.transform.rotation = Quaternion.Euler(22f, -48f, 0f);
            dirLight.useColorTemperature = false;
            dirLight.color = new Color(1.0f, 0.88f, 0.66f, 1f);
            dirLight.intensity = 2.15f;
            dirLight.shadows = LightShadows.Soft;
            RenderSettings.sun = dirLight;
            EditorUtility.SetDirty(dirLight);
        }

        // Update Ocean_Sphere with smooth 500m sphere mesh & StylizedCurvedOcean material
        GameObject oceanObj = GameObject.Find("Ocean_Sphere");
        int waterLayer = LayerMask.NameToLayer("Water");
        int terrainLayer = LayerMask.NameToLayer("Terrain");
        if (oceanObj != null)
        {
            oceanObj.layer = waterLayer;
            oceanObj.transform.localPosition = Vector3.zero;
            oceanObj.transform.localRotation = Quaternion.identity;
            oceanObj.transform.localScale = Vector3.one;

            MeshFilter mf = oceanObj.GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = oceanMesh;

            MeshRenderer mr = oceanObj.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = oceanMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }

            SphereCollider sc = oceanObj.GetComponent<SphereCollider>();
            if (sc != null)
            {
                sc.radius = 500f;
                sc.center = Vector3.zero;
            }
            EditorUtility.SetDirty(oceanObj);
        }

        // Update Island_Test_SeaStack + add sloped underwater sand shoal so ocean depth gradient & foam pop!
        GameObject islandObj = GameObject.Find("Island_Test_SeaStack");
        if (islandObj != null)
        {
            islandObj.layer = terrainLayer;
            MeshRenderer mr = islandObj.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = islandSGMat;

            Transform existingShoal = islandObj.transform.parent.Find("Island_CoastalShoal");
            if (existingShoal != null) UnityEngine.Object.DestroyImmediate(existingShoal.gameObject);

            GameObject shoal = new GameObject("Island_CoastalShoal");
            shoal.layer = terrainLayer;
            shoal.transform.SetParent(islandObj.transform.parent, false);
            shoal.transform.localPosition = new Vector3(0f, 500f, 0f);
            shoal.transform.localRotation = Quaternion.identity;
            shoal.transform.localScale = Vector3.one;
            shoal.AddComponent<MeshFilter>().sharedMesh = shoalMesh;
            MeshRenderer smr = shoal.AddComponent<MeshRenderer>();
            smr.sharedMaterial = shoalMat;
            shoal.AddComponent<MeshCollider>().sharedMesh = shoalMesh;
        }

        // Add Fresnel Atmosphere Rim Sphere around globe
        GameObject planetCore = GameObject.Find("Planet_Core");
        if (planetCore != null)
        {
            Transform existingAtmo = planetCore.transform.Find("Atmosphere_Rim_Sphere");
            if (existingAtmo != null) UnityEngine.Object.DestroyImmediate(existingAtmo.gameObject);

            GameObject atmoObj = new GameObject("Atmosphere_Rim_Sphere");
            atmoObj.transform.SetParent(planetCore.transform, false);
            atmoObj.transform.localPosition = Vector3.zero;
            atmoObj.transform.localRotation = Quaternion.identity;
            atmoObj.transform.localScale = Vector3.one;
            atmoObj.AddComponent<MeshFilter>().sharedMesh = atmoMesh;
            MeshRenderer amr = atmoObj.AddComponent<MeshRenderer>();
            amr.sharedMaterial = atmoMat;
            amr.shadowCastingMode = ShadowCastingMode.Off;
            amr.receiveShadows = false;
        }

        // Upgrade ShimmerRing_Target with 3D Torus Mesh, SG_ShimmerRing material, Collect Burst Particles & Flash Light, and save Prefab
        ShimmerRing ring = UnityEngine.Object.FindAnyObjectByType<ShimmerRing>();
        if (ring != null)
        {
            GameObject ringGo = ring.gameObject;
            Transform vis = ringGo.transform.Find("Visual_Ring");
            if (vis != null)
            {
                vis.localPosition = Vector3.zero;
                vis.localRotation = Quaternion.identity;
                vis.localScale = Vector3.one;
                MeshFilter mf = vis.GetComponent<MeshFilter>() ?? vis.gameObject.AddComponent<MeshFilter>();
                mf.sharedMesh = torusMesh;
                MeshRenderer mr = vis.GetComponent<MeshRenderer>() ?? vis.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = ringMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // Collect Burst ParticleSystem
            Transform oldBurst = ringGo.transform.Find("CollectBurst_Particles");
            if (oldBurst != null) UnityEngine.Object.DestroyImmediate(oldBurst.gameObject);
            GameObject burstGo = new GameObject("CollectBurst_Particles");
            burstGo.transform.SetParent(ringGo.transform, false);
            ParticleSystem burstPS = ConfigureRingBurstParticles(burstGo, burstParticleMat);

            // Smooth Collect Flash Point Light (scaled by _VFXIntensity in ShimmerRing.cs)
            Transform oldLight = ringGo.transform.Find("CollectFlash_Light");
            if (oldLight != null) UnityEngine.Object.DestroyImmediate(oldLight.gameObject);
            GameObject flashGo = new GameObject("CollectFlash_Light");
            flashGo.transform.SetParent(ringGo.transform, false);
            Light flashLight = flashGo.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1.0f, 0.90f, 0.55f, 1f);
            flashLight.range = 38f;
            flashLight.intensity = 0f;
            flashLight.enabled = false;

            SerializedObject ringSO = new SerializedObject(ring);
            if (vis != null) ringSO.FindProperty("visualRoot").objectReferenceValue = vis.gameObject;
            ringSO.FindProperty("collectBurstParticles").objectReferenceValue = burstPS;
            ringSO.FindProperty("collectFlashLight").objectReferenceValue = flashLight;
            ringSO.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAssetAndConnect(ringGo, ShimmerRingPrefabPath, InteractionMode.AutomatedAction);
            ringGo.name = "ShimmerRing_Target";
            sb.AppendLine($"Updated ShimmerRing_Target & saved {ShimmerRingPrefabPath}");
        }

        // Add RestorationBurst_Manager with Shockwave Sphere
        GameObject oldRest = GameObject.Find("RestorationBurst_Manager");
        if (oldRest != null) UnityEngine.Object.DestroyImmediate(oldRest);
        GameObject restMgr = new GameObject("RestorationBurst_Manager");
        RestorationBurstController restCtrl = restMgr.AddComponent<RestorationBurstController>();

        GameObject shockSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shockSphere.name = "Restoration_Shockwave_Sphere";
        shockSphere.transform.SetParent(restMgr.transform, false);
        UnityEngine.Object.DestroyImmediate(shockSphere.GetComponent<Collider>());
        MeshRenderer shockMR = shockSphere.GetComponent<MeshRenderer>();
        shockMR.sharedMaterial = shockwaveMat;
        shockMR.shadowCastingMode = ShadowCastingMode.Off;
        shockMR.receiveShadows = false;
        shockSphere.SetActive(false);

        Volume globalVol = UnityEngine.Object.FindAnyObjectByType<Volume>();
        SerializedObject restSO = new SerializedObject(restCtrl);
        restSO.FindProperty("shockwaveSphere").objectReferenceValue = shockSphere.transform;
        restSO.FindProperty("shockwaveRenderer").objectReferenceValue = shockMR;
        restSO.FindProperty("globalVolume").objectReferenceValue = globalVol;
        restSO.FindProperty("initialRestoration").floatValue = 1f;
        restSO.ApplyModifiedPropertiesWithoutUndo();

        // Add SpeedLinesController + WaterSkimVFX (Spray & Wake) onto Player_Aircraft.prefab
        using (var editScope = new PrefabUtility.EditPrefabContentsScope(PlayerPrefabPath))
        {
            GameObject pRoot = editScope.prefabContentsRoot;
            ArcadeFlightController flight = pRoot.GetComponent<ArcadeFlightController>();

            SpeedLinesController slc = pRoot.GetComponent<SpeedLinesController>() ?? pRoot.AddComponent<SpeedLinesController>();
            SerializedObject slcSO = new SerializedObject(slc);
            slcSO.FindProperty("flightController").objectReferenceValue = flight;
            slcSO.FindProperty("speedLinesMaterial").objectReferenceValue = speedLinesMat;
            slcSO.ApplyModifiedPropertiesWithoutUndo();

            WaterSkimVFX skim = pRoot.GetComponent<WaterSkimVFX>() ?? pRoot.AddComponent<WaterSkimVFX>();
            Transform oldSpray = pRoot.transform.Find("WaterSkim_Spray");
            if (oldSpray != null) UnityEngine.Object.DestroyImmediate(oldSpray.gameObject);
            Transform oldWake = pRoot.transform.Find("WaterSkim_Wake");
            if (oldWake != null) UnityEngine.Object.DestroyImmediate(oldWake.gameObject);

            GameObject sprayGo = new GameObject("WaterSkim_Spray");
            sprayGo.transform.SetParent(pRoot.transform, false);
            ParticleSystem sprayPS = ConfigureWaterSprayParticles(sprayGo, sprayParticleMat, isWake: false);

            GameObject wakeGo = new GameObject("WaterSkim_Wake");
            wakeGo.transform.SetParent(pRoot.transform, false);
            ParticleSystem wakePS = ConfigureWaterSprayParticles(wakeGo, sprayParticleMat, isWake: true);

            SerializedObject skimSO = new SerializedObject(skim);
            skimSO.FindProperty("flightController").objectReferenceValue = flight;
            skimSO.FindProperty("sprayParticles").objectReferenceValue = sprayPS;
            skimSO.FindProperty("wakeParticles").objectReferenceValue = wakePS;
            skimSO.ApplyModifiedPropertiesWithoutUndo();
        }

        // Save scene & assets
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        sb.AppendLine("Phase 3 Scene, Lighting, Volume, Ocean, Atmosphere, ShimmerRing & VFX complete!");
        return sb.ToString();
    }

    private static void ConfigureURPAssetAndRenderer(Material speedLinesMat, StringBuilder sb)
    {
        UniversalRenderPipelineAsset rpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PCRPAssetPath);
        if (rpAsset != null)
        {
            rpAsset.supportsCameraDepthTexture = true;
            rpAsset.supportsCameraOpaqueTexture = true;
            rpAsset.supportsHDR = true;
            rpAsset.shadowDistance = 250f;
            EditorUtility.SetDirty(rpAsset);
            sb.AppendLine($"PC_RPAsset updated: Depth={rpAsset.supportsCameraDepthTexture}, Opaque={rpAsset.supportsCameraOpaqueTexture}, HDR={rpAsset.supportsHDR}, ShadowDist={rpAsset.shadowDistance}");
        }

        ScriptableRendererData rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(PCRendererPath);
        if (rendererData != null)
        {
            FullScreenPassRendererFeature feature = null;
            foreach (var f in rendererData.rendererFeatures)
            {
                if (f is FullScreenPassRendererFeature fsp && f.name == "SpeedLines_FullScreenPass")
                {
                    feature = fsp;
                    break;
                }
            }

            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = "SpeedLines_FullScreenPass";
                AssetDatabase.AddObjectToAsset(feature, rendererData);

                SerializedObject rSO = new SerializedObject(rendererData);
                SerializedProperty listProp = rSO.FindProperty("m_RendererFeatures");
                int idx = listProp.arraySize;
                listProp.InsertArrayElementAtIndex(idx);
                listProp.GetArrayElementAtIndex(idx).objectReferenceValue = feature;
                rSO.ApplyModifiedPropertiesWithoutUndo();

                // Update internal feature map if present
                var validateMethod = typeof(ScriptableRendererData).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                validateMethod?.Invoke(rendererData, null);
            }

            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            feature.fetchColorBuffer = true;
            feature.passMaterial = speedLinesMat;
            feature.passIndex = 0;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(rendererData);
            sb.AppendLine($"PC_Renderer FullScreenPassRendererFeature configured: {feature.name}, active={feature.isActive}");
        }
    }

    private static void ConfigureVolumeProfile(StringBuilder sb)
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile == null) throw new Exception($"VolumeProfile not found at {VolumeProfilePath}");

        Tonemapping tm = GetOrAddOverride<Tonemapping>(profile);
        tm.active = true;
        tm.mode.Override(TonemappingMode.ACES);

        Bloom bloom = GetOrAddOverride<Bloom>(profile);
        bloom.active = true;
        bloom.intensity.Override(1.5f);
        bloom.threshold.Override(1.0f);
        bloom.scatter.Override(0.65f);
        bloom.tint.Override(new Color(1.0f, 0.95f, 0.86f, 1f));
        bloom.highQualityFiltering.Override(true);

        Vignette vig = GetOrAddOverride<Vignette>(profile);
        vig.active = true;
        vig.color.Override(new Color(0.11f, 0.14f, 0.27f, 1f));
        vig.intensity.Override(0.18f);
        vig.smoothness.Override(0.42f);

        ColorAdjustments ca = GetOrAddOverride<ColorAdjustments>(profile);
        ca.active = true;
        ca.saturation.Override(14f);
        ca.contrast.Override(6f);

        SplitToning st = GetOrAddOverride<SplitToning>(profile);
        st.active = true;
        st.shadows.Override(new Color(0.44f, 0.50f, 0.74f, 1f));
        st.highlights.Override(new Color(1.0f, 0.90f, 0.70f, 1f));
        st.balance.Override(0f);

        if (profile.TryGet(out MotionBlur mb))
        {
            mb.active = false;
        }

        EditorUtility.SetDirty(profile);
        sb.AppendLine("SampleSceneProfile updated: ACES Tonemap, Bloom(1.5 / 1.0), Light Indigo Vignette(0.18), Golden SplitToning, Saturation(+14)");
    }

    private static T GetOrAddOverride<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (!profile.TryGet(out T comp))
        {
            comp = profile.Add<T>(true);
        }
        return comp;
    }

    private static Material CreateOrUpdateMat(string assetPath, string shaderPath)
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
        if (shader == null) throw new Exception($"Shader not found at {shaderPath}");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else
        {
            mat.shader = shader;
        }
        return mat;
    }

    private static Material CreateOrUpdateParticleMat(string assetPath, Color baseColor)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else
        {
            mat.shader = shader;
        }
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static ParticleSystem ConfigureWaterSprayParticles(GameObject go, Material mat, bool isWake)
    {
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = isWake ? 1.15f : 0.65f;
        main.startSpeed = isWake ? 3.5f : 9.5f;
        main.startSize = isWake ? new ParticleSystem.MinMaxCurve(0.8f, 1.8f) : new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
        main.startColor = isWake ? new Color(0.88f, 0.98f, 1.0f, 0.55f) : new Color(1.0f, 1.0f, 1.0f, 0.80f);
        main.maxParticles = 180;

        var emission = ps.emission;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = isWake ? 32f : 42f;
        shape.radius = isWake ? 1.2f : 0.6f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));

        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 0.96f, 1f), 1f) },
            new[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) });
        colOverLife.color = g;

        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;
        return ps;
    }

    private static ParticleSystem ConfigureRingBurstParticles(GameObject go, Material mat)
    {
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.8f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(10f, 26f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.95f, 1f, 1f), new Color(1.0f, 0.88f, 0.40f, 1f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 64;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 42) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Donut;
        shape.radius = 7.5f;
        shape.donutRadius = 0.6f;

        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.95f, 0.7f), 0f), new GradientColorKey(new Color(0.3f, 0.92f, 1f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        colOverLife.color = g;

        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;
        return ps;
    }

    private static Mesh CreateOrUpdateSphereMesh(string path, float radius, int lonSegments, int latSegments)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();
        mesh.Clear();
        mesh.name = Path.GetFileNameWithoutExtension(path);

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        for (int lat = 0; lat <= latSegments; lat++)
        {
            float v = (float)lat / latSegments;
            float theta = v * Mathf.PI;
            float sinT = Mathf.Sin(theta);
            float cosT = Mathf.Cos(theta);

            for (int lon = 0; lon <= lonSegments; lon++)
            {
                float u = (float)lon / lonSegments;
                float phi = u * Mathf.PI * 2f;
                Vector3 n = new Vector3(sinT * Mathf.Cos(phi), cosT, sinT * Mathf.Sin(phi));
                verts.Add(n * radius);
                norms.Add(n);
                uvs.Add(new Vector2(u, 1f - v));
            }
        }

        int stride = lonSegments + 1;
        for (int lat = 0; lat < latSegments; lat++)
        {
            for (int lon = 0; lon < lonSegments; lon++)
            {
                int a = lat * stride + lon;
                int b = a + stride;
                int c = a + 1;
                int d = b + 1;

                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(c); tris.Add(d); tris.Add(b);
            }
        }

        mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();

        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static Mesh CreateOrUpdateTorusMesh(string path, float majorR, float minorR, int majorSeg, int minorSeg)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();
        mesh.Clear();
        mesh.name = Path.GetFileNameWithoutExtension(path);

        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        for (int i = 0; i <= majorSeg; i++)
        {
            float u = (float)i / majorSeg;
            float phi = u * Mathf.PI * 2f;
            Vector3 center = new Vector3(Mathf.Cos(phi) * majorR, Mathf.Sin(phi) * majorR, 0f);
            Vector3 radial = new Vector3(Mathf.Cos(phi), Mathf.Sin(phi), 0f);

            for (int j = 0; j <= minorSeg; j++)
            {
                float v = (float)j / minorSeg;
                float theta = v * Mathf.PI * 2f;
                Vector3 normal = radial * Mathf.Cos(theta) + Vector3.forward * Mathf.Sin(theta);
                verts.Add(center + normal * minorR);
                norms.Add(normal.normalized);
                uvs.Add(new Vector2(u * 4f, v));
            }
        }

        int stride = minorSeg + 1;
        for (int i = 0; i < majorSeg; i++)
        {
            for (int j = 0; j < minorSeg; j++)
            {
                int a = i * stride + j;
                int b = (i + 1) * stride + j;
                int c = a + 1;
                int d = b + 1;

                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(c); tris.Add(b); tris.Add(d);
            }
        }

        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();

        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static Mesh CreateOrUpdateCoastalShoalMesh(string path, float innerR, float outerR, float topY, float bottomY, int segs)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool isNew = mesh == null;
        if (isNew) mesh = new Mesh();
        mesh.Clear();
        mesh.name = Path.GetFileNameWithoutExtension(path);

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        // Gently sloped sandy seabed skirt from +1.5m beach lip down to -18m underwater
        int rings = 5;
        for (int r = 0; r <= rings; r++)
        {
            float t = (float)r / rings;
            float rad = Mathf.Lerp(innerR * 0.85f, outerR, t);
            float y = Mathf.Lerp(topY, bottomY, Mathf.Pow(t, 1.35f));

            for (int i = 0; i <= segs; i++)
            {
                float u = (float)i / segs;
                float ang = u * Mathf.PI * 2f;
                float wobble = 1f + 0.08f * Mathf.Sin(ang * 5f) + 0.05f * Mathf.Cos(ang * 3f);
                verts.Add(new Vector3(Mathf.Cos(ang) * rad * wobble, y, Mathf.Sin(ang) * rad * wobble));
                uvs.Add(new Vector2(u, t));
            }
        }

        int stride = segs + 1;
        for (int r = 0; r < rings; r++)
        {
            for (int i = 0; i < segs; i++)
            {
                int a = r * stride + i;
                int b = a + stride;
                int c = a + 1;
                int d = b + 1;

                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(c); tris.Add(d); tris.Add(b);
            }
        }

        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        if (isNew) AssetDatabase.CreateAsset(mesh, path);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static void EnsureFolder(string assetPath)
    {
        string[] parts = assetPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
