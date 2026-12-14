using UnityEngine;

namespace ECDS
{
    public class WeatherController : MonoBehaviour
    {
        struct Weather
        {
            public string name;
            public Color horizon, zenith, sun, ambient, fog;
            public float sunIntensity, fogEnd, cloudiness, wetness, rainRate;
        }

        static readonly Weather[] Presets =
        {
            new Weather
            {
                name = "Despejado",
                horizon = new Color(0.70f, 0.79f, 0.88f),
                zenith = new Color(0.26f, 0.47f, 0.78f),
                sun = new Color(1f, 0.96f, 0.84f),
                ambient = new Color(0.36f, 0.40f, 0.46f),
                fog = new Color(0.62f, 0.71f, 0.82f),
                sunIntensity = 0.92f, fogEnd = 900f, cloudiness = 0.08f
            },
            new Weather
            {
                name = "Nublado",
                horizon = new Color(0.57f, 0.64f, 0.70f),
                zenith = new Color(0.35f, 0.43f, 0.53f),
                sun = new Color(0.72f, 0.76f, 0.82f),
                ambient = new Color(0.38f, 0.40f, 0.43f),
                fog = new Color(0.57f, 0.64f, 0.70f),
                sunIntensity = 0.58f, fogEnd = 650f, cloudiness = 0.74f
            },
            new Weather
            {
                name = "Lluvia",
                horizon = new Color(0.43f, 0.50f, 0.57f),
                zenith = new Color(0.23f, 0.31f, 0.41f),
                sun = new Color(0.55f, 0.60f, 0.66f),
                ambient = new Color(0.31f, 0.35f, 0.40f),
                fog = new Color(0.48f, 0.55f, 0.61f),
                sunIntensity = 0.40f, fogEnd = 430f,
                cloudiness = 0.96f, wetness = 1f, rainRate = 260f
            }
        };

        const string WeatherPreference = "ecds.weather";
        const float TransitionSpeed = 0.32f;

        Material sky;
        Light sun;
        ParticleSystem rain;
        int selected;
        float cloudOffset;
        GUIStyle style;

        void Start()
        {
            sky = RenderSettings.skybox;
            sun = RenderSettings.sun;
            selected = Mathf.Clamp(PlayerPrefs.GetInt(WeatherPreference, 0), 0, Presets.Length - 1);
            CreateRain();
            ApplyWeather();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F6))
            {
                selected = (selected + 1) % Presets.Length;
                PlayerPrefs.SetInt(WeatherPreference, selected);
                PlayerPrefs.Save();
            }

            var target = Presets[selected];
            float t = 1f - Mathf.Exp(-Time.deltaTime / TransitionSpeed);
            if (sky != null)
            {
                sky.SetColor("_Horizon", Color.Lerp(sky.GetColor("_Horizon"), target.horizon, t));
                sky.SetColor("_Zenith", Color.Lerp(sky.GetColor("_Zenith"), target.zenith, t));
                sky.SetColor("_SunColor", Color.Lerp(sky.GetColor("_SunColor"), target.sun, t));
                sky.SetFloat("_Cloudiness", Mathf.Lerp(sky.GetFloat("_Cloudiness"), target.cloudiness, t));
                cloudOffset += Time.deltaTime * (selected == 2 ? 0.012f : 0.003f);
                sky.SetFloat("_CloudOffset", cloudOffset);
            }

            RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, target.ambient, t);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, target.fog, t);
            RenderSettings.fogStartDistance = Mathf.Lerp(RenderSettings.fogStartDistance, 260f, t);
            RenderSettings.fogEndDistance = Mathf.Lerp(RenderSettings.fogEndDistance, target.fogEnd, t);
            if (sun != null)
            {
                sun.color = Color.Lerp(sun.color, target.sun, t);
                sun.intensity = Mathf.Lerp(sun.intensity, target.sunIntensity, t);
            }

            Shader.SetGlobalFloat("_ECDSWeather",
                Mathf.Lerp(Shader.GetGlobalFloat("_ECDSWeather"), target.wetness, t));
            if (rain != null)
            {
                var emission = rain.emission;
                emission.rateOverTime = Mathf.Lerp(emission.rateOverTime.constant, target.rainRate, t);
            }
        }

        void ApplyWeather()
        {
            var target = Presets[selected];
            if (sky != null)
            {
                sky.SetColor("_Horizon", target.horizon);
                sky.SetColor("_Zenith", target.zenith);
                sky.SetColor("_SunColor", target.sun);
                sky.SetFloat("_Cloudiness", target.cloudiness);
            }
            RenderSettings.ambientLight = target.ambient;
            RenderSettings.fogColor = target.fog;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 260f;
            RenderSettings.fogEndDistance = target.fogEnd;
            if (sun != null)
            {
                sun.color = target.sun;
                sun.intensity = target.sunIntensity;
            }
            Shader.SetGlobalFloat("_ECDSWeather", target.wetness);
            if (rain != null)
            {
                var emission = rain.emission;
                emission.rateOverTime = target.rainRate;
            }
        }

        void CreateRain()
        {
            var camera = Camera.main;
            if (camera == null)
            {
                Debug.LogWarning("[ECDS] Clima: no se pudo crear lluvia porque falta la cámara principal.");
                return;
            }

            var go = new GameObject("ECDS_Rain");
            go.transform.SetParent(camera.transform, false);
            go.transform.localPosition = new Vector3(0f, 9f, 0f);
            rain = go.AddComponent<ParticleSystem>();
            var main = rain.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.2f;
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.startSizeX = 0.025f;
            main.startSizeY = 0.8f;
            main.startSizeZ = 0.025f;
            main.startColor = new Color(0.72f, 0.82f, 0.92f, 0.35f);

            var emission = rain.emission;
            emission.rateOverTime = 0f;
            var shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(38f, 0.1f, 38f);
            var velocity = rain.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = new ParticleSystem.MinMaxCurve(-22f);

            var renderer = rain.GetComponent<ParticleSystemRenderer>();
            var particleShader = Shader.Find("Particles/Standard Unlit");
            if (particleShader == null) particleShader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (particleShader == null)
            {
                Debug.LogWarning("[ECDS] Clima: shader de partículas no disponible; lluvia visual desactivada.");
                go.SetActive(false);
                return;
            }
            renderer.material = new Material(particleShader) { name = "ECDS Rain" };
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            rain.Play();
        }

        void OnGUI()
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 15,
                    alignment = TextAnchor.MiddleRight
                };
                style.normal.textColor = Color.white;
            }
            GUI.Label(new Rect(Screen.width - 270f, 46f, 250f, 28f),
                "Clima: " + Presets[selected].name + "  [F6]", style);
        }
    }
}
