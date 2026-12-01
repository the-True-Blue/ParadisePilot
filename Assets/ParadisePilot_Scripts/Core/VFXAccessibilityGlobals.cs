using UnityEngine;

namespace ParadisePilot.Core
{
    /// <summary>
    /// Maintains global shader and gameplay accessibility properties for Paradise Pilot.
    /// Every flash, camera shake, speed line, FOV kick, and bloom burst multiplies by VFXIntensity (0-1).
    /// Also exposes the global _Restoration shader float (0-1) for world restoration transitions.
    /// </summary>
    public static class VFXAccessibilityGlobals
    {
        public const string VFXIntensityPrefKey = "ParadisePilot_VFXIntensity";
        public static readonly int VFXIntensityShaderID = Shader.PropertyToID("_VFXIntensity");
        public static readonly int RestorationShaderID = Shader.PropertyToID("_Restoration");

        private static float vfxIntensity = 1f;
        private static float restoration = 1f;

        /// <summary>
        /// Global accessibility intensity multiplier (0 = reduced motion/VFX, 1 = full).
        /// </summary>
        public static float VFXIntensity
        {
            get => vfxIntensity;
            set
            {
                vfxIntensity = Mathf.Clamp01(value);
                Shader.SetGlobalFloat(VFXIntensityShaderID, vfxIntensity);
            }
        }

        /// <summary>
        /// Global world restoration progress (0 = muted/dormant, 1 = fully restored vibrant colors).
        /// </summary>
        public static float Restoration
        {
            get => restoration;
            set
            {
                restoration = Mathf.Clamp01(value);
                Shader.SetGlobalFloat(RestorationShaderID, restoration);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitializeRuntime()
        {
            float saved = PlayerPrefs.GetFloat(VFXIntensityPrefKey, 1f);
            VFXIntensity = saved;
            // Default to vibrant restored look until an Episode Manager overrides to 0
            Restoration = 1f;
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void InitializeEditor()
        {
            Shader.SetGlobalFloat(VFXIntensityShaderID, 1f);
            Shader.SetGlobalFloat(RestorationShaderID, 1f);
        }
#endif
    }
}
