using UnityEngine;

namespace ECDS
{
    /// <summary>HUD provisional del vertical slice: velocidad, FPS y ayuda de teclas.</summary>
    public class SliceHud : MonoBehaviour
    {
        ArcadeCarController car;
        FollowCamera followCamera;
        float fpsAccum;
        int fpsFrames;
        float fps;
        float nextSample;
        GUIStyle big, small;

        void Update()
        {
            if (car == null) car = Object.FindFirstObjectByType<ArcadeCarController>();
            if (followCamera == null) followCamera = Object.FindFirstObjectByType<FollowCamera>();
            fpsAccum += Time.unscaledDeltaTime;
            fpsFrames++;
            if (Time.unscaledTime >= nextSample)
            {
                fps = fpsFrames / Mathf.Max(0.0001f, fpsAccum);
                fpsAccum = 0f;
                fpsFrames = 0;
                nextSample = Time.unscaledTime + 0.5f;
            }
        }

        void OnGUI()
        {
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold };
                small = new GUIStyle(GUI.skin.label) { fontSize = 15 };
                big.normal.textColor = Color.white;
                small.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            }

            float kmh = car != null ? car.SpeedKmh : 0f;
            GUI.Label(new Rect(30, Screen.height - 110, 320, 60), Mathf.RoundToInt(kmh) + " km/h", big);
            GUI.Label(new Rect(30, Screen.height - 62, 500, 30), "FPS " + Mathf.RoundToInt(fps) +
                      "   fps fijo " + Mathf.RoundToInt(1f / Time.fixedDeltaTime), small);
            GUI.Label(new Rect(30, 20, Screen.width - 60, 30),
                      "W/S o stick: acelerar/reversa · A/D: girar · Espacio: freno · Shift: mano · C/LB: cámara · P: piloto · R: reset",
                      small);
            if (followCamera != null)
                GUI.Label(new Rect(Screen.width - 230, Screen.height - 62, 200, 30),
                          "Cámara: " + followCamera.ModeLabel, small);
        }
    }
}
