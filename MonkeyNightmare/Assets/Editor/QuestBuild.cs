using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Hands.OpenXR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace Mines
{
    // The project carries serialized XR assets so Build and Run has the same loader as this export.
    public static class QuestBuild
    {
        const BuildTarget Target = BuildTarget.Android;
        const BuildTargetGroup Group = BuildTargetGroup.Android;
        const string Scene = "Assets/Scenes/Mines.unity";
        const string Apk = "Builds/MonkeyNightmare.apk";
        const string Pending = "Mines.QuestBuild.Pending";

        // Unity reloads scripts after switching platforms. Continue only a requested export.
        [InitializeOnLoadMethod]
        static void AfterPlatformChange()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            SessionState.EraseBool(Pending);
            if (EditorUserBuildSettings.activeBuildTarget == Target)
                EditorApplication.delayCall += Build;
        }

        [MenuItem("Mines/Build Quest APK")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new BuildFailedException("Exit Play mode before building the APK.");
            if (!BuildPipeline.IsBuildTargetSupported(Group, Target))
                throw new BuildFailedException("Add Android Build Support, SDK & NDK Tools and OpenJDK in Unity Hub.");
            if (EditorUserBuildSettings.activeBuildTarget != Target)
            {
                if (Application.isBatchMode)
                    throw new BuildFailedException("Pass -buildTarget Android when starting Unity.");
                SessionState.SetBool(Pending, true);
                if (!EditorUserBuildSettings.SwitchActiveBuildTargetAsync(Group, Target))
                {
                    SessionState.EraseBool(Pending);
                    throw new BuildFailedException("Could not switch to Android in Build Settings.");
                }
                return;
            }

            Configure();
            Directory.CreateDirectory(Path.GetDirectoryName(Apk));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = Apk,
                target = Target,
                targetGroup = Group,
                options = BuildOptions.CompressWithLz4HC
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"Quest export {report.summary.result}. See Editor.log for build errors.");

            CheckApk();
            Debug.Log($"Quest APK built and checked at {Path.GetFullPath(Apk)}");
        }

        [MenuItem("Mines/Apply Quest settings")]
        public static void Configure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorUserBuildSettings.activeBuildTarget != Target)
                throw new BuildFailedException("Exit Play mode and switch to Android in Build Settings first.");
#if !ENABLE_INPUT_SYSTEM
            throw new BuildFailedException("Select Input System Package (New) under Active Input Handling and restart Unity.");
#else
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene) == null)
                throw new BuildFailedException("Missing " + Scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            EditorUserBuildSettings.development = false;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Minimal);
            PlayerSettings.SetMobileMTRendering(NamedBuildTarget.Android, true);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.Android.buildApkPerCpuArchitecture = false;
            PlayerSettings.Android.useAPKExpansionFiles = false;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(Target, false);
            PlayerSettings.SetGraphicsAPIs(Target, new[] { GraphicsDeviceType.Vulkan });
            ApplyIcons();
            ApplyOpenXR();
            KeepRuntimeShaders();
            AssetDatabase.SaveAssets();
#endif
        }

        static void ApplyIcons()
        {
            var flat = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Helmet.png");
            var background = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Cave.png");
            var foreground = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Lamp.png");
            if (!flat || !foreground || !background)
                throw new BuildFailedException("An application icon is missing from Assets/Art.");
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var slot in icons)
                {
                    if (slot.maxLayerCount == 1) slot.SetTexture(flat);
                    else slot.SetTextures(foreground, background);
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
        }

        static T Enable<T>(OpenXRSettings settings) where T : OpenXRFeature
        {
            var f = settings.GetFeature<T>();
            if (!f) throw new BuildFailedException("Missing Android OpenXR feature " + typeof(T).Name);
            f.enabled = true;
            EditorUtility.SetDirty(f);
            return f;
        }

        static void ApplyOpenXR()
        {
            var targets = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(
                "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
            var loader = AssetDatabase.LoadAssetAtPath<OpenXRLoader>("Assets/XR/Loaders/OpenXR Loader.asset");
            if (!targets || !loader)
                throw new BuildFailedException("Restore the XR Plug-in Management assets in Assets/XR.");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, targets, true);
            if (!targets.HasManagerSettingsForBuildTarget(Group))
                targets.CreateDefaultManagerSettingsForBuildTarget(Group);
            var general = targets.SettingsForBuildTarget(Group);
            general.InitManagerOnStart = true;
            if (!general.Manager.TrySetLoaders(new List<XRLoader> { loader }))
                throw new BuildFailedException("Could not enable the OpenXR loader for Android.");
            EditorUtility.SetDirty(targets);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(general.Manager);

            FeatureHelpers.RefreshFeatures(Group);
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(Group);
            if (!settings) throw new BuildFailedException("No Android OpenXR settings found.");
            settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            settings.latencyOptimization = OpenXRSettings.LatencyOptimization.PrioritizeInputPolling;
            settings.depthSubmissionMode = OpenXRSettings.DepthSubmissionMode.None;
            Enable<OculusTouchControllerProfile>(settings);
            Enable<MetaQuestTouchPlusControllerProfile>(settings);
            Enable<HandTracking>(settings);
            var quest = Enable<MetaQuestFeature>(settings);
            quest.ForceRemoveInternetPermission = true;

            // Device switches are serialized fields on the pinned 1.17.1 Meta Quest feature.
            var devices = new SerializedObject(quest);
            var list = devices.FindProperty("targetDevices");
            var supported = new HashSet<string> { "quest2", "eureka", "quest3s" };
            for (int i = 0; i < list.arraySize; ++i)
            {
                var item = list.GetArrayElementAtIndex(i);
                var code = item.FindPropertyRelative("manifestName").stringValue;
                item.FindPropertyRelative("enabled").boolValue = supported.Remove(code);
            }
            if (supported.Count != 0)
                throw new BuildFailedException("Unknown Quest targets: " + string.Join(", ", supported));
            devices.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
        }

        static void KeepRuntimeShaders()
        {
            // The playable world appears at runtime, so scene usage cannot drive variant stripping.
            var graphics = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            var included = graphics.FindProperty("m_AlwaysIncludedShaders");
            foreach (var guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Resources" }))
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                if (!shader || ShaderUtil.ShaderHasError(shader))
                    throw new BuildFailedException("Check shader import for " + AssetDatabase.GUIDToAssetPath(guid));
                bool present = false;
                for (int i = 0; i < included.arraySize; ++i)
                    if (included.GetArrayElementAtIndex(i).objectReferenceValue == shader) present = true;
                if (present) continue;
                int end = included.arraySize;
                included.InsertArrayElementAtIndex(end);
                included.GetArrayElementAtIndex(end).objectReferenceValue = shader;
            }
            graphics.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Mines/Check built APK")]
        public static void CheckApk()
        {
            // Android's compiled XML contains either UTF-8 or UTF-16LE string pools.
            // This sanity check supplements apksigner and the device smoke test in BUILD.md.
            using (var file = File.OpenRead(Apk))
            using (var apk = new ZipArchive(file, ZipArchiveMode.Read))
            {
                foreach (string path in new[] { "AndroidManifest.xml", "classes.dex",
                    "lib/arm64-v8a/libunity.so", "lib/arm64-v8a/libil2cpp.so",
                    "lib/arm64-v8a/libUnityOpenXR.so" })
                {
                    if ((apk.GetEntry(path)?.Length ?? 0) == 0)
                        throw new BuildFailedException("Missing APK payload " + path);
                }
                if (apk.Entries.Any(e => e.FullName.StartsWith("lib/") && e.FullName.EndsWith(".so") &&
                                        !e.FullName.StartsWith("lib/arm64-v8a/")))
                    throw new BuildFailedException("Unexpected non-ARM64 native payload in APK.");

                using (var data = new MemoryStream())
                using (var manifest = apk.GetEntry("AndroidManifest.xml").Open())
                {
                    manifest.CopyTo(data);
                    var bytes = data.ToArray();
                    string pool = Encoding.UTF8.GetString(bytes) + Encoding.Unicode.GetString(bytes);
                    foreach (string value in new[] { "com.oculus.intent.category.VR", "com.oculus.supportedDevices",
                        "android.hardware.vr.headtracking", "quest2", "eureka", "quest3s",
                        "com.oculus.permission.HAND_TRACKING", "oculus.software.handtracking" })
                    {
                        if (!pool.Contains(value))
                            throw new BuildFailedException("Missing Quest manifest entry " + value);
                    }
                }
            }
            Debug.Log("APK contains ARM64 Unity, IL2CPP, OpenXR, VR intent, Quest targets and optional hand tracking.");
        }
    }
}
