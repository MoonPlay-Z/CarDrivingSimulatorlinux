using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace ECDS
{
    /// <summary>
    /// Configura el Post-Processing Stack v2 (paquete com.unity.postprocessing)
    /// con Bloom, Color Grading (ACES/neutral) y Vignette, ligeros para la
    /// UHD 630.
    /// </summary>
    public static class PostProcessingSetup
    {
        public static void Init()
        {
            GameObject go = new GameObject("PostProcessingVolume");
            PostProcessVolume volume = go.AddComponent<PostProcessVolume>();
            volume.isGlobal = true;
            PostProcessProfile profile = ScriptableObject.CreateInstance<PostProcessProfile>();
            volume.sharedProfile = profile;

            // Bloom: brillo suave en el hielo, aura de escudo y báculo.
            var bloom = profile.AddSettings<Bloom>();
            bloom.enabled.Override(true);
            bloom.intensity.Override(0.35f);
            bloom.threshold.Override(1.1f);
            bloom.diffusion.Override(5f);

            // Color Grading: contraste leve +12, temperatura/saturación suaves.
            var colorGrading = profile.AddSettings<ColorGrading>();
            colorGrading.enabled.Override(true);
            colorGrading.contrast.Override(1.12f);
            colorGrading.temperature.Override(0.05f);
            colorGrading.saturation.Override(1.05f);

            // Vignette muy sutil.
            var vignette = profile.AddSettings<Vignette>();
            vignette.enabled.Override(true);
            vignette.intensity.Override(0.18f);

            Debug.Log("[ECDS] PostProcessingSetup: volumen global creado (Bloom, Color Grading, Vignette)");

            // La cámara necesita un PostProcessLayer para que los volúmenes
            // globales se apliquen al frame.
            Camera cam = Camera.main;
            if (cam != null)
            {
                bool hasLayer = false;
                foreach (var l in cam.GetComponents<PostProcessLayer>()) { hasLayer = true; break; }
                if (!hasLayer) cam.gameObject.AddComponent<PostProcessLayer>();
            }
        }
    }
}
