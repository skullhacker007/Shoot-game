# First-time setup (new computer)
```bash
git clone https://github.com/skullhacker007/Shoot-game.git
cd Shoot-game
git lfs install
git lfs pull
```
# Future updates (existing project)
```bash
git pull
git lfs pull
```

---

# Shoot — End-to-End Project Map & Update Checklist

> **Purpose:** Complete, verified repository inventory of `d:\Game\Shoot` plus a repeatable **every-update verification checklist** so nothing breaks or gets missed across Unity updates.

---

## 1. Project Overview & Tech Stack

| Property | Value | Source |
| :--- | :--- | :--- |
| **Product / Company** | `Shoot` / `DefaultCompany` (`0.1.0`) | `ProjectSettings/ProjectSettings.asset` |
| **Unity Version** | `6000.3.30f1 (2fdaaa454674)` | `ProjectSettings/ProjectVersion.txt` |
| **Render Pipeline** | URP `17.3.0` (`PC_RPAsset.asset`) | `ProjectSettings/GraphicsSettings.asset`, `Assets/Settings/` |
| **Input Handling** | Both / New Input System (`activeInputHandler: 2`, package `1.20.1`) | `ProjectSettings/ProjectSettings.asset`, `Packages/manifest.json` |
| **Build Scenes** | `Assets/_Project/Scenes/LoaderScene.unity` (`0`), `Assets/_Project/Scenes/SampleScene.unity` (`1`), `Assets/Flooded_Grounds/Scenes/Scene_A.unity` (`2`) | `ProjectSettings/EditorBuildSettings.asset`, `LoaderSceneSetup.cs` |
| **Custom Layers** | `6: Player`, `7: Zombie`, `8: Pickup`, `9: Vehicle`, `10: Environment` (`tags: []`) | `ProjectSettings/TagManager.asset`, `GameConstants.cs` |
| **Version Control** | Git + Git LFS (`.git/`, `.gitattributes`, `.gitignore`) & Unity Version Control / Plastic SCM (`.plastic/`, `ignore.conf`) | Project root |
| **Solution / IDE** | `Shoot.slnx`, VS Code (`vstuc` attach config) | `Shoot.slnx`, `.vscode/` |

### Installed Packages (`Packages/manifest.json`)
- **Rendering & UI:** `com.unity.render-pipelines.universal` (`17.3.0`), `com.unity.ugui` (`2.0.0`, includes TextMeshPro), `com.unity.timeline` (`1.8.13`)
- **Gameplay & Input:** `com.unity.inputsystem` (`1.20.1`), `com.unity.ai.navigation` (`2.0.17`), `com.unity.visualscripting` (`1.9.13`)
- **AI & Pipeline:** `com.unity.ai.assistant` (`2.23.0-pre.1`), `com.unity.ai.inference` (`2.6.1`), `com.unity.pipeline` (`1.1.0`)
- **Tooling & Testing:** `com.unity.collab-proxy` (`2.14.0`), `com.unity.test-framework` (`1.6.0`), `com.unity.ide.visualstudio` (`2.0.26`), `com.unity.ide.rider` (`3.1.0`), `com.unity.multiplayer.center` (`1.0.1`)

---

## 2. End-to-End Folder & File Inventory

### 2.1 Project Root (`d:\Game\Shoot`)
- `Assets/` — All game, third-party, and settings assets (see Section 2.2)
- `Packages/` — `manifest.json` & `packages-lock.json`
- `ProjectSettings/` — Unity configuration (`EditorBuildSettings.asset`, `GraphicsSettings.asset`, `ProjectSettings.asset`, `TagManager.asset`, `QualitySettings.asset`, `ProjectVersion.txt`, `URPProjectSettings.asset`, `Packages/com.unity.ai.assistant/Settings.json`, etc.)
- `UserSettings/` — Local editor preferences, window layouts (`Layouts/default-6000.dwlt`), `EditorUserSettings.asset`, `Search.index`, `Search.settings`, and `AI.*` folders
- `Library/` — Local Unity import/compilation cache (ignored by `.gitignore` & `ignore.conf`)
- `Logs/` — Unity import worker, shader compiler, package update, and trace logs (ignored)
- `Temp/` — Temporary Unity editor/build files (ignored)
- `.git/`, `.gitattributes`, `.gitignore` — Git & Git LFS repository metadata and ignore rules
- `.plastic/` — Plastic SCM workspace metadata (`plastic.selector`, `plastic.changes`, `plastic.wktree`, `plastic.workspace`)
- `.vscode/` — `settings.json` (excludes generated/cache folders, sets `dotnet.defaultSolution: "Shoot.slnx"`), `launch.json`, `extensions.json`
- `_to_delete/` — Contains only an empty `_to_delete/Scenes/` directory (legacy Banana Man / `TutorialInfo` files have been removed; safe to delete the folder)
- `Shoot.slnx`, `Assembly-CSharp.csproj`, `Assembly-CSharp-Editor.csproj`, `Shoot.Runtime.csproj`, `Shoot.Editor.csproj`, `Conquerror.Interaction.csproj`, `Conquerror.Interaction.Editor.csproj`, `Conquerror.Interaction.InputSystem.csproj`, `Conquerror.Interaction.UI.csproj` — Generated IDE project/solution files (ignored by VCS)
- `CLAUDE.md` — Repo guidance notes for AI coding assistants
- `ignore.conf`, `README.md`

### 2.2 `Assets/` Breakdown

#### `Assets/_Project/` (Game Workspace)
Top-level folders: `Animations/`, `Characters/`, `Resources/`, `Scenes/`, `Scripts/`, `Shaders/` (no empty folders remain).

- **`Scripts/`** — Compiled via **`Shoot.Runtime.asmdef`** (gameplay) and **`Editor/Shoot.Editor.asmdef`** (editor tools). Grouped into `Core/`, `Player/`, `Camera/`, `UI/`, `Combat/`, `World/`, `Pickups/`, `Vehicles/`, `Audio/`, `Multiplayer/`, and `Editor/`:

  - **`Core/`**
    - `GameConstants.cs` — Centralized scene names/paths, `Resources/` paths, default weapon (`AK74`), font/UI paths, and `GameLayers` aligned with `TagManager.asset`.
    - `GameInput.cs` — Centralized runtime `InputActionAsset` (`Player` action map) binding keyboard, mouse, and gamepad actions (`Move`, `Look`, `Scroll`, `Jump`, `Sprint`, `RunModifier`, `Crouch`, `Prone`, `Fire`, `HeavyAttack`, `Reload`, `Zoom`, `SwapWeapon`, `DropWeapon`, `Heal`, `Talk`, `Pause`, `ToggleCursor`, `Confirm`).
    - `GameSettings.cs` — `PlayerPrefs`-persisted user settings for `MouseSensitivity` (`0.04`–`0.50`, default `0.16`) and `MasterVolume` (default `0.85`), with `Changed` event.
    - `GameSessionConfig.cs` — Stores player callsign (`PlayerPrefs`), selected `ZombieGameMode` (`SinglePlayer` and `Multiplayer` enabled), `MultiplayerJoinType` (`CreateRoom`, `JoinRoom`, `Global`), and generated/entered 6-character `RoomCode` across scene loading.
    - `BlobShadow.cs` — Lightweight contact blob shadow quad placed beneath characters and zombies using a single shared procedural texture/material/mesh so actors stay grounded with directional shadows disabled.
    - `Health.cs` — Shared health component: player starts at `100 HP` (no regen, zero = game over). `Heal(amount)` restores health up to max. Zombie HP is configured per archetype in `ZombieCatalog` (`100`–`220 HP`).
    - `CharacterSpawner.cs` — `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]`: skips scenes that already have a `HumanController` or `Conquerror.Interaction.Interactor` (and `Scene_A` / `LoaderScene` standalone). Boots `GameLoader` if gameplay has not started through `LoaderScene`, otherwise sets `targetFrameRate = 60` / `vSyncCount = 1`, disables scene shadows, spawns `Adventure_Male` as `"Man"`, configures `Health` (`100 HP`), adds `PlayerInventory`, builds the HUD via `HudBootstrap`, equips `"AK74"` by default, attaches `ThirdPersonCamera` on `Camera.main`, and delegates pickups to `PickupSpawner` and the world to `WorldBootstrap`.
    - `GameLoader.cs` — Coordinates the 3-page startup menu in `LoaderScene` (`StartupMenuController`) and runs async initialization across frames: `GameSessionConfig`, audio preload (`GameAudio.PreloadAllClipsRoutine`), `ZombieCatalog` enemy & player preloading, weapon prefab preloading + bullet/spark pool prewarm, additive `SampleScene` + `Scene_A` loading (`FloodedGroundsBackground.PrepareEnvironmentCoroutine`), and 2-frame URP shader/PSO warmup (`WarmupShadersCoroutine`). Includes a 120 s stall watchdog (up to 3 retries) that stops once gameplay starts.

  - **`Player/`**
    - `HumanController.cs` — `[DefaultExecutionOrder(15)]`, `[RequireComponent(typeof(Animator), typeof(CharacterController))]`, `applyRootMotion = false` (runs after `SpineProxy`). Full 360° camera-relative movement (`Walk = 1.6`, `Run = 3.8`, `Sprint = 6.2`), Crouch (`C`, `1.15 m` collider), Sleep/Prone (`X`, `0.52 m` collider), surface-only Auto-Swim in deep water (`>= 0.62 m` depth, `1.65 m/s` / Shift `2.45 m/s`), terrain bounds clamping (`2.0 m` margin), water surface recovery, Jump (`Space`, `1.2 m`), and upper-body `Talk` (`T`).
    - `PlayerControls.cs` — Static helper for toggling on-foot controls (`HumanController`, `PlayerWeapons`), `Interactor`, `CharacterController`, and teleporting the character.
    - `PlayerInventory.cs` — Tracks Syringe with Water count (`SyringeCount`, `AddSyringes`, `SyringesChanged`); `F` uses one syringe to heal `10%` of max health.
    - `WeaponConfig.cs` — `WeaponConfigSO` `ScriptableObject` and runtime weapon specification structs/registry (`WeaponCatalog`) backed by `Resources/Config/WeaponCatalog.asset` with deterministic code defaults.
    - `WeaponCatalogSO.cs` — `ScriptableObject` container holding the list of `WeaponConfigSO` entries.
    - `PlayerWeaponIK.cs` — Procedural weapon carry axes, Humanoid hand/elbow IK, and two-bone left-arm IK separated from combat/inventory state.
    - `PlayerWeapons.cs` — `[DefaultExecutionOrder(25)]`, `[RequireComponent(typeof(Interactor))]`. Two-slot equipped + back-holster weapon system with magazine/reserve ammo & reload (`R` / Gamepad West), `Tab` swap, `Q` drop, `Left Mouse` fire/slash, `Right Mouse` bash/heavy cleave, firearm scaling, back-tuck while swimming, and `ShotFired` / `MeleeSwung` events for multiplayer sync. Uses `PlayerWeaponIK` and zero-GC `RaycastNonAlloc` / `OverlapSphereNonAlloc`.

  - **`Camera/`**
    - `ThirdPersonCamera.cs` — 360° cursor-locked mouse look (`Esc` or `Left Alt` unlocks; `Left Click` re-locks), tracks `HumanController.CameraFocusHeight`, scroll zoom (`2.2`–`9 m`), hold `Z` for shoulder ADS zoom (`FOV 34°`, `2.4 m` distance, `0.7 m` shoulder offset, `0.55×` look speed, tighter spread), and `SphereCast` wall collision pull-in.

  - **`Combat/`**
    - `Bullet.cs` — Pooled metallic `Bullet` (`85 m/s`, zero-GC `BulletPool` & `SparkPool`) with swept `Physics.RaycastNonAlloc` collision, ignoring shooter, muzzle/impact sparks, metallic/flesh hit audio (any `ZombieAI` hit uses flesh sound), and shadowless rendering.
    - `ZombieArchetype.cs` — Runtime `ZombieArchetype` specification and `ZombieCatalog` registry for all active enemy types (`ShirtlessZombie`, `ZombieMale`, `ZombieMutant`, `FatZombie`).
    - `ZombieArchetypeSO.cs` — `ScriptableObject` definition for a zombie archetype (`ToRuntime()`).
    - `ZombieCatalogSO.cs` — `ScriptableObject` registry of zombie archetypes loaded from `Resources/Config/ZombieCatalog`.
    - `ZombieSpatialGrid.cs` — Zero-allocation XZ spatial hash grid (`3.5 m` cells) rebuilt once per frame by `ZombieSpawner` for O(1) zombie neighborhood separation queries.
    - `ZombieAI.cs` — Chaser AI using `CharacterController`, Humanoid IK (`42 m` cutoff), `CullUpdateTransforms`, `90 m` patrol culling, deep-water avoidance, flanking separation via `ZombieSpatialGrid`, vocals, red hit flash, and death collapse.
    - `ZombieSpawner.cs` — Pooled endless wave-based zombie spawner (`KillsPerWave = 12`). Animated cap starts at `60` (`+4`/wave, hard max `85`), wave speed multiplier scales up to `1.45×`, `4` spawns/frame, `5.5 m` min spacing, `18–96 m` dry-land-only spawn band (no spawns in water), `120 m` out-of-view culling, `2.5 s` respawn delay, and `WaveChanged` event.

  - **`Pickups/`**
    - `WorldPickup.cs` — Abstract base inheriting `Conquerror.Interaction.Interactable` (trigger `SphereCollider`, `PlaceOnSurface` using renderer bounds, spin & bob).
    - `WeaponPickup.cs` — Displays `[E] Pick up <weaponName>`, matches weapon display scale, carries ammo count, calls `PlayerWeapons.CollectWeaponPickup`.
    - `SyringePickup.cs` — Loads `Resources/Items/Syringe_With_Water`, shows `Pick up Syringe`, adds one syringe on `E`.
    - `PickupSpawner.cs` — Scatters `6` copies × `8` weapons (`48` weapons + `48` syringes) on rings around the origin (`SpawnAll`), exposing `PickupWeaponNames` from `WeaponCatalog`.

  - **`Vehicles/`**
    - `MotorcycleInteractable.cs` — Makes the Last Guns `Bike_B` (`Resources/Vehicles/P_RSG_Bike_B_Clean_URP`, pack script `Gadd420.BicycleVehicle`) rideable (`E` mount/dismount, `WASD` drive, `Space` brake; kinematic when parked).

  - **`World/`**
    - `WorldBootstrap.cs` — Turns off shadows, guarantees a ground plane, and creates `ZombieSpawner` and `FloodedGroundsBackground` when missing.
    - `WorldMaterialUpgrader.cs` — Converts legacy Built-in `Flooded_Grounds` materials to URP equivalents (Lit, `Shoot/GrassTopWindURP`, `Shoot/FloodedWaterURP`) and tracks runtime-created materials for safe cleanup on reload/exit.
    - `FloodedGroundsBackground.cs` — Loads `Assets/Flooded_Grounds/Scenes/Scene_A.unity` additively into `SampleScene.unity`, strips legacy `CharController_Motor`, `PostProcessingBehaviour`, duplicate `Main Camera`/`AudioListener`, duplicate `Directional Light`s, and `_BLOCKERCUBE`/`DisableRenderer` barriers, configures fog/ambient, delegates material upgrades to `WorldMaterialUpgrader`, adds `BoxCollider`s to uncollided walkable wood/floor/bridge/deck meshes, caches `BuildingSpots` & `OpenGroundSpots`, places all pickups (`48` weapons + `48` syringes), tracks `WaterSurfaces` (`WaterLevelY`), sets `IsEnvironmentReady = true`, and exposes `SampleSurfaceBelow`, `TryGetWaterSurfaceAt`, `IsDeepWaterAt` (`0.62 m` threshold), `IsInWater`, `SampleTerrainHeightAt`, and `TrySampleDryZombiePoint`.

  - **`UI/`**
    - `StartupMenuTheme.cs` — Shared dark survival palette tokens, TMP font loaders (`Oswald Bold SDF` / `Roboto-Bold SDF`), 9-sliced panel sprites, gradients, and SDF vector icons.
    - `StartupMenuController.cs` — Runtime-built 3-page startup menu (Page 1: `ZOMBIE HUNTER` poster + `PLAY NOW`; Page 2: Player Name, selectable `Single Player` & `Multiplayer` cards, plus the centered 3-card **Multiplayer Lobby** overlay with **Create Room**, **Join Room**, and **Global**; Page 3: cinematic loading progress screen).
    - `HudBootstrap.cs` — Ensures the interaction prompt, `ShootingCrosshairUI`, and `PlayerHUD` exist and binds the HUD to the character.
    - `HudSpriteFactory.cs` — Procedurally builds SDF/vector HUD icons (`Medical`, `Bullet`, `Zombie`, `PlayerMapArrow`, `BikeStar`, `GroupPeopleIcon` 128 px) and minimap textures (`256×256`).
    - `ShootingCrosshairUI.cs` — Center-screen target dot (white normally, turns red over live zombies via 20 Hz check, pulses on shot).
    - `PlayerHUD.cs` — Runtime-built tactical HUD: top-left card with `HEALTH`, stance badge, `%`, animated health bar, syringe/bullet/zombie-kill icon counters, magazine/reserve ammo & reload readout, wave badge, baked minimap (`224×238` single-player / `224×274` multiplayer unified card, `200×200` viewport) with player arrow, bike locator, and integrated multiplayer group-icon + live player-count footer, keybind hint bar, damage vignette flash, `Pause` menu (`ESC` / `P` / Gamepad Start, `440×364` card with `X` close, `GameSettings` mouse sensitivity & master volume sliders, Restart Match, Main Menu, `AudioListener.pause`), and `GAME OVER` screen (reloads after `3 s`).

  - **`Multiplayer/`**
    - `MultiplayerProtocol.cs` — Zero-dependency binary UDP packet encoder/decoder (magic header validated) for LAN/localhost discovery beacons, join/leave/heartbeat, 20 Hz `PlayerState`, `PlayerShot`, `PlayerMelee`, `PlayerInteract`, and `PlayerAction` events.
    - `MultiplayerManager.cs` — `DontDestroyOnLoad` UDP session manager supporting **Create Room** (unique 6-character code), **Join Room** (room code discovery or direct `IP:PORT`), and **Global** (auto-joins any open public room or auto-hosts one with no restrictions). Relays real-time player state, gunfire, melee, jump/talk actions, and pickup removals across clients.
    - `RemotePlayerAvatar.cs` — Smoothly interpolates remote survivors in the shared world (position, rotation, stance, Animator locomotion, `Attack`/`Jump`/`Talk` triggers, equipped weapon model, gunfire VFX/audio, hit-flash tint, death pose, and floating callsign + health bar nametag).

  - **`Audio/`**
    - `GameAudio.cs` — Procedural 3D `AudioClip` synthesizer (22050 Hz) + recorded variants (`Resources/Audio/gunshot.mp3`, `zombie.mp3`) + 18-source ring pool covering gunshots, bullet impacts, melee swings/hits, weapon swap, zombie vocals, water wash/splashes. `PlayEmptyClick` is a no-op (silent).

  - **`Editor/`** (`Shoot.Editor.asmdef`)
    - `LoaderSceneSetup.cs` — `[InitializeOnLoad]` + `Tools > Setup Loader Build Settings`. Keeps `LoaderScene`, `SampleScene`, and `Scene_A` at indices `0, 1, 2`.
    - `ResourceCopySetup.cs` — `Tools > Setup Pickup and Vehicle Resources`. Copies `Syringe_With_Water.prefab` and `P_RSG_Bike_B_Clean_URP.prefab` into `Assets/_Project/Resources/`.
    - `ConfigAssetSetup.cs` — `Tools > Generate Config Assets` & `Tools > Reset Config Assets to Defaults`. Generates `ScriptableObject` config assets in `Assets/_Project/Resources/Config/`.
    - `EnemySetup.cs` — `Tools > Setup Enemies`. Repairs/generates URP materials & source prefabs for `ZombieMale_AAB`, `ZombieMutant`, and `FatZombie`, and builds `Resources/Enemies/*.prefab` from `ZombieCatalog`.
    - `ManAnimatorSetup.cs` — `[InitializeOnLoad]` + `Tools > Setup Man Animator`. Builds `Animations/Man.controller` & `Zombie.controller`, upgrades `Adventure_Character`/weapon/`Flooded_Grounds/` materials to URP Lit, registers `Scene_A.unity` in build settings, builds `Resources/Characters/Adventure_Male.prefab`, and delegates enemy setup to `EnemySetup`.
    - `SceneABaker.cs` — `Tools > Bake Scene_A Optimization`. Editor-time optimizer for `Scene_A` that disables legacy shadow casters, ensures walkable floor/porch colliders, and disables duplicate directional lights offline.
    - `ProjectVerification.cs` — Automated Editor/CLI verification runner (`RunAll()`) checking scene paths, `TagManager` layers, weapon/zombie catalogs, `ZombieSpatialGrid`, `Health` events, and `GameSettings`.

- **`Shaders/`**
  - `FloodedWaterURP.shader` (`Shoot/FloodedWaterURP`) — Translucent URP water shader with dual scrolling ripple normal maps, surface wave swell, Schlick Fresnel color blending, and sun specular glints.
  - `GrassTopWindURP.shader` (`Shoot/GrassTopWindURP`) — Two-sided alpha-cutout URP foliage shader locking bottom vertices (`uv.y <= 0.32`) and swaying only upper grass tips.

- **`Animations/`**
  - `Man.controller` — Player Animator Controller (Layer 0: `Locomotion` 2D FreeformDirectional BlendTree + Jump/Fall/Land; Layer 1: `UpperBody` Talk/optional Attack; Layer 2: `RightHandGrip`; Layer 3: `LeftHandGrip`).
  - `Zombie.controller` — Zombie Animator Controller (Layer 0: 1D `Speed` BlendTree + airborne transitions).

- **`Resources/`**
  - `Animations/Male/` — `HumanM@Jump01.fbx`, `HumanM@Sprint01_Forward.fbx`.
  - `Audio/` — `gunshot.mp3`, `zombie.mp3`.
  - `Characters/` — `Adventure_Male.prefab` (active player), `Human_BasicMotionsDummy_M.prefab` (fallback/reference).
  - `Characters/Meshes/` — `Man_Arms_Fit.asset`, `Man_Pants_Fit.asset`, `Man_Pullover_Fit.asset`.
  - `Config/` — `WeaponCatalog.asset`, 8 `Weapon_*.asset` (`AK74`, `Axe01`, `Bennelli_M4`, `M1911`, `M4_8`, `Sword01`, `TH_Sword03`, `Uzi`), `ZombieCatalog.asset`, 4 `Zombie_*.asset` (`FatZombie`, `ShirtlessZombie`, `ZombieMale`, `ZombieMutant`).
  - `Enemies/` — Generated by `EnemySetup`: `FatZombie.prefab`, `ShirtlessZombie.prefab`, `ZombieMale.prefab`, `ZombieMutant.prefab`.
  - `Items/` — `Syringe_With_Water.prefab` (copied by `ResourceCopySetup`).
  - `UI/` — `ZombieHunterBackdrop.png`, `ZombieHunterPoster.png`.
  - `Vehicles/` — `P_RSG_Bike_B_Clean_URP.prefab` (copied by `ResourceCopySetup`).
  - `Weapons/` — 8 prefabs: `AK74.prefab`, `Axe01.prefab`, `Bennelli_M4.prefab`, `M1911.prefab`, `M4_8.prefab`, `Sword01.prefab`, `TH_Sword03.prefab`, `Uzi.prefab`.

- **`Scenes/`**
  - `LoaderScene.unity` — Entry scene (`index 0`) hosting `GameLoader` and `StartupMenuController`.
  - `SampleScene.unity` — Gameplay scene (`index 1`) containing `Main Camera`, `Directional Light`, and `Global Volume` (`SampleSceneProfile.asset`).

- **`Characters/`** (Enemy source packs; URP prefabs built into `Resources/Enemies/` by `EnemySetup`)
  - `FatZombie/` — `Anim/`, `Materials/`, `Model/`, `Prefab/`, `Textures/`, `Demo_Scene.unity`, `Readme.pdf`.
  - `ShirtlessZombieFree/` — `Materials/`, `Models/`, `Prefabs/`, `Scene/`, `Scripts/FreeZombie_EyesGlow.cs`, `Textures/`.
  - `ZombieMale_AAB/` — `Model/`, `Prefabs/`, `Scenes/`, `Shaders/Standard_SNP_DoubleSided_AAB.shader`.
  - `ZombieMutant/` — `material/`, `mesh/`, `prefab/`, `scene/`, `shaders/`, `textures/`.

#### `Assets/Conquerror/InteractionSystem/` (Universal Interaction System)
- **Assembly Definitions:** `Conquerror.Interaction.asmdef`, `Conquerror.Interaction.InputSystem.asmdef`, `Conquerror.Interaction.UI.asmdef`, `Conquerror.Interaction.Editor.asmdef`
- `Runtime/Core/` — `IInteractable.cs`, `Interactable.cs`, `Interactor.cs`, `KeyRing.cs`
- `Runtime/Interactables/` — `Pickup.cs`, `Door.cs`, `SwitchInteractable.cs`
- `Runtime/Input/` & `Runtime/InputSystem/` — `IInteractionInput.cs`, `InteractionInputProvider.cs`, `InteractKey.cs`, `LegacyInteractionInput.cs`, `InputSystemInteractionInput.cs`
- `Runtime/UI/` — `InteractionPromptUI.cs`, `RingSprite.cs`
- `Runtime/Visuals/` — `InteractableHighlight.cs`
- `Editor/` — `InteractorEditor.cs`
- `Demo/` & `Documentation/` — `InteractionDemo.unity`, URP demo prefabs/materials, `Documentation.html`

#### `Assets/` Root & Third-Party Packs
- `Assets/InputSystem_Actions.inputactions` — Default Input System asset (runtime gameplay actions are defined in `GameInput.cs`).
- `Assets/Settings/` — `PC_RPAsset.asset`, `PC_Renderer.asset`, `Mobile_RPAsset.asset`, `Mobile_Renderer.asset`, `DefaultVolumeProfile.asset`, `SampleSceneProfile.asset`, `UniversalRenderPipelineGlobalSettings.asset`.
- `Assets/TextMesh Pro/` — TMP fonts (`LiberationSans`), `Resources/TMP Settings.asset`, shaders, sprites, and `Examples & Extras/`.
- `Assets/Adventure_Character/` — Player character pack (`Man_03.prefab` wired into `Resources/Characters/Adventure_Male.prefab`).
- `Assets/AmmoBox/` — Ammo box 3D asset (`AmmoBox.FBX`, textures, material, `AmmoBox.unity`).
- `Assets/Gece Studio/Golden Mask Pack - Free Version/` — Mask models/prefabs (`Mask_Bear`, `Mask_Cat01`, `Mask_Deer01`, `Mask_Rabbit02`), materials, textures, demo scene.
- `Assets/JC_StylizedModularCharacters/` — Stylized ranger modular character pack (`SM_Ranger_Male`, `SM_Ranger_Female`).
- `Assets/Kevin Iglesias/Human Animations/` — Human Basic Motions pack (`SpineProxy.cs`, directional FBX clips, Avatar Masks, demo scenes).
- `Assets/LoafbrrAssets/Interiors_A/` — Interior props & ORM Shader Graph pack.
- `Assets/RetroStyleGames/LastGuns/` — Post-apocalyptic `Bike_B` (`URP/` prefab copied to `Resources/Vehicles/`).
- `Assets/Syringe_With_Water/` — Syringe heal pickup (`Prefabs/Syringe_With_Water.prefab` copied to `Resources/Items/`).
- `Assets/Flooded_Grounds/` — Environment pack (`Scenes/Scene_A.unity` loaded additively; legacy scripts `WaterFloat.cs`, `DisableRenderer.cs`, `FPSDisplay.cs`, `FPSController/CharController_Motor.cs`).
- `Assets/ThirdParty/EasyRoads3D/` & `EasyRoads3D scenes/` — Road-building tool & demo scene.
- `Assets/ThirdParty/Low Poly Weapons VOL.1/` — Source FBX/prefabs for firearms.
- `Assets/ThirdParty/MYFG-Weapon Pack Lite/` — Source meshes/materials/textures/`Perfabs/` for melee weapons.
- `Assets/_TerrainAutoUpgrade/` — Auto-upgraded terrain layers (`Asphalt1`, `Dirt1`, `Moss1`).

---

## 3. Controls & Gameplay Quick Reference (`GameInput.cs`)

| Action | Keyboard / Mouse | Gamepad | Notes / Specs |
| :--- | :--- | :--- | :--- |
| **Move (8-Way)** | `WASD` / Arrow Keys | Left Stick | Walk `1.6 m/s`, `Ctrl` Run `3.8 m/s`, `Shift` Sprint `6.2 m/s` |
| **Camera Look** | Mouse Move | Right Stick | 360° cursor-locked orbit; `Left Alt` or `Esc` unlocks, `Left Click` re-locks |
| **Camera Zoom / ADS** | Scroll Wheel / Hold `Z` | Left Trigger (`Z`) | Scroll `2.2–9 m`; ADS `34°` FOV, `2.4 m` distance, `0.55×` look speed |
| **Jump / Stand** | `Space` | Button South | Jump `1.2 m`, or stand from Crouch/Prone; float higher in water |
| **Crouch** | `C` | Button East | `1.15 m` collider, ceiling check; disabled in water |
| **Sleep / Prone** | `X` | — | `0.52 m` collider, flat pose / belly crawl `1.15 m/s`; disabled in water |
| **Swim** | Auto (`>= 0.62 m` depth) | Auto | `1.65 m/s` (`Shift` `2.45 m/s`), surface-only, weapons tucked |
| **Attack / Fire** | `Left Mouse` | Right Trigger | Pooled bullets (`85 m/s`) or fast melee slash |
| **Heavy / Bash** | `Right Mouse` | Right Shoulder | Heavy melee cleave (`60–78` dmg) or firearm bash (`35` dmg) |
| **Reload** | `R` | Button West | Reloads active firearm magazine from reserve ammo |
| **Pick Up / Interact / Mount** | `E` | — | Conquerror `Interactor` (`SphereClosestInFront`, `2.5 m`) |
| **Ride Bike** | `WASD` / `Space` | — | Mounted: throttle/reverse/steer, `Space` brake |
| **Swap Weapons** | `Tab` | D-Pad Right | Swaps in-hand weapon with back-holstered weapon |
| **Drop Weapon** | `Q` | — | Drops equipped weapon onto surface below |
| **Use Syringe** | `F` | D-Pad Up | Heals `10%` max health per syringe |
| **Talk Gesture** | `T` | — | Upper-body `"Talk"` animation |
| **Pause** | `Esc` / `P` | Start | Opens/closes pause popup (sensitivity, volume, Restart Match, Main Menu); mutes audio |
| **Confirm** | `Enter` / `Numpad Enter` | — | Menu confirm action |

### Weapon Catalog (`Resources/Config/Weapon_*.asset`)
| Weapon | Type | Fire Mode | Damage (Heavy) | Interval | Pellets / Spread | Mag / Reload / Reserve | Scale | Melee Range |
| :--- | :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| **`AK74`** *(default)* | Firearm | Auto | `26` (`60`) | `0.10 s` | `1` / `0.9°` | `30` / `1.85 s` / `60` | `1.10×` | — |
| **`M4_8`** | Firearm | Auto | `25` (`60`) | `0.09 s` | `1` / `0.8°` | `30` / `1.70 s` / `60` | `1.12×` | — |
| **`Uzi`** | Firearm | Auto | `20` (`60`) | `0.075 s` | `1` / `1.6°` | `32` / `1.55 s` / `60` | `1.15×` | — |
| **`M1911`** | Firearm | Semi | `30` (`60`) | `0.20 s` | `1` / `0.7°` | `12` / `1.25 s` / `60` | `1.22×` | — |
| **`Bennelli_M4`** | Firearm | Semi | `18` (`60`) | `0.60 s` | `5` / `3.2°` | `8` / `2.10 s` / `60` | `1.08×` | — |
| **`Sword01`** | Melee | 1H | `35` (`60`) | — | — | — | `1.00×` | `2.3 m` |
| **`Axe01`** | Melee | 1H | `40` (`68`) | — | — | — | `1.00×` | `2.2 m` |
| **`TH_Sword03`** | Melee | 2H | `48` (`78`) | — | — | — | `1.00×` | `2.7 m` |

### Enemy Catalog (`Resources/Config/Zombie_*.asset`)
| Archetype | Resource Prefab | Weight | HP | Move / Patrol Speed | Chase Range | Attack Range | Damage (% Max HP) | Cooldown | Collider (H × R) |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: |
| **Shirtless Zombie** | `Enemies/ShirtlessZombie` | `3` | `100` | `2.45` / `1.15` | `38 m` | `1.75 m` | `1.0%` | `1.30 s` | `1.85 m × 0.35 m` |
| **Infected Male** | `Enemies/ZombieMale` | `3` | `100` | `2.20` / `1.10` | `38 m` | `1.75 m` | `1.0%` | `1.35 s` | `1.85 m × 0.35 m` |
| **Zombie Mutant** | `Enemies/ZombieMutant` | `2` | `180` | `2.60` / `1.25` | `44 m` | `2.00 m` | `2.0%` | `1.20 s` | `2.00 m × 0.45 m` |
| **Fat Zombie** | `Enemies/FatZombie` | `2` | `220` | `1.65` / `0.85` | `34 m` | `1.95 m` | `2.5%` | `1.65 s` | `1.85 m × 0.50 m` |

---

## 4. Architecture Notes & Critical Gotchas

1. **Rig & Script Execution Order:**
   - `HumanController` MUST stay at `[DefaultExecutionOrder(15)]` (after `KevinIglesias.SpineProxy`).
   - `PlayerWeapons` MUST stay at `[DefaultExecutionOrder(25)]` (after `HumanController`).
2. **`Flooded_Grounds` Loading & Placement:**
   - `FloodedGroundsBackground` loads `Scene_A.unity` asynchronously, strips `_BLOCKERCUBE` / duplicate cameras / lights / legacy scripts, ensures walkable colliders (also available offline via `Tools > Bake Scene_A Optimization`), and sets `IsEnvironmentReady = true`.
   - Pickups and `Q` drops use `SampleSurfaceBelow` + `WorldPickup.PlaceOnSurface` (never terrain-only `SampleHeight` inside buildings).
   - `ZombieSpawner` spawns only on dry land (`TrySampleDryZombiePoint`) after `BeginGameplaySpawning` + `IsEnvironmentReady`, using `ZombieSpatialGrid` for O(1) separation.
3. **Custom Shaders & Performance:**
   - Water uses `Shoot/FloodedWaterURP`; grass uses `Shoot/GrassTopWindURP` (root vertices locked at `uv.y <= 0.32`).
   - Directional shadows are disabled at runtime; `BlobShadow` grounds actors. `Bullet`/`Spark`/`GameAudio` pools and `RaycastNonAlloc`/`OverlapSphereNonAlloc` avoid GC spikes.
4. **Config Assets:**
   - Weapons and zombies are backed by `ScriptableObject` assets in `Assets/_Project/Resources/Config/` (managed via `Tools > Generate Config Assets` / `Tools > Reset Config Assets to Defaults`).
5. **Multiplayer Transport & HUD:**
   - Built with zero external networking packages or cloud-project linking (`System.Net.Sockets.UdpClient` + LAN/localhost discovery on port `47777`, plus direct `IP:PORT` connect).
   - Remote players spawn as individual `RemotePlayerAvatar` characters in the shared `Scene_A` world and sync at `20 Hz`. In-game player count is integrated inside `LocationMapCard` (group icon left, count right) for both **Global** and **Room** modes.
   - Cross-internet matchmaking can be plugged in later by linking a Unity Cloud Project ID and swapping the transport layer inside `MultiplayerManager.cs` to Unity Relay/Lobby.

---

## 5. Current Audit Findings & Remaining Gaps

1. **Empty `_to_delete/Scenes/` folder remains at root:** Safe to delete once confirmed unneeded.
2. **No `Attack01.fbx` clip:** Melee attacks use procedural Humanoid IK (`PlayerWeaponIK`).
3. **Unused third-party packs / scenes:** `Assets/AmmoBox/`, `Assets/Gece Studio/Golden Mask Pack - Free Version/`, `Assets/JC_StylizedModularCharacters/`, `Assets/LoafbrrAssets/`, `Assets/ThirdParty/EasyRoads3D/` are present in the project but not wired into core gameplay; check URP materials before using them.
4. **Two VCS systems present:** Both Git (`.git/`, `.gitignore`, `.gitattributes`) and Plastic SCM (`.plastic/`, `ignore.conf`) exist in the root. Keep ignore rules aligned to avoid accidentally committing generated files.
5. **Play Mode checks needed after edits:** Open Unity (`6000.3.30f1`), confirm zero Console errors, run `ProjectVerification.RunAll()` (if running batch checks), and playtest motorcycle riding (no sitting animation yet), syringe pickups/healing, weapon reload (`R`), minimap/bike marker, and pause menu sliders.

---

## 6. Every-Update Verification Checklist

Run through this checklist after **every** code, asset, scene, or package update:

### A. Project & Build Health
- [ ] Open Unity (`6000.3.30f1`) and confirm **zero** Console compiler errors or missing script references.
- [ ] Verify `ProjectSettings/EditorBuildSettings.asset` lists `LoaderScene` (`0`), `SampleScene` (`1`), and `Scene_A` (`2`).
- [ ] Verify `ProjectSettings/TagManager.asset` custom layers (`Player`, `Zombie`, `Pickup`, `Vehicle`, `Environment`) match `GameLayers` in `GameConstants.cs`.
- [ ] Verify `Packages/manifest.json` has no unintended package changes.

### B. Rendering & Materials (URP `17.3.0`)
- [ ] Confirm `ProjectSettings/GraphicsSettings.asset` points to `Assets/Settings/PC_RPAsset.asset`.
- [ ] Enter Play Mode and verify no pink/magenta materials on player, 8 weapons, 4 zombie archetypes, syringe, bike, or `Flooded_Grounds`.

### C. Gameplay, Controls & UI
- [ ] `LoaderScene` 3-page startup menu transitions cleanly into `SampleScene` + `Scene_A` (no stall watchdog triggers).
- [ ] Movement (`WASD`/Arrows, `Ctrl` run, `Shift` sprint), Crouch (`C`), Prone (`X`), Jump (`Space`), Talk (`T`), and Auto-Swim (`>= 0.62 m` depth) work smoothly.
- [ ] Camera look, scroll zoom, wall `SphereCast`, and `Z` shoulder ADS zoom work properly.
- [ ] Weapons: default `AK74`, `Left Mouse` fire/slash, `Right Mouse` bash/heavy, `R` reload, `Tab` swap, `Q` drop, `E` pickup.
- [ ] Syringes (`F` heals `10%`), `Bike_B` (`E` mount/dismount, `WASD`/`Space` drive/brake), wave progression (`12` kills/wave), minimap & bike star marker, `Pause` (`Esc`/`P`, sensitivity & volume sliders, Restart Match, Main Menu), and `GAME OVER` reload (`3 s`).
- [ ] Zombies spawn only on dry land, avoid deep water, separate cleanly (`ZombieSpatialGrid`), flash red on hit, and collapse/respawn.
- [ ] Multiplayer: **Create Room** (code copy & deploy), **Join Room** (code / `IP:PORT`), and **Global** connect cleanly; unified minimap footer shows group icon + live player count; remote survivors sync movement, animations, weapons, attacks, health, and pickup removals.

### D. Docs & Hygiene
- [ ] Remove empty `_to_delete/` folder when convenient.
- [ ] Update this `README.md` whenever you add/remove scripts, configs, shaders, scenes, prefabs, packages, controls, or resolve items in Section 5.
