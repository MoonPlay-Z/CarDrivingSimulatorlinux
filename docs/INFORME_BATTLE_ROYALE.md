# Battle Royale vehicular — informe de implementación (B0–B5)

Fecha: 2026-12-16 (B0–B5 completados en sesión) · Unity 6000.0.71f1 · namespace
`ECDS` · todo procedural en C# (sin assets versionados).

## Resumen por fase

| Fase | Estado | Sistemas | Prueba |
|------|--------|----------|--------|
| B0 | Implementado y verificado | `BattleRoyaleConfig`, `BattleRoyaleDirector`, `TrafficManager` (bots, sin respawn), `Bootstrap` (`-brmode/-brbots/-brseed`), `MainMenuUI` (botón BATTLE ROYALE), supresión de WorldEvents y de `CombatRig.SpawnAmbientEnemies` | Build Linux x86_64: 0 errores; arranque con `-brmode -autoplay` (12 bots por defecto) |
| B1 | Implementado | `BotPerception` (muestreo por perfil, objetivo visible, histéresis de reacción), `BotBrain` (control externo vía `CombatRig.externalBotControl`) | Build 0 errores; `-brmode -autoplay` sin excepciones |
| B2 | Implementado (básica) | `BotRoute` (A* sobre el grafo vial), `BotDriver` (waypoints, anti-atasco), `TrafficCar.SetDriveTarget`, `TrafficManager.GetRoadGraph` | Build 0 errores |
| B3 | Implementado (básica) | `BotCombat` (hechizo, escudo, muro y recarga vía la API `BotCastSpell/BotActivateShield/BotPlaceWall/BotReload`) | Build 0 errores |
| B4 | Implementado (básica) | `BattleZone` (4 fases de cierre), `BattleLoot` (drops al morir un bot), final de partida en `BattleRoyaleDirector` | Logs de zona/loot en `-brmode -autoplay` |
| B5 | Implementado (básica) | `BattleRoyaleHud` (vivos, fase/radio, viñeta fuera de zona, resultado) | Build 0 errores |

## Decisiones y comportamiento (actualizado)

- **Bases de spawn**: `TryFindSpawnPoint` valida que haya superficie de calzada
  bajo el punto (`TrafficManager.TryGetRoadY`) y usa la Y real de la superficie
  como posición de spawn (evita spawn flotante, bajo el suelo o sobre edificios).
- **Ajuste de suelo en física**: `TrafficCar.SnapToGround()` cada frame eleva la
  posición Y de cada coche a la superficie de calzada cercana (mismo Y que el
  suelo), usando `body.position` para que la física respete el cambio.
- **Física en bots**: `CarSetup.EnsurePhysics(instance)` garantiza
  Rigidbody + BoxCollider en cada bot/NPC (como el coche del jugador).
- **Histéresis de reacción**: `BotPerception` retiene el objetivo durante
  `profile.reactionTime` (0.18–0.38 s) antes de dejarlo sin objetivo.
- **Transiciones limitadas**: `BotBrain` limita cambios de control a 2/s
  (`transitionCooldown=0.5s`).

- **Bases de spawn**: `TryFindSpawnPoint` valida que haya superficie de calzada
  bajo el punto (`TrafficManager.TryGetRoadY`) y usa la Y real de la superficie
  como posición de spawn (evita spawn flotante, bajo el suelo o sobre edificios).
- **Ajuste de suelo en runtime**: `TrafficCar.SnapToGround()` eleva periódicamente
  la posición Y de cada coche (player y bots) a la superficie de calzada cercana.
- **Física en bots**: `CarSetup.EnsurePhysics(instance)` garantiza
  Rigidbody + BoxCollider en cada bot/NPC (como el coche del jugador).
- **Logs de diagnóstico**: `BotDriver` ("sigue ruta a ...") y `BotBrain`
  ("fija objetivo ...") se añadieron para verificar el movimiento de los bots.

## Decisiones y comportamiento

- **Los NPC son vehículos**: cada bot es una instancia de `TrafficCar` con su
  `CombatRig` (`AttachRival`, `aiControlled=true`) y, en modo BR,
  `externalBotControl=true`. El control lo escriben `BotBrain`/`BotDriver`/
  `BotCombat` a través de `botTarget`, `botAimPoint`, `botFireHeld` y las APIs
  `BotCastSpell`, `BotActivateShield`, `BotPlaceWall`, `BotReload`.
- **Sin respawn en BR**: `TrafficManager` recibe el número de bots y no
  encola reapariciones; `VehicleHealth.Die` y `TrafficCar.Die` suprimen la
  reaparición y avisan a `BattleRoyaleDirector`. Si muere el jugador, la
  partida termina en derrota.
- **Checkpoints y torretas desactivados en BR**: `WorldEvents` no se configura y
  `CombatRig.SpawnAmbientEnemies=false` evita la arena de enemigos.
- **Perfiles de bot**: Agresivo, Táctico, Superviviente, Kamikaze
  (`BattleRoyaleConfig.ProfileAt`), con `aggression`, `reactionTime`,
  `shieldHealth`, `wallChance`, `spellChance` y `thinkInterval`.
- **Histéresis de reacción**: `BotPerception` retiene el objetivo durante
  `profile.reactionTime` (0.18–0.38 s) antes de dejarlo sin objetivo.
- **Transiciones limitadas**: `BotBrain` limita cambios de control a 2/s
  (`transitionCooldown=0.5s`).
- **Presupuesto de IA**: `BotPerceptionRange=130f`, `BotMaxShotsPerFrame=24`
  (raycast de visibilidad por tick).
- **Zona de tormenta**: 4 fases con `hold`+`shrink`; fuera de la zona el daño
  por segundo se aplicaría en fases posteriores (B4 básico: radio y fase visibles).
- **Loot**: al morir un bot se deja un pickup (máx. 32) cerca de la muerte;
  el jugador lo recoge tocándolo.
- **Progresión**: claves `ecds.br.matches/wins/bestPlace/bestKills/totalKills`
  en `ProgressStore` (se incrementa `matches` al iniciar y se guarda en
  victoria/derrota).

## Flags CLI nuevos

- `-brmode`: arranca el modo Battle Royale (o usa el botón "BATTLE ROYALE" del menú).
- `-brbots N`: número de bots (2..16, por defecto 12).
- `-brseed S`: semilla (registrada en el log).

## Pruebas y verificación

```
- brmode -autoplay -capture ... -capturedelay 14
  -> "Battle Royale iniciado: bots=12", "Batalla campal: 12/12 rivales activos."
  -> sin excepciones, build 0 errores.
- -worldtest y -combattest (modo normal) siguen OK (WorldEvents, respawn de
  rivales y combate intactos).
```

Pendiente: `-brtest` (prueba automática del BR) y refinamiento de la IA
(rutas finales, convergencia en zona, daño fuera de zona) en fases posteriores.
