
# First-time setup (new computer)
git clone https://github.com/skullhacker007/Shoot-game.git
cd Shoot-game
git lfs install
git lfs pull
# Future updates (existing project)
git pull
git lfs pull



# Shoot — End-to-End Project Map & Update Checklist

> **Purpose:** Complete repository inventory of `d:\Game\Shoot` plus a repeatable **every-update verification checklist** so nothing breaks or gets missed across Unity updates.

---

## 1. Project Overview & Tech Stack

| Property | Value | Source |
| :--- | :--- | :--- |
| **Product / Company** | `Shoot` / `DefaultCompany` (`0.1.0`) | `ProjectSettings/ProjectSettings.asset` |
| **Unity Version** | `6000.3.30f1 (2fdaaa454674)` | `ProjectSettings/ProjectVersion.txt` |
| **Render Pipeline** | URP `17.3.0` (`PC_RPAsset.asset`) | `ProjectSettings/GraphicsSettings.asset`, `Assets/Settings/` |
| **Input Handling** | New Input System (`activeInputHandler: 1`, package `1.20.1`) | `ProjectSettings/ProjectSettings.asset`, `Packages/manifest.json` |
| **Build Scenes** | `Assets/_Project/Scenes/LoaderScene.unity` (`0`), `Assets/_Project/Scenes/SampleScene.unity` (`1`), `Assets/Flooded_Grounds/Scenes/Scene_A.unity` (`2`) | `ProjectSettings/EditorBuildSettings.asset`, `LoaderSceneSetup.cs` |
| **Version Control** | Unity Version Control / Plastic SCM (`/main`) | `.plastic/plastic.selector`, `ignore.conf` |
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
- `ProjectSettings/` — Unity configuration (`EditorBuildSettings.asset`, `GraphicsSettings.asset`, `ProjectSettings.asset`, `TagManager.asset`, `QualitySettings.asset`, etc.; `tags: []`, default layers)
- `UserSettings/` — Local editor preferences, window layouts, `EditorUserSettings.asset`, and `AI.*` folders
- `Library/` — Local Unity import/compilation cache (ignored via `ignore.conf`)
- `Logs/` — Unity import worker, shader compiler, package update, and trace logs (ignored via `ignore.conf`)
- `.plastic/` — Plastic SCM workspace metadata (`plastic.selector`, `plastic.changes`, `plastic.wktree`, `plastic.workspace`)
- `.vscode/` — `settings.json` (excludes generated/cache folders, sets `dotnet.defaultSolution: "Shoot.slnx"`), `launch.json`, `extensions.json`
- `_to_delete/` — Legacy **Banana Man** prototype & URP template files (`Banana Man.fbx`, `BananaManController.cs`, `BananaMan_Materials/`, `BananaMan_Textures/`, `Plugins/Banana Yellow Games/`, `TutorialInfo/`, `Readme.asset`)
- `Shoot.slnx`, `Assembly-CSharp.csproj`, `Assembly-CSharp-Editor.csproj`, `ignore.conf`, `README.md`

### 2.2 `Assets/` Breakdown

#### `Assets/_Project/` (Game Workspace)
- **`Scripts/`** (grouped into `Core/`, `Player/`, `Camera/`, `UI/`, `Combat/`, `World/`, `Pickups/`, `Vehicles/`, `Audio/`, and `Editor/`; each script's `.meta` moves with it so GUID references stay valid)
  - `Core/CharacterSpawner.cs` — `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]`: skips scenes that already have a `HumanController` or `Conquerror.Interaction.Interactor` (and `Scene_A` / `LoaderScene` when opened standalone). Boots `GameLoader` if gameplay has not started through `LoaderScene`, otherwise sets `targetFrameRate = 60` / `vSyncCount = 1`, disables scene shadows (`LightShadows.None` + shadowless renderers), spawns `Adventure_Male` as `"Man"`, configures `Health` (`100 HP`, no regen, zero = game over), adds `PlayerInventory`, builds the HUD via `HudBootstrap`, equips `"AK74"` by default, attaches `ThirdPersonCamera` on `Camera.main`, and delegates pickups to `PickupSpawner` (48 weapons and 48 syringes) and the world to `WorldBootstrap` (`ZombieSpawner` and `FloodedGroundsBackground`).
  - `Core/GameLoader.cs` — Coordinates the 3-page startup menu in `LoaderScene` (`StartupMenuController`: Page 1 Poster -> Page 2 Player & Game Mode Selection -> Page 3 Cinematic Loading Screen) and runs heavy initialization asynchronously across frames: `GameSessionConfig` mode initialization, audio preload (`GameAudio.PreloadAllClipsRoutine`), all `ZombieCatalog` enemy & player prefab preloading, weapon prefab preloading + bullet/spark pool prewarm, additive `SampleScene` + `Scene_A` environment conversion (`FloodedGroundsBackground.PrepareEnvironmentCoroutine`), and 2-frame URP shader/PSO warmup (`WarmupShadersCoroutine`) before enabling controls and starting `ZombieSpawner` (skips Pages 1-2 when spawned directly inside `SampleScene` on Game Over reload). A stall watchdog restarts the load automatically if no progress is made for 120 s (up to 3 retries). A load step that throws is logged and then stalls, so the watchdog takes over. Once gameplay starts, the watchdog stops.
  - `Core/GameSessionConfig.cs` — Stores the player callsign (`PlayerPrefs`) and selected `ZombieGameMode` (`SinglePlayer` available; `Multiplayer` disabled / Coming Soon) across scene loading.
  - `UI/StartupMenuTheme.cs` — Shared AAA dark survival palette tokens, TMP font loaders (`Oswald Bold SDF` / `Roboto-Bold SDF`), 9-sliced panel sprites, gradients, and SDF vector icons for all three startup menu pages.
  - `UI/StartupMenuController.cs` — Runtime-built responsive 3-page startup menu (Page 1: `ZOMBIE HUNTER` poster + `PLAY NOW`; Page 2: Player Name input, `Single Player` available, `Multiplayer` disabled / `COMING SOON`, `CONTINUE`; Page 3: cinematic loading progress screen) with smooth `CanvasGroup` transitions and `InputSystemUIInputModule` support.
  - `World/FloodedGroundsBackground.cs` — Loads `Assets/Flooded_Grounds/Scenes/Scene_A.unity` additively into `SampleScene.unity`, strips legacy `CharController_Motor`, `PostProcessingBehaviour`, duplicate `Main Camera`/`AudioListener`, `Scene_A` duplicate `Directional Light`s, and `_BLOCKERCUBE`/`DisableRenderer` invisible barriers, sets atmospheric exponential fog & trilight ambient lighting, upgrades water to `Shoot/FloodedWaterURP` and grass to `Shoot/GrassTopWindURP`, auto-adds solid `BoxCollider`s to any wood/floor/bridge/deck meshes lacking colliders, caches scene-wide `BuildingSpots`, `GroundLevelBuildingSpots`, and `OpenGroundSpots`, places all pickups (`48` weapons + `48` syringes) across buildings & open ground, sets `IsEnvironmentReady = true`, tracks per-surface `WaterSurfaces` (`WaterLevelY` from largest-area water plane), and provides `SampleSurfaceBelow` / `TryGetWaterSurfaceAt` / `IsDeepWaterAt` (`0.62m` depth threshold + gap coverage) / `IsInWater` / `SampleTerrainHeightAt` / `TrySampleDryZombiePoint` / `TryFindBuildingSpotInBand`.
  - `UI/ShootingCrosshairUI.cs` — Renders a crisp center-screen shooting target dot (white normally, turns red when aiming at a live zombie via 20 Hz throttled `GetAimTargetPoint`, pulses on shot).
  - `Player/HumanController.cs` — `[DefaultExecutionOrder(15)]`, `[RequireComponent(typeof(Animator), typeof(CharacterController))]`, `applyRootMotion = false` (runs cleanly after `SpineProxy`). Full 360° camera-relative movement (`Walk = 1.6`, `Run = 3.8`, `Sprint = 6.2`) driving `MoveX`, `MoveZ`, and `Speed`:
    - `WASD` / Arrow keys: 8-directional strafing/backward movement when aiming a firearm (`aimStrafeMode` faces camera yaw instead of locking feet to movement forward); free movement turn (`turnSpeed = 640`) otherwise; `Ctrl` = Run, `Shift` = Sprint
    - **`C` (Crouch):** Lowers `CharacterController` (`1.15m`), bends thighs/knees naturally (`ApplyCrouchPose`), leans spine slightly forward, keeps head upright, lowers camera focus (`1.12m`), checks ceiling headroom before standing, and is blocked while wading/swimming in water
    - **`X` (Sleep / Prone):** Drops `CharacterController` (`0.52m`) and pitches full body (`hipsBone` + child spine/legs, after `SpineProxy`) flat onto the ground (`ApplyProneOrSleepPose`), rolling onto belly crawl (`1.15 m/s`) or tactical prone gun aim when moving/holding a firearm; blocked while wading/swimming in water
    - **Surface-Only Auto-Swim in Water (`1.65 m/s`, Shift `2.45 m/s`):** Detects deep water via `FloodedGroundsBackground.IsDeepWaterAt` (`>= 0.62m` depth), suppresses walking leg steps, floats chest/shoulders at the water surface (`Space` treads slightly higher; diving underwater is disabled), reaches arms forward (`-68°..-142°` around right axis) in natural breaststroke pulls with surface flutter kicks (`ApplySwimPose`), and plays water splash audio
    - **Terrain Bounds & Water Surface Recovery (`EnforceTerrainBoundsAndWaterSurface`):** Clamps the player inside active terrain bounds (`2.0m` margin) and recovers upward if `pos.y` ever dips below terrain height or deep-water surface elevation
    - `Space`: Jump (`jumpHeight = 1.2f`, `gravity = -18f`) or stand from Crouch/Prone; `T`: upper-body `"Talk"`
  - `Camera/ThirdPersonCamera.cs` — 360° cursor-locked mouse look (`Escape` or `Left Alt` unlocks cursor; `Left Click` re-locks), tracks `HumanController.CameraFocusHeight` across Standing/Crouching/Prone/Swimming, **Mouse Scroll** zooms (`2.2f`–`9f`), hold **`Z`** for tactical shoulder ADS zoom (`FOV 34°`, `2.4m` distance, `0.7m` shoulder offset, `0.55x` look speed, tighter gun spread), and `SphereCast` camera collision pulls inward near walls/props.
  - `Pickups/WeaponPickup.cs` — Inherits `WorldPickup` (`Conquerror.Interaction.Interactable`). Creates a trigger `SphereCollider` (`radius = 0.72f`), matches proportional weapon scale (`PlayerWeapons.GetDisplayScale`), uses `PlaceOnSurface` to measure renderer bounds so pickups hover cleanly on top of wood floors, porches, and ground without sinking, spins (`60f` deg/s) with a subtle bob, shows `[E] Pick up <weaponName>`, carries `ammoCount` (`50` on world pickups, remaining bullets when dropped), and calls `PlayerWeapons.CollectWeaponPickup` on `Interactor` interaction.
  - `Player/PlayerWeapons.cs` — `[DefaultExecutionOrder(25)]`, `[RequireComponent(typeof(Interactor))]`. Listens to `Interactor.ItemPickedUp` with a **2-slot equipped + back-holster + 50-bullet per-gun ammo system**:
    - Default weapon **`AK74`** spawns equipped via `CharacterSpawner` with **`50` bullets** (with **`Sword01`** and 7 other weapons scattered as world pickups).
    - Picking up a second weapon automatically holsters the previous weapon onto the character's back (`Chest`/`Spine` bone, preserving its remaining bullets); pressing **`Tab`** (`SwapWeapons()`) swaps between the in-hand weapon and the back-holstered weapon. Finding a copy of an already-carried firearm adds its bullets (`+50`) directly without replacing a slot; `Q` drops the active weapon with its remaining bullets.
    - **Natural Running & Firearm Scaling:** Firearms scale proportionally (`1.18x`–`1.28x`) to fit character size cleanly without feeling heavy. While running/sprinting and not firing, hands and gun stay pointed cleanly **forward** with natural stride-synced forward/vertical arm swing, snapping back to 360° crosshair aim the instant you fire. Weapons tuck neatly onto the back while swimming.
    - **Firearms (`AK74`, `M4_8`, `Uzi`, `M1911`, `Bennelli_M4`):** Each starts with `50` bullets and consumes `1` bullet per trigger pull/shot (`AmmoChanged` updates HUD; firing stops at `0` bullets until you find another weapon). Two-handed shooting stance with full 3D pitch aiming toward `GetAimTargetPoint`; **Left Mouse** fires pooled `Bullet` projectiles with weapon-specific gunshot audio, **Right Click** performs a close-range weapon bash (`35` dmg), using zero-GC `RaycastNonAlloc` / `OverlapSphereNonAlloc`.
    - **Melee (`Sword01`, `Axe01`, `TH_Sword03`):** Clean ready guard stance; **Left Click** fast slash (`35–48` dmg) and **Right Click** heavy overhead cleave (`60–78` dmg) with synthesized whoosh & impact sound effects.
  - `Combat/Bullet.cs` — Pooled metallic `Bullet` (`85f` m/s, zero-GC `BulletPool` & `SparkPool`) with swept `Physics.RaycastNonAlloc` collision, ignoring shooter, subtle muzzle/impact sparks, metallic/flesh hit sound effects (any `ZombieAI` hit, including a dead or collapsing zombie, uses the flesh sound), and shadowless rendering.
  - `Audio/GameAudio.cs` — Procedural 3D `AudioClip` synthesizer + recorded variant support (`Resources/Audio/gunshot.mp3`, `zombie.mp3`) + 18-source ring pool covering gunshots (`M1911`, `Uzi`, rifles, `Bennelli_M4`), bullet impacts, sword/heavy swings & slash hits, weapon swap, zombie groans/attacks/hits/deaths, and water splashes. Swim strokes are a soft, continuous floating-water wash that plays only while the player moves. The empty-magazine trigger click is silent (`PlayEmptyClick` is a no-op).
  - `Core/Health.cs` — Shared health component: player starts at `100 HP` (100%), with no regeneration and no in-place recovery; reaching zero is game over. `Heal(amount)` restores health up to max. Zombie HP is configured per archetype in `ZombieCatalog` (`100`–`220 HP`).
  - `Player/PlayerInventory.cs` — Tracks the Syringe with Water count on the player. `F` uses one syringe to heal `10%` of max health (`SyringeCount`, `AddSyringes`, `SyringesChanged`).
  - `Pickups/SyringePickup.cs` — Inherits `WorldPickup` (`Conquerror.Interaction.Interactable`). Loads `Resources/Items/Syringe_With_Water`, hovers above surfaces with a spin and bob, shows `Pick up Syringe`, and adds one syringe on `E`.
  - `Pickups/WorldPickup.cs` — Abstract base for weapon and syringe pickups: trigger collider, `PlaceOnSurface` using renderer bounds, and spin and bob motion.
  - `Pickups/PickupSpawner.cs` — Scatters the 48 weapon and 48 syringe pickups on rings (`SpawnAll`) and exposes `PickupWeaponNames`.
  - `UI/HudBootstrap.cs` — Ensures the interaction prompt, crosshair, and `PlayerHUD` exist, and binds the HUD to the character.
  - `World/WorldBootstrap.cs` — Turns off shadows, guarantees ground, and creates `ZombieSpawner` and `FloodedGroundsBackground` when missing.
  - `Player/PlayerControls.cs` — Static helper for on-foot controls, interaction, CharacterController, and teleporting the character.
  - `Vehicles/MotorcycleInteractable.cs` — Makes the Last Guns `Bike_B` (`Resources/Vehicles/P_RSG_Bike_B_Clean_URP`, pack script `Gadd420.BicycleVehicle`) rideable. `E` near the bike mounts the player onto a seat and disables `HumanController` and `PlayerWeapons`; WASD drives (Input_Compat fallback), Space brakes; `E` again dismounts beside the bike. Parked (kinematic) when unridden. One bike is placed on open ground at least `60m` from spawn.
  - `UI/PlayerHUD.cs` — Runtime-built compact tactical HUD (`Roboto-Bold SDF`, reduced clean type scale): single top-left card (`276 × 84 px`) showing `HEALTH`, stance badge, `%`, animated health progress bar, and three procedural icon counters below the bar (`Medical Icon | Bullet Icon | Zombie Icon` for syringes, gun bullets, and zombie kills — no right-side kill block), plus damage vignette flash and a `GAME OVER` screen that disables player controls and reloads the active scene after `3s`. The pause popup (`ESC` to open and close) is a 440×364 card with an `X` close button, mouse sensitivity and master volume sliders, and Restart Match and Main Menu buttons. It sits over a plain dark rectangle. Audio is muted while paused (`AudioListener.pause`).
  - `Combat/ZombieArchetype.cs` — Single-source-of-truth `ZombieArchetype` specification and `ZombieCatalog` registry for all active enemy types (`ShirtlessZombie`, `ZombieMale`, `ZombieMutant`, `FatZombie`), defining resource/source paths, spawn weights, collider dimensions, health, movement speeds, chase ranges, and attack stats.
  - `Combat/ZombieAI.cs` & `Combat/ZombieSpawner.cs` — Waits for `GameLoader` (`BeginGameplaySpawning`) + `FloodedGroundsBackground.IsEnvironmentReady` and maintains a horde capped at **`60`** animated zombies (rising by 4 per wave, up to `85`) (`4` spawns/frame, `5.5m` min spacing, `18–96m` spawn band, `120m` out-of-view culling, `2.5s` respawn delay). Spawns are land-only: within 1 m of the terrain, never over or on water, and none while the player is in water. Building-spot spawns were removed. Zombies are drawn from all 4 `ZombieCatalog` archetypes (`ShirtlessZombie`, `ZombieMale`, `ZombieMutant`, `FatZombie`). Uses `CullUpdateTransforms`, `60m` IK cutoff, `90m` patrol culling, body-scaled `OnAnimatorIK` arm reach/width, deep-water avoidance, flanking separation, spaced groans/attacks/hit grunts/death rattles, and collapse on death.
  - `Editor/LoaderSceneSetup.cs` — `[InitializeOnLoad]` + `Tools > Setup Loader Build Settings`. Keeps `LoaderScene.unity`, `SampleScene.unity`, and `Scene_A.unity` ordered at indices `0, 1, 2` in `EditorBuildSettings`.
  - `Editor/ResourceCopySetup.cs` — Copies `Assets/Syringe_With_Water/Prefabs/Syringe_With_Water.prefab` to `Assets/_Project/Resources/Items/` and `P_RSG_Bike_B_Clean_URP.prefab` to `Assets/_Project/Resources/Vehicles/` on editor load (also `Tools > Setup Pickup and Vehicle Resources`).
  - `Editor/EnemySetup.cs` — **`Tools > Setup Enemies`**. Repairs/generates URP materials & URP source prefabs for `ZombieMale_AAB`, `ZombieMutant` (`M_Zombie_Mutant_URP`, `M_Zombie_Mutant_eye_URP`, `SKM_Zombie_Mutant_URP`), and `FatZombie` (`FatZombie_URP` Lit material & `FatZombie_URP` LOD prefab), and builds all `Assets/_Project/Resources/Enemies/*.prefab` from `ZombieCatalog` with archetype-matched `CharacterController`, `Health`, `ZombieAI`, `Zombie.controller`, `CullUpdateTransforms`, and shadowless renderers.
  - `Editor/ManAnimatorSetup.cs` — `[InitializeOnLoad]` + `Tools > Setup Man Animator`. Builds `Assets/_Project/Animations/Man.controller` & `Zombie.controller`, upgrades `Adventure_Character`, weapon & `Flooded_Grounds/` materials to URP Lit, registers `Scene_A.unity` in `EditorBuildSettings`, builds `Resources/Characters/Adventure_Male.prefab` from `Assets/Adventure_Character/Prefabs/Man_03.prefab`, and delegates all enemy setup/validation to `EnemySetup`.
    - **Man Layer 0 (`Base Layer`, `iKPass = true`):** `Locomotion` `FreeformDirectional2D` BlendTree on `MoveX`/`MoveZ` with 18 clips (`Idle`, 8-dir `Walk` at `1.6`, 8-dir `Run` at `3.8`, `Sprint` at `6.2`) + `JumpBegin` -> `Fall` -> `Land` -> `Locomotion`.
    - **Zombie Layer 0 (`Base Layer`, `iKPass = true`):** `Locomotion` 1D BlendTree on `Speed` (`0, 1.5, 3.5, 6`) + airborne transitions.
    - **Man Layer 1 (`UpperBody`, `Human Body Upper Mask.mask`):** `Empty` <-> `Talk` (`HumanM@Talk01`), plus `Attack` if `Attack01.fbx` is present.
    - **Man Layer 2 (`RightHandGrip`, `Human Hand Right Mask.mask`):** `Empty` <-> `Hold` (`Human@ObjectGripHands01`) on `Holding` bool.
    - **Man Layer 3 (`LeftHandGrip`, `Human Hand Left Mask.mask`):** `Empty` <-> `Hold` (`Human@ObjectGripHands01`) on `HoldingTwoHanded` bool.
- **`Shaders/`**
  - `FloodedWaterURP.shader` (`Shoot/FloodedWaterURP`) — Translucent URP water shader with dual scrolling ripple normal maps, subtle surface wave swell, optical Schlick Fresnel sky/depth color blending, and directional sun specular glints.
  - `GrassTopWindURP.shader` (`Shoot/GrassTopWindURP`) — Two-sided alpha-cutout URP foliage shader that locks bottom grass vertices (`uv.y <= 0.32`) rigidly to the terrain/ground and sways only upper grass tips in wind gusts.
- **`Resources/`**
  - `Characters/Adventure_Male.prefab` — Active player prefab (`Assets/Adventure_Character/Prefabs/Man_03.prefab` complete human male with head, face, eyes, arms/hands, pullover, pants, boots, and backpack, driven directly by `Man.controller` with URP Lit materials). (`Human_BasicMotionsDummy_M.prefab` remains in `Resources/Characters/` for reference.)
  - `Animations/Male/` — `HumanM@Sprint01_Forward.fbx`, `HumanM@Jump01.fbx`.
  - `Audio/` — `gunshot.mp3`, `zombie.mp3`.
  - `Enemies/` — Generated by `EnemySetup`: `ShirtlessZombie.prefab`, `ZombieMale.prefab`, `ZombieMutant.prefab`, `FatZombie.prefab`.
  - `Items/` & `Vehicles/` — Copied by `ResourceCopySetup`: `Syringe_With_Water.prefab`, `P_RSG_Bike_B_Clean_URP.prefab`.
  - `UI/` — Cinematic startup menu artwork: `ZombieHunterPoster.png`, `ZombieHunterBackdrop.png`.
  - `Weapons/` — 8 pickup/equip prefabs: `AK74.prefab`, `Axe01.prefab`, `Bennelli_M4.prefab`, `M1911.prefab`, `M4_8.prefab`, `Sword01.prefab`, `TH_Sword03.prefab`, `Uzi.prefab`.
- **`Scenes/`**
  - `LoaderScene.unity` — Startup entry scene (`index 0`) hosting `GameLoader` and the 3-page `StartupMenuController` (Poster -> Mode Selection -> Cinematic Loading Screen + async initialization).
  - `SampleScene.unity` — Gameplay scene (`index 1`) containing `Main Camera`, `Directional Light`, and `Global Volume` (`SampleSceneProfile.asset`).
- **`Characters/`** (All enemy source packs organized together; URP sources wired into `Resources/Enemies/` by `EnemySetup`)
  - `ShirtlessZombieFree/` — Models, textures, Built-in + URP materials/prefabs (`ShirtlessZombie_FREE_URP.prefab` -> `Resources/Enemies/ShirtlessZombie.prefab`), `FreeZombie_EyesGlow.cs`, `ShirtlessZombie_TestMap.unity`.
  - `ZombieMale_AAB/` — Models, textures, Built-in + URP materials/prefabs (`ZombieMale_AAB_URP.prefab` -> `Resources/Enemies/ZombieMale.prefab`), `Standard_SNP_DoubleSided_AAB.shader`, `ZombieMale_AAB_TestScene.unity`.
  - `ZombieMutant/` — Hulking mutant pack (`SKM_Zombie_Mutant.fbx`, URP-converted `Zombie_Mutant_ Shader Graph.shadergraph`, `material/URP/M_Zombie_Mutant_URP.mat` & `M_Zombie_Mutant_eye_URP.mat`, `prefab/URP/SKM_Zombie_Mutant_URP.prefab` -> `Resources/Enemies/ZombieMutant.prefab`).
  - `FatZombie/` — ArtStore3D Low Poly Fat Zombie pack (`FatZombie.fbx` with `LOD0`/`LOD1`, `Materials/URP/FatZombie_URP.mat`, `Prefab/URP/FatZombie_URP.prefab` -> `Resources/Enemies/FatZombie.prefab`).
- **Currently Empty `_Project/` Folders (0 items):** `Environment/`, `Materials/`, `Prefabs/`, `UI/`, `VFX/`. (`Animations/` is populated on Editor compile by `ManAnimatorSetup`.)

#### `Assets/Conquerror/InteractionSystem/` (Universal Interaction System)
- `Runtime/Core/` — `IInteractable.cs`, `Interactable.cs`, `Interactor.cs` (`CameraRaycast` & `SphereClosestInFront` detection, hold progress, `ItemPickedUp` / `Interacted` events), `KeyRing.cs`
- `Runtime/Interactables/` — `Pickup.cs` (`ItemId`, `KeyRing` integration, `onPickedUp`), `Door.cs`, `SwitchInteractable.cs`
- `Runtime/Input/` & `Runtime/InputSystem/` — `IInteractionInput.cs`, `InteractionInputProvider.cs`, `InteractKey.cs`, `LegacyInteractionInput.cs`, `InputSystemInteractionInput.cs`
- `Runtime/UI/` — `InteractionPromptUI.cs` (auto-builds ScreenSpaceOverlay Canvas with `[E] <prompt>` + optional crosshair & hold ring), `RingSprite.cs`
- `Runtime/Visuals/` — `InteractableHighlight.cs` (`MaterialPropertyBlock` tint on focus)
- `Editor/` — `InteractorEditor.cs`
- `Demo/` & `Documentation/` — `InteractionDemo.unity`, URP demo prefabs/materials (`Crate`, `Door`, `LockedDoor`, `Lamp`, `Lever`, `Npc`, `RedKey`, `Treasure`, `DemoPlayer`), `Documentation.html`

#### `Assets/` Root & Other Third-Party Packs
- `Assets/Adventure_Character/` — Player character pack (`Man_03.prefab` wired into `Resources/Characters/Adventure_Male.prefab`).
- `Assets/InputSystem_Actions.inputactions` — Default Input System asset (`Player` & `UI` action maps; currently unused by custom scripts).
- `Assets/JC_StylizedModularCharacters/` — Modular character pack (URP ranger material referenced by `ManAnimatorSetup`).
- `Assets/LoafbrrAssets/Interiors_A/` — Interior props & ORM Shader Graph pack.
- `Assets/RetroStyleGames/LastGuns/` — Post-apocalyptic `Bike_B` (`P_RSG_Bike_B_Clean_URP.prefab` copied to `Resources/Vehicles/`).
- `Assets/Syringe_With_Water/` — Syringe heal pickup (`Syringe_With_Water.prefab` copied to `Resources/Items/`).
- `Assets/Settings/` — `PC_RPAsset.asset` (optimized: `RequireDepthTexture: 0`, `RequireOpaqueTexture: 0`, `1024` shadow map, `40` shadow distance, `2` cascades), `PC_Renderer.asset` (SSAO disabled for fast FPS), `Mobile_RPAsset.asset`, `Mobile_Renderer.asset`, `DefaultVolumeProfile.asset`, `SampleSceneProfile.asset`, `UniversalRenderPipelineGlobalSettings.asset`.
- `Assets/Kevin Iglesias/Human Animations/` — `Human Basic Motions 2.4 FREE.pdf` (118 clips), Male/Female/Masked Pose FBX clips, `HumanM_Model.fbx`, `HumanF_Model.fbx`, `Avatar Masks/`, `Scripts/SpineProxy.cs`, and `Unity Demo Scenes/`.
- `Assets/ThirdParty/Low Poly Weapons VOL.1/` — Source FBX/prefabs for guns (`Gun_MAT.mat`, `Textures_Guns.png`, `Sample_Scene.unity`).
- `Assets/ThirdParty/MYFG-Weapon Pack Lite/` — Source meshes/materials/textures/`Perfabs/` for melee/bows/shields (`test.unity`).
- `Assets/Flooded_Grounds/` — Environment pack (`Scenes/Scene_A.unity` loaded additively as the game world background, buildings, terrain, props, trees, water; `PostProcessing/Editor/PropertyDrawers/MinDrawer.cs` patched for `UnityEngine.PostProcessing.MinAttribute` disambiguation in Unity 6).
- `Assets/ThirdParty/EasyRoads3D/` & `EasyRoads3D scenes/` — Road-building tool, `Demo Scene.unity`, `SRP Support Packages/`.
- `Assets/_Recovery/` & `Assets/_TerrainAutoUpgrade/` — Unity crash-recovery scenes and terrain layer auto-upgrade assets.

---

## 3. Controls & Gameplay Quick Reference

| Action | Input | Notes / Specs |
| :--- | :--- | :--- |
| **Move (8-Way)** | `WASD` / Arrow Keys | Walk `1.6 m/s`, `Ctrl` Run `3.8 m/s`, `Shift` Sprint `6.2 m/s` (8-way strafe with guns) |
| **Jump / Stand** | `Space` | Jump (`1.2 m`), or stand up from Crouch/Prone; hold in water to float slightly higher |
| **Crouch** | `C` | Collider `1.15 m`, bent knees + camera `1.12 m`, ceiling headroom check; disabled in water |
| **Sleep / Prone** | `X` | Full-body flat ground sleep pose (`0.52 m` collider); rolls to belly crawl (`1.15 m/s`) / prone gun aim on move or aim; disabled in water |
| **Swim** | Automatic in deep water (`>= 0.62 m`) | `1.65 m/s` (`Shift` `2.45 m/s`), surface-only swimming (no diving underwater), forward breaststroke arms + flutter kick, weapons tucked to back |
| **Camera Look / Zoom** | Mouse Move / Scroll Wheel / `Z` | 360° cursor-locked mouse look (`Esc` or `Left Alt` unlocks, `Left Click` re-locks); wall `SphereCast` pull-in; hold `Z` for shoulder ADS zoom (`34°` FOV, tighter gun spread) |
| **Attack / Fire** | `Left Mouse` | Pool-fired bullets aimed at crosshair dot (`150m`) or fast melee slash; `35–48` melee dmg |
| **Heavy / Bash** | `Right Mouse` | Heavy melee cleave (`60–78` dmg) or firearm bash (`35` dmg) |
| **Pick Up / Interact / Mount** | `E` | Conquerror `Interactor` (`SphereClosestInFront`, `2.5 m`). Picks up items, mounts the bike, and dismounts when on the bike |
| **Ride Bike** | `WASD` / `Space` | While mounted: `W`/`S` throttle and reverse, `A`/`D` steer, `Space` brakes. Camera and mouse look are unchanged |
| **Swap Weapons** | `Tab` | Swaps in-hand weapon with holstered weapon on character's back |
| **Drop Weapon** | `Q` | Drops equipped weapon onto exact floor/wood/ground surface below |
| **Pause** | `Esc` | Opens and closes the pause popup (mouse sensitivity, master volume, Restart Match, Main Menu). Audio is muted while paused. |
| **Talk Gesture** | `T` | Upper-body `"Talk"` animation without interrupting locomotion |
| **Use Syringe** | `F` | Heals `10%` of max health per syringe; count decreases by one; does nothing at full health or with none left |

### Weapon Catalog & Proportional Scales (`PlayerWeapons.cs`)
- **Default Spawn Weapon:** `AK74` (`1.20x`, auto, `50` starting bullets)
- **Firearms (each starts with `50` bullets; world pickups grant `+50`):** `M1911` (`1.28x`, semi), `Uzi` (`1.25x`, auto), `M4_8` (`1.22x`, auto), `AK74` (`1.20x`, auto), `Bennelli_M4` (`1.18x`, semi 5-pellet shotgun)
- **Melee:** `Sword01` (`1.0x`), `Axe01` (`1.0x`), `TH_Sword03` (`1.0x`, two-handed)

### Enemy Catalog (`ZombieCatalog` in `ZombieArchetype.cs`)
| Archetype | Resource Prefab | Spawn Weight | HP | Move / Patrol Speed | Chase Range | Damage (% Max HP) | Collider (H × R) |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| **Shirtless Zombie** | `Enemies/ShirtlessZombie` | `3` | `100` | `2.45` / `1.15` | `38 m` | `1.0%` (`1.30s` cd) | `1.85m × 0.35m` |
| **Infected Male** | `Enemies/ZombieMale` | `3` | `100` | `2.20` / `1.10` | `38 m` | `1.0%` (`1.35s` cd) | `1.85m × 0.35m` |
| **Zombie Mutant** | `Enemies/ZombieMutant` | `2` | `180` | `2.60` / `1.25` | `44 m` | `2.0%` (`1.20s` cd) | `2.00m × 0.45m` |
| **Fat Zombie** | `Enemies/FatZombie` | `2` | `220` | `1.65` / `0.85` | `34 m` | `2.5%` (`1.65s` cd) | `1.85m × 0.50m` |

---

## 4. Architecture Notes & Critical Gotchas (Future Reference)

1. **Rig & Script Execution Order (`SpineProxy` vs `HumanController` vs `PlayerWeapons`):**
   - `Human_BasicMotionsDummy_M.prefab` uses `KevinIglesias.SpineProxy` (`order 0`), where `B-spineProxy` is a **sibling** of `B-hips` and copies its world rotation to `B-spine` every `LateUpdate()`.
   - **`HumanController` MUST stay at `[DefaultExecutionOrder(15)]`** (after `SpineProxy`) so rotating `hipsBone` rotates the entire spine, torso, head, and legs together for Sleep (`X`) and Swimming.
   - **`PlayerWeapons` MUST stay at `[DefaultExecutionOrder(25)]`** (after `HumanController`) so `rightHandPropBone` alignment runs after posture rotations.
   - **Unity Left-Hand Rotation Sign (`transform.right` / `+X`):** `+angle` tilts head forward (`+Y -> +Z`) and swings hanging arms backward (`-Y -> -Z`); **`-angle`** tilts torso onto back (`-88°` Sleep) and swings arms **forward** (`-68° .. -142°` Swimming).
2. **`Flooded_Grounds` Loading, Wood Floors & Zero Sky Drops:**
   - `FloodedGroundsBackground` loads `Scene_A.unity` asynchronously, strips `_BLOCKERCUBE` (`DisableRenderer`), removes duplicate `Directional Light`/`AudioListener`/`Camera`, adds `BoxCollider` to uncollided `Floor`/`Wood`/`Deck`/`Bridge`/`Porch` meshes, sets water colliders to `isTrigger = true`, and sets `IsEnvironmentReady = true`.
   - `ZombieSpawner` (animated cap `60`, up to `85`, across the `ZombieCatalog` archetypes, `4` spawns/frame, `5.5m` min spacing, `18–96m` spawn band, `120m` out-of-view culling) waits for `GameLoader` (`BeginGameplaySpawning`) and `IsEnvironmentReady` before spawning on dry land points (`TrySampleDryZombiePoint`, within 1 m of the terrain, never over water). Building-spot spawns were removed.
   - Never use `Terrain.SampleHeight` alone for pickups or `Q` drops inside buildings: always use `col.Raycast` for placement and `FloodedGroundsBackground.SampleSurfaceBelow` for drops, paired with `WeaponPickup.PlaceOnSurface` so weapon mesh bounds hover cleanly above wood planks.
3. **Custom URP Shaders & Performance Stack:**
   - `Shoot/FloodedWaterURP` (`BGR_Water`) and `Shoot/GrassTopWindURP` (`NAT_Grass`) + `WavingGrass.shader` lock terrain/grass roots (`uv.y <= 0.32`) and sway only blade tips.
   - Runtime performance: `PC_Renderer.asset` (`SSAO` disabled), `PC_RPAsset.asset` (`RequireDepthTexture: 0`, `RequireOpaqueTexture: 0`, `1024` 2-cascade `40m` shadows), `targetFrameRate = 60` (`vSyncCount = 1`), `Bullet`/`Spark`/`GameAudio` object pools, `RaycastNonAlloc`/`OverlapSphereNonAlloc`, `AnimatorCullingMode.CullUpdateTransforms`, and `ZombieAI` `60m` IK / `90m` patrol culling.

---

## 5. Current Audit Findings & Remaining Gaps

1. **Unity Editor compile step required after script/shader edits:** Opening Unity (`6000.3.30f1`) compiles new scripts/shaders and triggers `ManAnimatorSetup` (`[InitializeOnLoad]`). Confirm zero console errors after import/compile.
2. **No `Attack01.fbx` clip:** `ManAnimatorSetup.cs` checks for `Assets/_Project/Resources/Animations/Male/Attack01.fbx`. Until added, melee attacks are driven procedurally via Humanoid IK (`PlayerWeapons`).
3. **Built-in shaders on remaining unused third-party assets:** `ManAnimatorSetup` upgrades the 8 active weapon materials and `Assets/Flooded_Grounds/` materials at runtime/editor; any unused props in `MYFG-Weapon Pack Lite` or `EasyRoads3D` still need URP conversion before use.
4. **Empty `_Project` folders:** `Environment/`, `Materials/`, `Prefabs/`, `UI/`, `VFX/` are currently unused (`Animations/` and `Resources/Enemies/` are populated on compile by `ManAnimatorSetup` & `EnemySetup`; `Audio/` is unused at `_Project/` root while recorded clips live in `Resources/Audio/` alongside procedural synthesis in `GameAudio.cs`).
5. **Cleanup & input wiring:** `_to_delete/` still exists at project root; `InputSystem_Actions.inputactions` is not yet mapped into `HumanController` / `PlayerWeapons`.
6. **Motorcycle riding is untested and visual sitting is missing:** the rider stands at a seat point on the bike, with no sitting animation. Confirm that the bike prefab has `BicycleVehicle` and its wheel references, and that it drives on the terrain, in Play Mode.
7. **Syringe placement is untested in Play Mode:** `SyringePickup` placement uses the same spots as weapons. Confirm that the syringes sit on the floor and that `F` heals in the Console and HUD.

---

## 6. Check Everything Every Update (Verification Checklist)

Run through this checklist after **every** code, asset, scene, or package update:

### A. Project & Build Health
- [ ] Open Unity (`6000.3.30f1`) and confirm **zero** Console compiler errors or missing script references.
- [ ] Verify `ProjectSettings/EditorBuildSettings.asset` lists all intended playable scenes in the correct order.
- [ ] Verify `Packages/manifest.json` has no unintended package changes or broken preview dependencies.
- [ ] Check `.plastic/plastic.changes` / `ignore.conf` so `Library/`, `Logs/`, `Temp/`, `UserSettings/`, and `*.csproj` are not tracked.

### B. Rendering & Materials (URP `17.3.0`)
- [ ] Confirm `ProjectSettings/GraphicsSettings.asset` points to the active URP asset (`Assets/Settings/PC_RPAsset.asset`).
- [ ] Enter Play Mode and inspect **player, all 8 weapons, zombies, and environment** — verify no pink/magenta materials:
  - Weapons (`Low Poly Weapons VOL.1` & `MYFG-Weapon Pack Lite`) upgraded to URP Lit if needed.
  - Zombies use `*_URP` prefabs/materials (`ShirtlessZombie_FREE_URP`, `ZombieMale_AAB_URP`, `SKM_Zombie_Mutant_URP`, `FatZombie_URP`) rather than Built-in prefabs.
  - If using EasyRoads3D in scenes, confirm matching URP support package (`EasyRoads3D/SRP Support Packages/`) is imported.

### C. Character, Stance, Animator & Camera (`SampleScene.unity`)
- [ ] Verify `Assets/_Project/Animations/Man.controller` has `MoveX`/`MoveZ` `FreeformDirectional2D` `Locomotion` and is assigned to `Adventure_Male.prefab` with `applyRootMotion = false` (or run **`Tools > Setup Man Animator`**).
- [ ] Playtest stance, camera, water, and all movements:
  - [ ] Character spawns in normal standing `HumanM@Idle01` pose with **`AK74` equipped as default weapon** (`Sword01` available as a pickup).
  - [ ] Walk (`WASD`/Arrows), Run (`Ctrl`), and Sprint (`Shift`) move smoothly in all 8 directions (including strafe & backward when aiming guns), and running/sprinting with a gun keeps hands and weapon pointed cleanly **forward** with natural arm stride.
  - [ ] **`C` (Crouch)** bends knees and lowers pelvis (`ApplyCrouchPose`), collider (`1.15m`), and camera smoothly; **`X` (Sleep / Prone)** lays full torso, head, and legs flat down along the floor (`0.52m`), or rolls onto belly crawl/aiming when moving or holding a firearm.
  - [ ] **Swimming & Realistic Water:** Walking into deep water (`>= 0.62m`) automatically switches to surface-only Swimming (`1.65 m/s`, Shift `2.45 m/s`) with head above waterline (cannot dive or crouch/prone underwater, and terrain edges clamp cleanly at `2.0m` margin without falling below terrain/water), arms reaching forward in breaststroke sweeps, surface flutter kicks, splashes, and animated Fresnel ripples.
  - [ ] **Grass & Land Wind:** Terrain/land and grass roots stay stationary while only the upper grass blade tips sway in the wind.
  - [ ] `Space` triggers `JumpBegin` -> `Fall` -> `Land` cleanly (or stands from Crouch/Prone); `T` plays `Talk` on upper body without freezing locomotion.
  - [ ] Mouse look orbits `ThirdPersonCamera` 360° smoothly (cursor locked during Play; `Escape`/`Left Alt` unlocks, `Left Click` re-locks), camera pulls in near walls (`SphereCast`), and Scroll wheel zooms smoothly.
  - [ ] Performance & Lighting: smooth frame rate (`targetFrameRate = 60`, SSAO disabled, single directional light, fog, terrain LOD), zero invisible `_BLOCKERCUBE` barriers stopping travel, syringes spawn on the map, `E` picks one up, `F` heals 10% and lowers the count, and reaching zero health shows `GAME OVER` and restarts the scene.

### D. Conquerror Universal Interaction System, Pickups, Buildings & Audio
- [ ] Verify `Man` has `CharacterController`, `KeyRing`, `Interactor` (`SphereClosestInFront`, `InteractKey.E`), `HumanController`, and `PlayerWeapons`.
- [ ] Verify every entry in `PickupSpawner.PickupWeaponNames` matches an existing prefab in `Assets/_Project/Resources/Weapons/`.
- [ ] Playtest picking up, buildings, combat, zombies, and audio:
  - [ ] **`48` Weapon & `48` Syringe Pickups Scene-Wide:** Weapons and syringes are placed on top of wood floors, porches, buildings (`BrickHouse`, `Villa`, `Cabin`, `Church`, `IndBuilding`), and open ground spots throughout the entire map (`PlaceOnSurface`), remaining clearly visible on top of wood planks when spawned or dropped (`Q`).
  - [ ] Picking up a second weapon holsters the previous weapon onto the character's back, and pressing **`Tab`** swaps weapons with a swap sound effect.
  - [ ] Pressing/holding **Left Mouse** fires pooled metallic bullets 360° with weapon-specific gunshot & bullet impact sounds, and swings melee cleanly (`Sword01`, `Axe01`, `TH_Sword03`) with whoosh & slash hit sounds.
  - [ ] **Right Click** performs heavy cleave with melee or gun bash with firearms.
  - [ ] **`75` Pre-Grounded Horde Zombies Across All 4 Archetypes:** `ShirtlessZombie`, `ZombieMale`, `ZombieMutant`, and `FatZombie` spawn grounded on dry terrain and low porches across Flooded Grounds (`18–96m` band, `5.5m` spacing, never falling from the sky), patrol within `90m`, chase `"Man"`, play groans/attack snarls/hit grunts/death rattles, flash red on damage (URP Lit materials), avoid deep water, collapse on death, and respawn after `2.5s`.
  - [ ] Pressing `Q` drops the active weapon in front of the player as an interactable pickup and clears `Holding`/`HoldingTwoHanded` (or leaves the back weapon available).
  - [ ] `Flooded_Grounds/Scenes/Scene_A.unity` loads cleanly as the background in `SampleScene.unity` with URP terrain/materials (no pink shaders, no legacy Input exceptions) and places `"Man"`, weapons, and zombies on dry terrain.
  - [ ] Center-screen shooting target dot (`ShootingCrosshairUI`) is visible, turns red over zombies, and bullets land where the dot aims.
  - [ ] No cast shadows appear on the ground under the character, weapons, zombies, environment, or bullets.
  - [ ] Generic `Conquerror.Interaction.Pickup` items (e.g., `RedKey`, `Treasure`) can also be picked up with `E`, stored in `KeyRing` / `PlayerWeapons.CollectedItems`, and auto-equipped if their `itemId` matches a weapon prefab.
  - [ ] Pause popup: `Esc` opens and closes it, the `X` button closes it, audio is muted while paused, and the background is a plain dark rectangle. Loader: a stalled load restarts after 120 s. Zombies: none spawn over or on water, on roofs or bridges, or while the player is swimming.
  - [ ] Opening `Assets/Conquerror/InteractionSystem/Demo/InteractionDemo.unity` still uses `DemoPlayer` without `CharacterSpawner` spawning a duplicate `"Man"`.

### E. Scenes, Folder Hygiene & Documentation
- [ ] Remove `_to_delete/` once confirmed no scenes or assets reference Banana Man / `TutorialInfo`.
- [ ] Confirm new assets are placed in the right `Assets/_Project/` subfolders (`Animations`, `Audio`, `Characters`, `Environment`, `Materials`, `Prefabs`, `Resources`, `Scenes`, `Scripts`, `UI`, `VFX`).
- [ ] Update this `README.md` whenever you add/remove scripts, shaders, scenes, prefabs, packages, controls, or resolve items in Section 5.
