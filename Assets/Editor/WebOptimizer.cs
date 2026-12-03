using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace MarsOutpost.Editor
{
    /// <summary>
    /// Applies recommended WebGL release optimization settings for Unity 2022.3 LTS
    /// (smaller download size, faster startup, and smooth browser 60fps performance).
    /// </summary>
    public static class WebOptimizer
    {
        [MenuItem("Tools/Apply Web Release Settings")]
        public static void ApplyWebReleaseSettings()
        {
            NamedBuildTarget webgl = NamedBuildTarget.WebGL;

            // Compression & Browser Compatibility (decompressionFallback ensures Playgama / HTTP hosts load cleanly)
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;

            // Code & Binary Size Stripping
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(webgl, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(webgl, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetApiCompatibilityLevel(webgl, ApiCompatibilityLevel.NET_Standard);

            // Runtime Overhead & Memory
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            PlayerSettings.WebGL.memorySize = 256;

            // Let Browser requestAnimationFrame drive smooth frame pacing
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            AssetDatabase.SaveAssets();

            Debug.Log(
                $"[WebOptimizer] Saved WebGL release settings for Unity {Application.unityVersion}:\n" +
                $"• compressionFormat={PlayerSettings.WebGL.compressionFormat}\n" +
                $"• decompressionFallback={PlayerSettings.WebGL.decompressionFallback}\n" +
                $"• dataCaching={PlayerSettings.WebGL.dataCaching}\n" +
                $"• stripEngineCode={PlayerSettings.stripEngineCode}\n" +
                $"• managedStrippingLevel={PlayerSettings.GetManagedStrippingLevel(webgl)}\n" +
                $"• il2CppCodeGeneration={PlayerSettings.GetIl2CppCodeGeneration(webgl)}\n" +
                $"• apiCompatibilityLevel={PlayerSettings.GetApiCompatibilityLevel(webgl)}\n" +
                $"• exceptionSupport={PlayerSettings.WebGL.exceptionSupport}\n" +
                $"• debugSymbolMode={PlayerSettings.WebGL.debugSymbolMode}\n" +
                $"• memorySize={PlayerSettings.WebGL.memorySize} MB\n" +
                $"• vSyncCount={QualitySettings.vSyncCount}, targetFrameRate={Application.targetFrameRate}"
            );
        }
    }
}
