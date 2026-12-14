using System.Collections.Generic;
using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Menú principal del remake: Jugar, Garaje (selección de coche),
    /// Pintura (personalización) y Ajustes. Usa los datos originales del
    /// garaje (remotefile_garage.json) y los prefabs de los AssetBundles.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        enum MenuScreen { Main, Garage, Paint, Settings }

        MenuScreen screen = MenuScreen.Main;
        Bootstrap boot;
        List<CarInfo> cars = new List<CarInfo>();
        int totalCarCount;
        int selectedIdx = -1;
        Vector2 garageScroll;
        int paintIdx;

        static readonly Color[] Palette =
        {
            new Color(0.05f, 0.05f, 0.06f), // Negro
            new Color(0.92f, 0.92f, 0.92f), // Blanco
            new Color(0.75f, 0.08f, 0.07f), // Rojo
            new Color(0.10f, 0.30f, 0.80f), // Azul
            new Color(0.10f, 0.55f, 0.20f), // Verde
            new Color(0.95f, 0.75f, 0.10f), // Amarillo
            new Color(0.95f, 0.40f, 0.05f), // Naranja
            new Color(0.45f, 0.47f, 0.50f), // Gris
            new Color(0.40f, 0.12f, 0.60f), // Morado
            new Color(0.05f, 0.65f, 0.70f), // Cian
            new Color(0.55f, 0.35f, 0.15f), // Marrón
            new Color(0.90f, 0.30f, 0.55f)  // Rosa
        };
        static readonly string[] PaletteNames =
        {
            "Negro", "Blanco", "Rojo", "Azul", "Verde", "Amarillo",
            "Naranja", "Gris", "Morado", "Cian", "Marrón", "Rosa"
        };

        GUIStyle titleStyle, subStyle, buttonBig, buttonStyle, rowStyle, rowSelStyle, labelStyle, labelSmall;
        Texture2D bgTex, panelTex, btnTex, btnHotTex, rowTex, rowSelTex, accentTex, darkTex;

        // ------------------------------------------------------------------
        void Start()
        {
            boot = Object.FindObjectOfType<Bootstrap>();
            if (boot == null) { enabled = false; return; }

            var allCars = CarGarage.Load(boot.AllAssetNames());
            totalCarCount = allCars.Count;
            var playableCars = allCars.FindAll(c => !string.IsNullOrEmpty(c.prefabName));
            cars = playableCars.Count > 0 ? playableCars : allCars;
            paintIdx = PlayerPrefs.GetInt("ecds.paint", 1);
            if (!PlayerPrefs.HasKey("ecds.paint")) ApplyPaint(paintIdx);

            string savedId = PlayerPrefs.GetString("ecds.carId", "");
            for (int i = 0; i < cars.Count; i++)
            {
                if (cars[i].id == savedId) { selectedIdx = i; break; }
            }
            if (savedId.Length == 0)
            {
                // Coche por defecto del slice: car_043.
                for (int i = 0; i < cars.Count; i++)
                    if (cars[i].id == "car_043") { selectedIdx = i; break; }
            }
            if (selectedIdx < 0 || string.IsNullOrEmpty(cars[selectedIdx].prefabName))
                selectedIdx = FirstPlayable();

            ApplySelection();
            Debug.Log("[ECDS] Menú: " + playableCars.Count + " de " + totalCarCount +
                      " coches tienen prefab en los bundles");

            // Pantallas directas para pruebas.
            foreach (string a in System.Environment.GetCommandLineArgs())
            {
                if (a == "-garage") screen = MenuScreen.Garage;
                else if (a == "-paint") screen = MenuScreen.Paint;
                else if (a == "-settings") screen = MenuScreen.Settings;
            }
        }

        int FirstPlayable()
        {
            for (int i = 0; i < cars.Count; i++)
                if (!string.IsNullOrEmpty(cars[i].prefabName)) return i;
            return -1;
        }

        void ApplySelection()
        {
            if (boot == null || selectedIdx < 0 || selectedIdx >= cars.Count) return;
            var c = cars[selectedIdx];
            if (string.IsNullOrEmpty(c.prefabName)) return;
            boot.selectedCarId = c.id;
            boot.selectedCarPrefab = c.prefabName;
            PlayerPrefs.SetString("ecds.carId", c.id);
            PlayerPrefs.Save();
        }

        void ApplyPaint(int idx)
        {
            paintIdx = Mathf.Clamp(idx, 0, Palette.Length - 1);
            Color c = Palette[paintIdx];
            PlayerPrefs.SetInt("ecds.paint", paintIdx);
            PlayerPrefs.SetFloat("ecds.paintR", c.r);
            PlayerPrefs.SetFloat("ecds.paintG", c.g);
            PlayerPrefs.SetFloat("ecds.paintB", c.b);
            PlayerPrefs.Save();
        }

        void Update()
        {
            if (boot != null && boot.IsPlaying)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) boot.BackToMenu();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape) && screen != MenuScreen.Main) screen = MenuScreen.Main;
        }

        // ------------------------------------------------------------------
        Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            t.hideFlags = HideFlags.HideAndDontSave;
            return t;
        }

        static GUIStyle MakeStyle(int size, TextAnchor anchor, Color textColor, Texture2D bg)
        {
            var s = new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                alignment = anchor,
                wordWrap = false
            };
            s.normal.textColor = textColor;
            if (bg != null)
            {
                s.normal.background = bg;
                s.hover.background = bg;
                s.active.background = bg;
                s.focused.background = bg;
            }
            return s;
        }

        void EnsureStyles()
        {
            if (titleStyle != null) return;
            float k = Mathf.Max(1f, Screen.height / 900f);
            bgTex = MakeTex(new Color(0.035f, 0.04f, 0.05f, 0.90f));
            panelTex = MakeTex(new Color(0.06f, 0.07f, 0.09f, 1f));
            btnTex = MakeTex(new Color(0.12f, 0.14f, 0.17f, 1f));
            btnHotTex = MakeTex(new Color(0.95f, 0.45f, 0.05f, 1f));
            rowTex = MakeTex(new Color(0.09f, 0.10f, 0.13f, 1f));
            rowSelTex = MakeTex(new Color(0.55f, 0.28f, 0.03f, 1f));
            accentTex = MakeTex(new Color(0.95f, 0.45f, 0.05f, 1f));
            darkTex = MakeTex(new Color(0.02f, 0.02f, 0.03f, 1f));

            int titleSize = Mathf.RoundToInt(46 * k);
            int subSize = Mathf.RoundToInt(17 * k);
            int btnSize = Mathf.RoundToInt(26 * k);
            int rowSize = Mathf.RoundToInt(18 * k);

            titleStyle = MakeStyle(titleSize, TextAnchor.MiddleCenter, Color.white, null);
            subStyle = MakeStyle(subSize, TextAnchor.MiddleCenter, new Color(0.75f, 0.78f, 0.82f), null);
            buttonBig = MakeStyle(btnSize, TextAnchor.MiddleCenter, Color.white, btnHotTex);
            buttonBig.fontStyle = FontStyle.Bold;
            buttonStyle = MakeStyle(Mathf.RoundToInt(20 * k), TextAnchor.MiddleCenter, Color.white, btnTex);
            rowStyle = MakeStyle(rowSize, TextAnchor.MiddleLeft, new Color(0.9f, 0.92f, 0.95f), rowTex);
            rowStyle.padding = new RectOffset(14, 8, 0, 0);
            rowSelStyle = MakeStyle(rowSize, TextAnchor.MiddleLeft, Color.white, rowSelTex);
            rowSelStyle.padding = new RectOffset(14, 8, 0, 0);
            rowSelStyle.fontStyle = FontStyle.Bold;
            labelStyle = MakeStyle(Mathf.RoundToInt(20 * k), TextAnchor.UpperLeft, new Color(0.92f, 0.93f, 0.95f), null);
            labelSmall = MakeStyle(Mathf.RoundToInt(15 * k), TextAnchor.UpperLeft, new Color(0.65f, 0.68f, 0.72f), null);
        }

        void OnGUI()
        {
            if (boot == null) boot = Object.FindObjectOfType<Bootstrap>();
            if (boot == null) return;
            if (boot.IsPlaying) return;

            EnsureStyles();
            float w = Screen.width, h = Screen.height;
            GUI.DrawTexture(new Rect(0, 0, w, h), bgTex);
            GUI.DrawTexture(new Rect(0, 0, w, 5), accentTex);

            switch (screen)
            {
                case MenuScreen.Main: DrawMain(w, h); break;
                case MenuScreen.Garage: DrawGarage(w, h); break;
                case MenuScreen.Paint: DrawPaint(w, h); break;
                case MenuScreen.Settings: DrawSettings(w, h); break;
            }
        }

        // ------------------------------------------------------------------
        void DrawMain(float w, float h)
        {
            float k = Mathf.Max(1f, h / 900f);
            GUI.Label(new Rect(0, h * 0.10f, w, 70 * k), "EXTREME CAR DRIVING SIMULATOR", titleStyle);
            GUI.Label(new Rect(0, h * 0.10f + 62 * k, w, 30 * k),
                "REMAKE NATIVO LINUX x86_64  ·  VERTICAL SLICE", subStyle);

            string carName = selectedIdx >= 0 && selectedIdx < cars.Count ? cars[selectedIdx].name : "—";
            GUI.Label(new Rect(0, h * 0.40f, w, 30 * k), "Coche seleccionado:  " + carName, subStyle);

            float bw = 340 * k, bh = 58 * k;
            float bx = (w - bw) * 0.5f;
            float by = h * 0.47f;

            if (GUI.Button(new Rect(bx, by, bw, bh), "JUGAR", buttonBig))
            {
                ApplySelection();
                ApplyPaint(paintIdx);
                boot.Play();
            }
            if (GUI.Button(new Rect(bx, by + bh + 14 * k, bw, bh), "GARAJE", buttonStyle))
                screen = MenuScreen.Garage;
            if (GUI.Button(new Rect(bx, by + (bh + 14 * k) * 2f, bw, bh), "AJUSTES", buttonStyle))
                screen = MenuScreen.Settings;
            if (GUI.Button(new Rect(bx, by + (bh + 14 * k) * 3f, bw, bh), "SALIR", buttonStyle))
                Application.Quit();

            GUI.Label(new Rect(24, h - 34, w - 48, 24),
                "Los datos del garaje y los coches vienen del APK original · assets sólo para uso personal",
                labelSmall);
        }

        void DrawGarage(float w, float h)
        {
            float k = Mathf.Max(1f, h / 900f);
            GUI.Label(new Rect(30, 24, w - 60, 56 * k), "GARAJE", titleStyle);
            GUI.Label(new Rect(30, 78 * k, w - 60, 24 * k),
                cars.Count + " vehículos disponibles de " + totalCarCount +
                " en los bundles instalados", labelSmall);

            float listX = 30, listY = 110 * k, listW = w * 0.56f, listH = h - listY - 90 * k;
            GUI.DrawTexture(new Rect(listX, listY, listW, listH), panelTex);

            float rowH = 36 * k;
            var view = new Rect(listX + 8, listY + 8, listW - 16, listH - 16);
            garageScroll = GUI.BeginScrollView(view, garageScroll,
                new Rect(0, 0, listW - 36, cars.Count * rowH));

            for (int i = 0; i < cars.Count; i++)
            {
                var c = cars[i];
                bool playable = !string.IsNullOrEmpty(c.prefabName);
                string tag = c.owned ? "PROP" : (playable ? c.price : "SIN ASSET");
                string text = c.name + "   ·   " + tag;
                var style = i == selectedIdx ? rowSelStyle : rowStyle;
                if (GUI.Button(new Rect(4, i * rowH, listW - 52, rowH - 2), text, style))
                {
                    selectedIdx = i;
                    ApplySelection();
                }
            }
            GUI.EndScrollView();

            // Panel de detalle
            float px = listX + listW + 20 * k, py = listY, pw = w - px - 30, ph = listH;
            GUI.DrawTexture(new Rect(px, py, pw, ph), panelTex);

            if (selectedIdx >= 0 && selectedIdx < cars.Count)
            {
                var c = cars[selectedIdx];
                bool playable = !string.IsNullOrEmpty(c.prefabName);
                float lx = px + 22 * k, ly = py + 24 * k, lw = pw - 44 * k;

                GUI.Label(new Rect(lx, ly, lw, 60 * k), c.name, labelStyle);
                GUI.Label(new Rect(lx, ly + 52 * k, lw, 26), "ID: " + c.id, labelSmall);
                GUI.Label(new Rect(lx, ly + 76 * k, lw, 26),
                    c.owned ? "Estado: PROPIO" : "Precio: " + c.price, labelSmall);
                GUI.Label(new Rect(lx, ly + 100 * k, lw, 26),
                    playable ? "Prefab: " + c.prefabName : "Prefab: no incluido en los bundles del APK", labelSmall);

                // Muestra de pintura
                float swY = ly + 140 * k;
                GUI.Label(new Rect(lx, swY, lw, 26), "Pintura: " + PaletteNames[Mathf.Clamp(paintIdx, 0, PaletteNames.Length - 1)], labelSmall);
                var sw = new Rect(lx, swY + 28 * k, 120 * k, 46 * k);
                var prev = GUI.color;
                GUI.color = Palette[Mathf.Clamp(paintIdx, 0, Palette.Length - 1)];
                GUI.DrawTexture(sw, darkTex);
                GUI.color = prev;

                float bY = py + ph - 200 * k;
                if (GUI.Button(new Rect(lx, bY, lw, 46 * k), "PINTAR", buttonStyle))
                    screen = MenuScreen.Paint;
                if (playable && GUI.Button(new Rect(lx, bY + 56 * k, lw, 52 * k), "JUGAR CON ESTE COCHE", buttonBig))
                {
                    ApplySelection();
                    ApplyPaint(paintIdx);
                    boot.Play();
                }
                if (!playable)
                    GUI.Label(new Rect(lx, bY + 56 * k, lw, 52 * k), "No jugable: falta el asset en el APK", labelSmall);
            }

            if (GUI.Button(new Rect(30, h - 66 * k, 200 * k, 44 * k), "VOLVER", buttonStyle))
                screen = MenuScreen.Main;
        }

        void DrawPaint(float w, float h)
        {
            float k = Mathf.Max(1f, h / 900f);
            string carName = selectedIdx >= 0 && selectedIdx < cars.Count ? cars[selectedIdx].name : "";
            GUI.Label(new Rect(30, 24, w - 60, 56 * k), "PINTURA", titleStyle);
            GUI.Label(new Rect(0, 86 * k, w, 30 * k), carName, subStyle);

            int cols = 4;
            float sw = 170 * k, sh = 70 * k, gap = 16 * k;
            float totalW = cols * sw + (cols - 1) * gap;
            float x0 = (w - totalW) * 0.5f;
            float y0 = 150 * k;

            for (int i = 0; i < Palette.Length; i++)
            {
                int col = i % cols, row = i / cols;
                var r = new Rect(x0 + col * (sw + gap), y0 + row * (sh + gap), sw, sh);
                var prev = GUI.color;
                GUI.color = Palette[i];
                GUI.DrawTexture(r, darkTex);
                GUI.color = prev;

                var lbl = MakeStyle(Mathf.RoundToInt(16 * k), TextAnchor.MiddleCenter, Color.white, null);
                if (GUI.Button(r, PaletteNames[i] + (i == paintIdx ? "  ✓" : ""), lbl))
                {
                    ApplyPaint(i);
                }
                if (i == paintIdx)
                {
                    var border = new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6);
                    GUI.DrawTexture(border, accentTex);
                    GUI.DrawTexture(new Rect(r.x, r.y, r.width, r.height), darkTex);
                    var prev2 = GUI.color;
                    GUI.color = Palette[i];
                    GUI.DrawTexture(new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8), darkTex);
                    GUI.color = prev2;
                    GUI.Label(r, PaletteNames[i], lbl);
                }
            }

            if (GUI.Button(new Rect(30, h - 66 * k, 200 * k, 44 * k), "VOLVER", buttonStyle))
                screen = MenuScreen.Garage;
        }

        void DrawSettings(float w, float h)
        {
            float k = Mathf.Max(1f, h / 900f);
            GUI.Label(new Rect(30, 24, w - 60, 56 * k), "AJUSTES", titleStyle);

            float x = 60 * k, y = 140 * k, bw = 520 * k, bh = 48 * k;

            bool shadows = QualitySettings.shadows != ShadowQuality.Disable;
            if (GUI.Button(new Rect(x, y, bw, bh), "Sombras: " + (shadows ? "ON" : "OFF"), buttonStyle))
                QualitySettings.shadows = shadows ? ShadowQuality.Disable : ShadowQuality.HardOnly;
            y += bh + 12 * k;

            bool vsync = QualitySettings.vSyncCount != 0;
            if (GUI.Button(new Rect(x, y, bw, bh), "V-Sync: " + (vsync ? "ON" : "OFF"), buttonStyle))
                QualitySettings.vSyncCount = vsync ? 0 : 1;
            y += bh + 12 * k;

            bool full = Screen.fullScreen;
            if (GUI.Button(new Rect(x, y, bw, bh), "Pantalla completa: " + (full ? "ON" : "OFF"), buttonStyle))
                Screen.fullScreen = !full;
            y += bh + 12 * k;

            if (GUI.Button(new Rect(x, y, bw, bh), "Calidad: " + QualitySettings.names[QualitySettings.GetQualityLevel()], buttonStyle))
            {
                int next = (QualitySettings.GetQualityLevel() + 1) % QualitySettings.names.Length;
                QualitySettings.SetQualityLevel(next, true);
            }

            if (GUI.Button(new Rect(30, h - 66 * k, 200 * k, 44 * k), "VOLVER", buttonStyle))
                screen = MenuScreen.Main;
        }
    }
}
