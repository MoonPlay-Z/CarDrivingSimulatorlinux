using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Vapor de hielo (partículas suaves) en la base de los muros de hielo.
    /// Patrón similar a la lluvia: ParticleSystem con shader de partículas
    /// Alpha Blended / Standard Unlit.
    /// </summary>
    public static class IceSteam
    {
        public static void Ensure(GameObject root)
        {
            if (root == null) return;
            if (root.transform.Find("IceSteam") != null) return;
            GameObject go = new GameObject("IceSteam");
            go.transform.SetParent(root.transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = 0.9f;
            main.startSpeed = 0.2f;
            main.startSize = 0.35f;
            main.startColor = new Color(0.85f, 0.92f, 1f, 0.35f);
            var emission = ps.emission;
            emission.rateOverTime = 6f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.5f;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = new ParticleSystem.MinMaxCurve(0.5f);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            var particleShader = Shader.Find("Particles/Standard Unlit");
            if (particleShader == null) particleShader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (particleShader == null)
            {
                Debug.LogWarning("[ECDS] IceSteam: shader de partículas no disponible.");
                return;
            }
            renderer.material = new Material(particleShader) { name = "ECDS IceSteam" };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
        }
    }
}
