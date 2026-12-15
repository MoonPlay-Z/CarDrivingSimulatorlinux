using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// HUD del vertical slice: velocidad, FPS, ayuda de teclas y panel de combate
    /// (vida, maná, armas, escudos, hechizos, muros, cooldowns y estadísticas).
    /// </summary>
    public class SliceHud : MonoBehaviour
    {
        ArcadeCarController car;
        FollowCamera followCamera;
        float fpsAccum;
        int fpsFrames;
        float fps;
        float nextSample;
        GUIStyle big, small, combatLabel, combatBold, combatSmall, combatBig;
        Texture2D white;
        Texture2D panel;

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

        void EnsureStyles()
        {
            if (big != null) return;
            white = new Texture2D(1, 1);
            white.SetPixel(0, 0, Color.white);
            white.Apply();
            white.hideFlags = HideFlags.HideAndDontSave;
            panel = new Texture2D(1, 1);
            panel.SetPixel(0, 0, new Color(0.02f, 0.03f, 0.04f, 0.72f));
            panel.Apply();
            panel.hideFlags = HideFlags.HideAndDontSave;

            big = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold };
            small = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            combatLabel = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            combatBold = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold };
            combatSmall = new GUIStyle(GUI.skin.label) { fontSize = 13 };
            combatBig = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            big.normal.textColor = Color.white;
            small.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            combatLabel.normal.textColor = new Color(0.92f, 0.94f, 0.97f);
            combatBold.normal.textColor = Color.white;
            combatSmall.normal.textColor = new Color(0.72f, 0.76f, 0.82f);
            combatBig.normal.textColor = new Color(1f, 0.35f, 0.25f);
        }

        void Bar(Rect r, float value, Color color, Color back)
        {
            GUI.color = back;
            GUI.DrawTexture(r, white);
            float w = Mathf.Clamp01(value) * r.width;
            if (w > 0f)
            {
                GUI.color = color;
                GUI.DrawTexture(new Rect(r.x, r.y, w, r.height), white);
            }
            GUI.color = Color.white;
        }

        void OnGUI()
        {
            EnsureStyles();

            var rig = CombatRig.Active;
            if (rig != null && rig.damageTakenFlash > 0.01f)
            {
                GUI.color = new Color(1f, 0.1f, 0.05f, Mathf.Clamp01(rig.damageTakenFlash) * 0.28f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
                GUI.color = Color.white;
            }

            float kmh = car != null ? car.SpeedKmh : 0f;
            GUI.Label(new Rect(30, Screen.height - 110, 320, 60), Mathf.RoundToInt(kmh) + " km/h", big);
            GUI.Label(new Rect(30, Screen.height - 62, 560, 30), "FPS " + Mathf.RoundToInt(fps) +
                      "   fps fijo " + Mathf.RoundToInt(1f / Time.fixedDeltaTime), small);
            GUI.Label(new Rect(30, 14, Screen.width - 60, 24),
                      "WASD/flechas conducir · Espacio freno · Shift mano · Retroceso reset · C clic der cámara · P piloto · Esc menú",
                      small);
            GUI.Label(new Rect(30, 36, Screen.width - 60, 24),
                      "Clic izq/J disparar · R recargar · Tab/rueda cambiar arma · 1-5 escudo + Q activar · F hechizo (Z/X) · G muro (H variante)",
                      small);
            if (followCamera != null)
                GUI.Label(new Rect(Screen.width - 230, Screen.height - 62, 200, 30),
                          "Cámara: " + followCamera.ModeLabel, small);

            if (rig == null) return;
            DrawCombat(rig);
        }

        void DrawRotatedLine(Vector2 center, float length, float thickness, float angleDeg, Color color)
        {
            Matrix4x4 old = GUI.matrix;
            GUIUtility.RotateAroundPivot(angleDeg, center);
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x - length * 0.5f, center.y - thickness * 0.5f, length, thickness), white);
            GUI.matrix = old;
            GUI.color = Color.white;
        }

        void DrawCombat(CombatRig rig)
        {
            bool dead = rig.health != null && rig.health.IsDead;
            bool mouseAim = rig.MouseAimActive;
            float reticleX = mouseAim ? Input.mousePosition.x : Screen.width * 0.5f;
            float reticleY = mouseAim ? Screen.height - Input.mousePosition.y : Screen.height * 0.5f;
            Vector2 reticle = new Vector2(reticleX, reticleY);

            // Mirilla (en el cursor con apuntado por ratón, o centro en pruebas).
            if (!dead)
            {
                bool onTarget = rig.AimedEnemy != null;
                var wc0 = rig.weapons;
                float bloom = wc0 != null ? wc0.SpreadBloom : 0f;
                float gap = 7f + bloom * 4f - (rig.adsActive ? 2f : 0f);
                Color cross = onTarget ? new Color(1f, 0.3f, 0.25f, 0.95f)
                    : (rig.adsActive ? new Color(0.5f, 0.95f, 1f, 0.95f) : new Color(1f, 1f, 1f, 0.82f));
                GUI.color = cross;
                float len = 10f;
                // Punto central.
                GUI.DrawTexture(new Rect(reticle.x - 1.5f, reticle.y - 1.5f, 3f, 3f), white);
                GUI.DrawTexture(new Rect(reticle.x - gap - len, reticle.y - 1f, len, 2f), white);
                GUI.DrawTexture(new Rect(reticle.x + gap, reticle.y - 1f, len, 2f), white);
                GUI.DrawTexture(new Rect(reticle.x - 1f, reticle.y - gap - len, 2f, len), white);
                GUI.DrawTexture(new Rect(reticle.x - 1f, reticle.y + gap, 2f, len), white);
                if (rig.adsActive)
                {
                    // Esquinas de ADS.
                    float cg = gap + 14f;
                    float cl = 6f;
                    Color cc = new Color(0.55f, 0.95f, 1f, 0.85f);
                    GUI.color = cc;
                    GUI.DrawTexture(new Rect(reticle.x - cg - cl, reticle.y - cg, cl, 1.5f), white);
                    GUI.DrawTexture(new Rect(reticle.x - cg, reticle.y - cg, 1.5f, cl), white);
                    GUI.DrawTexture(new Rect(reticle.x + cg, reticle.y - cg, cl, 1.5f), white);
                    GUI.DrawTexture(new Rect(reticle.x + cg, reticle.y - cg, 1.5f, cl), white);
                    GUI.DrawTexture(new Rect(reticle.x - cg - cl, reticle.y + cg, cl, 1.5f), white);
                    GUI.DrawTexture(new Rect(reticle.x - cg, reticle.y + cg - cl, 1.5f, cl), white);
                    GUI.DrawTexture(new Rect(reticle.x + cg, reticle.y + cg, cl, 1.5f), white);
                    GUI.DrawTexture(new Rect(reticle.x + cg, reticle.y + cg - cl, 1.5f, cl), white);
                }
                GUI.color = Color.white;

                // Indicador de recarga/carga alrededor de la mirilla.
                if (wc0 != null && wc0.Reloading)
                {
                    float p01 = wc0.Reload01;
                    Color rc = new Color(1f, 0.7f, 0.2f, 0.9f);
                    DrawRotatedLine(reticle + new Vector2(0f, -16f), 12f, 3f, 0f, new Color(0f, 0f, 0f, 0.5f));
                    GUI.color = rc;
                    GUI.DrawTexture(new Rect(reticle.x - 14f, reticle.y - 17f, 28f * p01, 3f), white);
                    GUI.color = Color.white;
                }
                else if (wc0 != null && wc0.Charge01 > 0.001f)
                {
                    float p01 = wc0.Charge01;
                    GUI.color = new Color(0.35f, 0.9f, 1f, 0.95f);
                    GUI.DrawTexture(new Rect(reticle.x - 14f, reticle.y - 17f, 28f * p01, 3f), white);
                    GUI.color = Color.white;
                }

                // Marcador de impacto / baja.
                float hitAge = Time.time - CombatStats.LastPlayerHitTime;
                float killAge = Time.time - CombatStats.LastPlayerKillTime;
                if (hitAge >= 0f && hitAge < 0.24f)
                {
                    bool kill = killAge >= 0f && killAge < 0.24f && CombatStats.LastKillName.Length > 0;
                    float t = hitAge / 0.24f;
                    float size = kill ? 12f + t * 4f : 8f + t * 5f;
                    Color hc = kill ? new Color(1f, 0.25f, 0.2f, 1f - t * 0.5f) : new Color(1f, 1f, 1f, 1f - t);
                    DrawRotatedLine(reticle + new Vector2(-5f, -5f), size, 2.2f, -45f, hc);
                    DrawRotatedLine(reticle + new Vector2(5f, -5f), size, 2.2f, 45f, hc);
                    DrawRotatedLine(reticle + new Vector2(-5f, 5f), size, 2.2f, 45f, hc);
                    DrawRotatedLine(reticle + new Vector2(5f, 5f), size, 2.2f, -45f, hc);
                }

                // Barra de vida del objetivo apuntado.
                if (onTarget)
                {
                    var target = rig.AimedEnemy;
                    float tw = 190f;
                    float tx = Mathf.Clamp(reticle.x - tw * 0.5f, 10f, Screen.width - tw - 10f);
                    float ty = Mathf.Clamp(reticle.y + 34f, 50f, Screen.height - 70f);
                    GUI.color = new Color(0.02f, 0.03f, 0.04f, 0.72f);
                    GUI.DrawTexture(new Rect(tx - 6f, ty - 22f, tw + 12f, 44f), panel);
                    GUI.color = Color.white;
                    string tl = target.displayName + "  " + Mathf.CeilToInt(target.health) + "/" +
                                Mathf.RoundToInt(target.maxHealth);
                    GUI.Label(new Rect(tx, ty - 22f, tw, 18f), tl, combatSmall);
                    Bar(new Rect(tx, ty - 3f, tw, 10f), target.Health01,
                        target.Health01 > 0.5f ? new Color(0.95f, 0.3f, 0.25f) : new Color(1f, 0.6f, 0.15f),
                        new Color(0.18f, 0.04f, 0.04f, 0.95f));
                    // Estado de sinergia elemental.
                    string status = "";
                    if (target.burnTime > 0f) status += "QUEMANDO ";
                    if (target.chillTime > 0f) status += "CONGELADO ";
                    if (status.Length > 0)
                    {
                        GUI.color = target.burnTime > 0f ? CombatMaterials.ColFire : CombatMaterials.ColFrost;
                        GUI.Label(new Rect(tx, ty + 8f, tw, 16f), status, combatSmall);
                        GUI.color = Color.white;
                    }
                }
            }

            // Panel inferior izquierdo.
            float pw = 570f;
            float ph = 200f;
            float px = 26f;
            float py = Screen.height - ph - 128f;
            if (py < 70f) py = 70f;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(px, py, pw, ph), panel);

            float lx = px + 14f;
            float ly = py + 10f;
            float bw = pw - 28f;

            // Vida.
            float hp = rig.health != null ? rig.health.Health01 : 0f;
            bool shielded = rig.shields != null && rig.shields.IsActive;
            Color hpCol = hp > 0.5f ? new Color(0.25f, 0.85f, 0.4f) : (hp > 0.25f ? new Color(0.95f, 0.75f, 0.15f) : new Color(0.95f, 0.25f, 0.2f));
            GUI.Label(new Rect(lx, ly - 2f, 200, 22), "VIDA " + Mathf.CeilToInt(rig.health.health) + "/" +
                      Mathf.RoundToInt(rig.health.maxHealth), combatSmall);
            if (shielded)
                GUI.Label(new Rect(lx + 250, ly - 2f, bw - 250, 22),
                          "ESCUDO " + Mathf.RoundToInt(rig.shields.Capacity01 * 100f) + "%  " +
                          rig.shields.ActiveRemaining.ToString("F1") + "s", combatSmall);
            Bar(new Rect(lx, ly + 18f, bw, 14f), hp, hpCol, new Color(0.16f, 0.04f, 0.04f, 0.95f));
            if (shielded && rig.shields.Capacity01 > 0f)
                Bar(new Rect(lx, ly + 33f, bw, 4f), rig.shields.Capacity01, new Color(0.25f, 0.75f, 1f), new Color(0f, 0f, 0f, 0.6f));

            // Maná.
            float mp = rig.mana != null ? rig.mana.Mana01 : 0f;
            GUI.Label(new Rect(lx, ly + 42f, 200, 20), "MANÁ " + Mathf.RoundToInt(rig.mana.mana) + "/" +
                      Mathf.RoundToInt(rig.mana.maxMana), combatSmall);
            Bar(new Rect(lx, ly + 60f, bw, 9f), mp, new Color(0.45f, 0.4f, 1f), new Color(0.05f, 0.05f, 0.15f, 0.95f));

            // Armas.
            var wc = rig.weapons;
            var def = wc.ActiveDef;
            string weaponText;
            if (def == null) weaponText = "Arma: —";
            else if (def.magic)
                weaponText = "MAGIA: " + def.displayName + "  (maná " + Mathf.RoundToInt(def.manaCost) + ")";
            else
                weaponText = "ARMA: " + def.displayName + "  " + wc.ActiveAmmo + "/" + def.magazine;
            if (wc.Reloading)
                weaponText += "  · RECARGANDO " + Mathf.RoundToInt(wc.Reload01 * 100f) + "%";
            else if (def != null && def.chargeTime > 0.01f && wc.Charge01 > 0.001f)
                weaponText += "  · CARGA " + Mathf.RoundToInt(wc.Charge01 * 100f) + "%";
            if (rig.adsActive) weaponText += "  · ADS";
            GUI.Label(new Rect(lx, ly + 78f, bw, 24), weaponText, combatBold);

            string alt = "2: " + (wc.OtherDef != null ? wc.OtherDef.displayName : "—");
            if (wc.Reloading && def != null)
                Bar(new Rect(lx, ly + 100f, bw, 4f), wc.Reload01, new Color(1f, 0.65f, 0.2f), new Color(0.15f, 0.1f, 0.02f, 0.9f));
            else if (def != null && def.chargeTime > 0.01f && wc.Charge01 > 0.001f)
                Bar(new Rect(lx, ly + 100f, bw, 4f), wc.Charge01, new Color(0.35f, 0.85f, 1f), new Color(0.02f, 0.1f, 0.15f, 0.9f));

            // Escudo / hechizo / muro.
            var sh = rig.shields;
            string shCd = sh.CooldownRemaining(sh.selectedIndex) > 0.05f
                ? "  (recarga " + sh.CooldownRemaining(sh.selectedIndex).ToString("F1") + "s)" : "  LISTO";
            GUI.Label(new Rect(lx, ly + 108f, bw, 20),
                      "ESCUDO [" + (sh.selectedIndex + 1) + "]: " + sh.CurrentDef.displayName + shCd, combatSmall);

            var sp = rig.spells;
            float spCd = sp.CooldownRemaining(sp.selectedIndex);
            string spState = spCd > 0.05f ? "  (recarga " + spCd.ToString("F1") + "s)"
                : (rig.mana != null && rig.mana.mana < sp.CurrentDef.manaCost ? "  SIN MANÁ" : "  LISTO");
            GUI.Label(new Rect(lx, ly + 128f, bw, 20),
                      "HECHIZO [F] " + (sp.selectedIndex + 1) + "/" + SpellCatalog.All.Count + ": " +
                      sp.CurrentDef.displayName + spState, combatSmall);

            var ea = rig.earth;
            string eaState = ea.CooldownRemaining > 0.05f ? "  (recarga " + ea.CooldownRemaining.ToString("F1") + "s)" : "  LISTO";
            GUI.Label(new Rect(lx, ly + 148f, bw, 20),
                      "MURO [G] " + (ea.selectedVariant + 1) + "/" + EarthWallCatalog.All.Count + ": " +
                      ea.CurrentDef.displayName + eaState + "  (" + ea.ActiveCount + "/3)", combatSmall);

            GUI.Label(new Rect(lx, ly + 168f, bw, 20),
                      "Rueda: " + alt + "   Bajas: " + CombatStats.Kills +
                      "   Intercepciones: " + CombatStats.Interceptions +
                      "   Rivales: " + (TrafficManager.Active != null
                          ? TrafficManager.Active.AliveRivals : 0), combatSmall);

            // Tira de hechizos con enfriamiento y coste de maná.
            float sx = Screen.width - 336f;
            float sy = Screen.height - 128f - 200f;
            if (sy < 70f) sy = 70f;
            float sw = 310f;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(sx, sy, sw, 196f), panel);
            GUI.Label(new Rect(sx + 12f, sy + 6f, sw - 24f, 20f), "HECHIZOS  [Z/X] seleccionar · [F] lanzar", combatSmall);
            for (int i = 0; i < SpellCatalog.All.Count && i < 6; i++)
            {
                var sdef = SpellCatalog.All[i];
                float cd01 = sp.Cooldown01(i);
                bool sel = i == sp.selectedIndex;
                bool afford = rig.mana != null && rig.mana.mana >= sdef.manaCost;
                float rowY = sy + 28f + i * 26f;
                if (sel)
                {
                    GUI.color = new Color(0.25f, 0.45f, 0.9f, 0.35f);
                    GUI.DrawTexture(new Rect(sx + 6f, rowY - 2f, sw - 12f, 23f), white);
                    GUI.color = Color.white;
                }
                Color tc = cd01 > 0.01f ? new Color(0.65f, 0.68f, 0.75f)
                    : (afford ? Color.white : new Color(0.85f, 0.45f, 0.45f));
                combatSmall.normal.textColor = tc;
                GUI.Label(new Rect(sx + 12f, rowY - 2f, sw - 24f, 19f),
                          (sel ? "▶ " : "  ") + (i + 1) + ". " + sdef.displayName +
                          "  (" + Mathf.RoundToInt(sdef.manaCost) + " maná)", combatSmall);
                combatSmall.normal.textColor = new Color(0.72f, 0.76f, 0.82f);
                if (cd01 > 0.001f)
                {
                    Bar(new Rect(sx + 12f, rowY + 19f, sw - 24f, 3f), 1f - cd01,
                        new Color(0.55f, 0.65f, 1f), new Color(0.08f, 0.09f, 0.14f, 0.9f));
                }
            }

            // Estadísticas arriba a la derecha.
            GUI.Label(new Rect(Screen.width - 360, 82, 330, 24),
                      "PROYECTILES " + CombatStats.ProjectilesFired +
                      "  ·  EXPLOSIONES " + CombatStats.Explosions, combatSmall);

            // Aviso de baja reciente.
            float kAge = Time.time - CombatStats.LastPlayerKillTime;
            if (kAge >= 0f && kAge < 1.8f && !string.IsNullOrEmpty(CombatStats.LastKillName))
            {
                float a = Mathf.Clamp01(1f - kAge / 1.8f);
                combatBig.normal.textColor = new Color(1f, 0.85f, 0.3f, a);
                GUI.Label(new Rect(0f, 96f, Screen.width, 34f), "BAJA: " + CombatStats.LastKillName, combatBig);
                combatBig.normal.textColor = new Color(1f, 0.35f, 0.25f);
            }

            if (dead)
            {
                GUI.color = new Color(0f, 0f, 0f, 0.55f);
                GUI.DrawTexture(new Rect(0, Screen.height * 0.5f - 60f, Screen.width, 120f), white);
                GUI.color = Color.white;
                GUI.Label(new Rect(0, Screen.height * 0.5f - 34f, Screen.width, 50f),
                          "VEHÍCULO DESTRUIDO · REAPARECIENDO...", combatBig);
            }
        }
    }
}
