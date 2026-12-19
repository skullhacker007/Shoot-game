# CLAUDE.md — Shoot (Unity project)

Guidance for Claude when working in this repo. The full project map, controls, weapon table, and per-update checklist are in `README.md`. Read it before larger changes, and update it in the same change whenever you add or remove scripts, shaders, scenes, prefabs, packages, or controls.

## Project basics
- Unity `6000.3.30f1`, URP `17.3.0`, New Input System `1.20.1`, TextMeshPro via uGUI `2.0.0`.
- Main scene: `Assets/_Project/Scenes/SampleScene.unity`. The game world is `Assets/Flooded_Grounds/Scenes/Scene_A.unity`, which `FloodedGroundsBackground` loads additively at runtime.
- Version control is Unity Version Control (Plastic SCM). Ignored paths (from `ignore.conf`): `Library/`, `Logs/`, `Temp/`, `UserSettings/`, `Build/`, `Obj/`, `*.csproj`, `*.sln`, `*.slnx`, `*.user`, `*.pdb`, `*.private`.
- `.vscode/settings.json` hides the generated folders and sets `dotnet.defaultSolution` to `Shoot.slnx`.

## Code map
All project-authored C# lives in three places: `Assets/_Project/`, `Assets/Conquerror/`, and a few small legacy scripts in `Assets/Flooded_Grounds/Scripts/`. The rest is third-party and listed under "Third-party code" below.

- **`Assets/_Project/Scripts/`** (gameplay, compiled into `Shoot.Runtime.asmdef`; editor tools in `Editor/Shoot.Editor.asmdef`):
Scripts are grouped by folder: `Core/` (spawner, loader, health), `Player/` (controller, weapons, inventory, controls), `Camera/`, `UI/` (crosshair, HUD), `Combat/` (bullets, zombies), `World/` (environment), `Pickups/`, `Vehicles/`, `Audio/`, and `Editor/`. Moving a script keeps its `.meta` (GUID) with it, so references in scenes and prefabs survive.
- **`Core/CharacterSpawner.cs`**: a static class, not a MonoBehaviour. It spawns the player and runs the gameplay start gate. It runs on `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)]`. The world, pickups, and UI are delegated to `WorldBootstrap`, `PickupSpawner`, and `HudBootstrap`. See "Runtime flow".
- **`FloodedGroundsBackground.cs`**: MonoBehaviour that loads and cleans up `Scene_A`, sets the world look, caches spawn spots, places pickups, and exposes the world queries (`SampleSurfaceBelow`, `IsDeepWaterAt`, `TrySampleDryZombiePoint`, `TryFindDryGroundPoint`, `SampleGroundPosition`). It also owns the static `IsEnvironmentReady`, `HasWater`, and `WaterLevelY` (default 15.6).
- **`ZombieSpawner.cs`**: spawns zombies from pooled prefabs. The animated cap is `baseMaxAnimatedZombies` (60), rising by 4 per wave up to `hardMaxAnimatedZombies` (85). Spawns are 18–96 m from the player and on dry land only: within 1 m of the terrain, never over or on water. Nothing spawns while the player is in water. A death schedules a respawn after `respawnDelay` (2.5 s). Prefabs come from `Resources/Enemies/`.
- **`Core/GameLoader.cs`**: runs the loading pipeline. A stall watchdog restarts the load if no progress is made for 120 s (up to 3 retries, counted across restarts). A load step that throws is logged and then stalls, so the watchdog takes over. The watchdog stops once gameplay starts.
- **`HumanController.cs`**: `[DefaultExecutionOrder(15)]`. The player's locomotion, stances, water, and posing. Details in "Gameplay values".
- **`PlayerWeapons.cs`**: `[DefaultExecutionOrder(25)]`, requires `Interactor`. Two slots (in hand and on back), firing, melee, IK, and drop. It listens to `Interactor.ItemPickedUp`.
- **`ThirdPersonCamera.cs`**: a follow camera with mouse-look orbit, wall SphereCast, and scroll zoom. Holding `Z` zooms in: the FOV drops to 34°, the camera moves to 2.4 m with a 0.7 m shoulder offset, and mouse look slows to 0.55×. It exposes `IsZoomed`, which `PlayerWeapons` reads to cut firearm spread to 35%. It locks the cursor on Start.
- **`ShootingCrosshairUI.cs`**: builds a center dot on a ScreenSpaceOverlay canvas (sorting 105). It turns red when `GetAimTargetPoint` reports an enemy, checked every 0.05 s, and pulses on each shot.
- **`Health.cs`**: shared health for the player and zombies. It has regen, a red hit tint via `MaterialPropertyBlock`, `HealthChanged` and `Died` events, and two recovery modes: `respawnOnDeath` and `healInPlaceOnZero`.
- **`Bullet.cs`**: a static pooled projectile with a swept raycast. It also pools muzzle flash and impact sparks through a private `PooledSpark` component. Any hit on a `ZombieAI` uses the flesh impact sound, even when the zombie is already dead.
- **`Pickups/WeaponPickup.cs`**: inherits from `WorldPickup`, which inherits from Conquerror `Interactable`. It has a 0.72 m trigger sphere, spins at 60°/s, and bobs by 0.055 m. Pressing the interact key calls `PlayerWeapons.CollectWeaponPickup` and destroys the pickup.
- **`ZombieAI.cs`**: a chaser that uses `CharacterController` and Humanoid IK. See "Gameplay values".
- **`GameAudio.cs`**: a static class that synthesizes every sound effect at runtime (22050 Hz). The empty-magazine trigger click is silent (`PlayEmptyClick` is a no-op). Swim strokes are a soft floating-water wash that plays only while the player moves. Gunshots are layered per weapon (`GunProfile`: high-passed crack, a 4 ms mechanical click, a pitch-swept body thump, a low-passed blast, plus a two-tap slap-back echo). Zombie vocals use a sawtooth glottal source with three resonant formants (`VoiceProfile`), vibrato, jitter, breath and rasp. Each clip is normalized. It plays through a ring of 18 spatial `AudioSource`s on a `DontDestroyOnLoad` host.

- **`Player/PlayerControls.cs`**: static helper that toggles on-foot controls (`HumanController`, `PlayerWeapons`), interaction (`Interactor`) and the `CharacterController`, and teleports the character. Use it instead of toggling components directly.
- **`Player/PlayerInventory.cs`**: syringe count. `F` heals 10% of max health per syringe and lowers the count by one.
- **`UI/PlayerHUD.cs`**: runtime-built overlay with health %, syringe count and the GAME OVER screen. On death it disables on-foot controls and interaction, then reloads the scene after 3 s. The pause popup (`ESC`) is a 440×364 card with an `X` close button, mouse sensitivity and master volume sliders, and Restart Match and Main Menu buttons. It sits over a plain dark rectangle. `AudioListener.pause` mutes audio while paused.
- **`Pickups/SyringePickup.cs`**: `Interactable` that loads `Resources/Items/Syringe_With_Water` and adds one syringe on `E`.
- **`Vehicles/MotorcycleInteractable.cs`**: makes the Last Guns `Bike_B` (`Resources/Vehicles/P_RSG_Bike_B_Clean_URP`, pack script `Gadd420.BicycleVehicle`) rideable. `E` mounts or dismounts. While ridden, WASD drives and Space brakes. Parked (kinematic) otherwise. Does not use the pack's camera or vehicle selector.
- **`Pickups/WorldPickup.cs`**: abstract base for weapon and syringe pickups. It owns the trigger collider, resting on a surface using renderer bounds (`PlaceOnSurface`), and the spin and bob motion. Subclasses set `RestClearance`, `MinClearanceBelowPivot`, and `BobAmplitude`.
- **`Pickups/PickupSpawner.cs`**: static class that scatters the scene-wide weapon and syringe pickups (`SpawnAll`) and exposes `PickupWeaponNames` for preloading.
- **`UI/HudBootstrap.cs`**: static class that ensures the interaction prompt, shooting crosshair, and `PlayerHUD` exist and binds the HUD to the character (`EnsureAll`).
- **`World/WorldBootstrap.cs`**: static class that turns off shadows, guarantees a ground plane, and creates the `ZombieSpawner` and `FloodedGroundsBackground` when they are missing.

### `Assets/_Project/Scripts/Editor/ManAnimatorSetup.cs` (`#if UNITY_EDITOR`)
- **`Editor/ResourceCopySetup.cs`**: copies the syringe and bike prefabs into `Assets/_Project/Resources/` on editor load. Also `Tools > Setup Pickup and Vehicle Resources`.
- `[InitializeOnLoad]`. Its `EditorApplication.delayCall` runs `NeedsSetup()` on editor load. If setup is needed, it runs `Setup()`, which is also exposed as `Tools > Setup Man Animator`.
- `Setup()` upgrades weapon and `Flooded_Grounds` materials to URP Lit (skipping `ATM_` and URP/Skybox/Particle/Hidden shaders). It adds `Scene_A` to build settings, builds `Animations/Man.controller` and `Zombie.controller`, and sets the player prefab (`Health` 100, `healInPlaceOnZero` false, `Interactor` as below).
- **Enemy prefabs**: `EnemySetup.cs` builds 4 zombie prefabs (`ShirtlessZombie`, `ZombieMale`, `ZombieMutant`, `FatZombie`) into `Resources/Enemies/` from `ZombieCatalog` (`Resources/Config/ZombieCatalog`). Player prefab is `Characters/Adventure_Male` (fallback `Characters/Human_BasicMotionsDummy_M`).
- Clip sources: `Resources/Animations/Male/` (idle, walk, run, sprint, `Attack01` optional) and `Kevin Iglesias/Human Animations/…` for the directional walk and run sets, jump, fall, land, talk, and the hand-grip pose. Avatar masks come from `Kevin Iglesias/…/Avatar Masks/`.

### `Assets/_Project/Shaders/`
- **`FloodedWaterURP.shader`** (`Shoot/FloodedWaterURP`): transparent, Cull Back, ZWrite Off. Two scrolling ripple normal maps, a gentle vertex swell, Schlick Fresnel blending sky and body color, and a sun specular term. Alpha goes from shallow to deep color.
- **`GrassTopWindURP.shader`** (`Shoot/GrassTopWindURP`): alpha-cutout, Cull Off, with instancing. Vertices sway with a `smoothstep(0.32, 0.96, uv.y)` height mask, squared, so roots stay fixed and only the tips move. It has base map, tint, cutoff, and wind controls.

### `Assets/_Project/Resources/`
- `Characters/Human_BasicMotionsDummy_M.prefab`: the player (`Man`).
- `Animations/Male/`: five locomotion clips (idle, walk, run, sprint, jump).
- `Weapons/`: 8 pickup prefabs (AK74, Axe01, Bennelli_M4, M1911, M4_8, Sword01, TH_Sword03, Uzi).
- `Enemies/`: generated copies of the zombie prefabs. Don't hand-edit them. Change the sources and re-run the setup.

### `Assets/Conquerror/InteractionSystem/` (the interaction framework, namespace `Conquerror.Interaction`)
Four asmdefs:
- `Conquerror.Interaction` (runtime, no references).
- `Conquerror.Interaction.UI` (refs UnityEngine.UI and Unity.TextMeshPro).
- `Conquerror.Interaction.InputSystem` (define constraint `ENABLE_INPUT_SYSTEM`).
- `Conquerror.Interaction.Editor` (Editor only).

Runtime pieces:
- **`Core/Interactor.cs`**: the player-side detector. Two modes: `CameraRaycast` (raycast from the view camera) and `SphereClosestInFront` (overlap sphere with a view-angle cone, optional line of sight). It handles hold-to-interact timing, fires `FocusChanged`, `Interacted`, `InteractFailed`, `HoldProgressChanged`, and `ItemPickedUp` events, and auto-adds a `KeyRing` on Awake if none exists.
- **`Core/Interactable.cs`**: the base class. Serialized fields: `prompt`, `lockedPrompt`, `focusPoint`, `maxDistance`, `holdDuration`, `oneShot`, `cooldown`, `requiredKeyId`, `consumeKey`. It has `UnityEvent`s and C# events, and subclasses override `HandleInteract`. Key checks go through `KeyRing`.
- **`Core/IInteractable.cs`**, **`Core/KeyRing.cs`**: the interface, and a HashSet-backed key store with `Add`, `Remove`, `Has`, `GiveKey`, `Clear`.
- **`Interactables/Pickup.cs`**: adds its `itemId` to `KeyRing` (if `grantAsKey`), raises `onPickedUp`, calls `Interactor.RaiseItemPickedUp`, then destroys itself or deactivates. `PlayerWeapons` equips it if the id matches a weapon prefab.
- **`Interactables/Door.cs`**: rotate or slide between closed and open. Lerps with `SmoothStep` over `duration`.
- **`Interactables/SwitchInteractable.cs`**: toggle, or momentary with a timed release. It rotates a handle between two Euler angles.
- **`Input/`**: `IInteractionInput`, `InteractKey` (E, F, G, Q, R, T, X, Space, Enter, MouseLeft, MouseRight), `InteractionInputProvider` (loads the Input System backend by reflection, falls back to the legacy Input Manager, or lets you call `SetInput`), `LegacyInteractionInput`.
- **`InputSystem/InputSystemInteractionInput.cs`**: reads the chosen key, and also the gamepad West button.
- **`UI/InteractionPromptUI.cs`**: builds a prompt label, a hold-progress ring, and a crosshair dot on a canvas (sorting 100) if no `label` is set. `UI/RingSprite.cs` generates the ring texture.
- **`Visuals/InteractableHighlight.cs`**: tints the renderers with `MaterialPropertyBlock` on focus. `WeaponPickup` gets this component automatically.
- **`Editor/InteractorEditor.cs`**: custom inspector. It shows the detection fields for the current mode, plus live focus and hold progress in play mode.
- **`Documentation/Documentation.html`**: the package's own docs (quick start, components, programmer API, troubleshooting). Only the first 150 lines were read.

Demo code, not used by SampleScene: `Demo/Scripts/DemoFirstPersonController.cs` (legacy-or-new input, WASD plus mouse look, gravity), `DemoNpc.cs`, `DemoLamp.cs`, `DemoToast.cs`. `Demo/InteractionDemo.unity` uses its own `DemoPlayer`, and `CharacterSpawner` skips spawning when a `HumanController` or `Interactor` already exists.

### `Assets/Flooded_Grounds/Scripts/` (legacy scripts from the environment pack)
- **`WaterFloat.cs`**: on Update, lifts the transform's Y to `WaterHeight` (default 15.5) if it is below. `FloodedGroundsBackground.RegisterWaterSurface` reads this value.
- **`DisableRenderer.cs`**: hides its renderer on Start. These are the blocker cubes, and `FloodedGroundsBackground` deletes them at runtime.
- **`FPSDisplay.cs`**: an OnGUI FPS overlay. It is stripped from `Scene_A` at runtime.
- **`FPSController/CharController_Motor.cs`**: an old FPS controller that uses the legacy `Input.GetAxis`. It is stripped at runtime. Don't re-add it, because it would throw when the project uses only the new Input System.

## Runtime flow
1. **`CharacterSpawner`** runs after the scene loads. It skips if a `HumanController` or `Interactor` already exists, or if the active scene is `Scene_A`. Otherwise it:
   - sets `Application.targetFrameRate = 60` and `QualitySettings.vSyncCount = 1`;
   - turns off shadows on all lights;
   - adds a `RuntimeGround` plane if nothing is under the origin;
   - instantiates `Characters/Human_BasicMotionsDummy_M` as `Man`, with `KeyRing`, `Interactor` (`SphereClosestInFront`, 2.5 m), `Health` (100 HP, no regen, zero = game over), `PlayerInventory`, `HumanController`, and `PlayerWeapons` added if missing;
   - adds the `InteractionPromptUI`, hides its default dot, and adds `ShootingCrosshairUI`;
   - attaches `ThirdPersonCamera` to `Camera.main`;
   - `PickupSpawner.SpawnAll` places 48 weapon and 48 syringe pickups on rings around the origin. `WorldBootstrap` adds `ZombieSpawner` and, only if the active scene is `SampleScene.unity`, `FloodedGroundsBackground`;
   - equips `DefaultWeapon` (`AK74`) if the player has nothing. `Sword01` is now only a pickup.
2. **`FloodedGroundsBackground.Start`** loads `Scene_A` additively. Then:
   - it strips the legacy objects (`CharController_Motor`, cameras, `AudioListener`s, `FPSDisplay`, PostProcessing, `DisableRenderer` blockers) and turns off the duplicate directional lights (so `SampleScene`'s light is the only directional light). It also takes the spawn origin from `CharController_Motor` (default 115, 20, 115);
   - it sets exponential-squared fog (density 0.0038) and trilight ambient, and sets terrain distances and tree LOD;
   - it swaps every water renderer's material to `FloodedWaterURP` and sets its colliders to triggers, and swaps grass with `GrassTopWindURP`;
   - it converts other `Standard` materials to URP Lit at runtime;
   - it adds `BoxCollider`s to wood, floor, deck, dock, bridge, porch, platform, stairs and roof meshes ≥0.8 m wide that lack a collider;
   - it caches `BuildingSpots` (prioritized wood floors, 7 m spacing; other buildings, 8 m) and `OpenGroundSpots` (18 m terrain grid with ±6 m jitter);
   - it moves the player to a dry spot, sets the player's spawn point, and points the camera at the player;
   - it places all `WeaponPickup`s (68% on buildings, the rest on open ground);
   - it destroys `RuntimeGround`, sets `IsEnvironmentReady = true`, and, only when `GameLoader` is not managing the load, calls `ZombieSpawner.BeginGameplaySpawning`.
3. **`ZombieSpawner.Update`** spawns only after `BeginGameplaySpawning` has run (from `CharacterSpawner.StartGameplay` at the end of `GameLoader`, or from step 2 outside the loader) and `FloodedGroundsBackground.IsEnvironmentReady` is true. It skips frames while the player is in water, and retries every 0.25 s when a frame places nothing.

## Gameplay values (confirm in code before changing)
- **Player movement** (`HumanController`): walk 1.6, run 3.8 (Ctrl), sprint 6.2 (Shift, standing only), crouch 2.0 / crouch-run 2.9, prone 1.15, swim 1.65 / fast swim 2.45 m/s. Turn speed 640°/s (1080° while aiming). Jump height 1.2 m, gravity −18.
- **Stances**: `C` toggles crouch and `X` toggles prone. Space stands up from either, or jumps when standing. `T` plays a talk trigger on the upper body.
- **Collider height**: standing 1.8, crouch 1.15, prone 0.52, swim 1.05. Radius 0.3 (0.26 prone).
- **Water**: deep water is detected by `FloodedGroundsBackground.IsDeepWaterAt`, which checks water bounds, then ground below. Swimming holds the body at the surface (`Space` raises, `C` dives).
- **Player health**: 100 HP (100%). No regeneration. `Health.Heal(amount)` restores health up to max. At zero, `PlayerHUD` shows GAME OVER, disables on-foot controls and interaction, and reloads the scene after 3 s.
- **Zombie health**: 100 HP, no respawn. On death it rotates to −85° over about 0.33 s, then is destroyed after 3 s.
- **Zombie AI** (`ZombieAI`): chases within 38 m at 2.2 m/s, patrols at 1.1 m/s within 65 m of the player (roaming ±6.5 m from its home point, re-picked every 3–6.5 s). Attacks within 1.75 m for 1% of the target's max health (applied at the 0.22 s mark), with a 1.35 s cooldown. Groans every 4.5–10.5 s while chasing. Won't enter deep water, and won't chase while the player is in deep water. IK is skipped beyond 60 m.
- **Firearms** (`PlayerWeapons`, damage / fire interval / pellets / spread°): `M1911` 30 / 0.20 s / 1 / 0.7, semi. `Uzi` 20 / 0.075 / 1 / 1.6, auto. `AK74` 26 / 0.10 / 1 / 0.9, auto. `M4_8` 25 / 0.09 / 1 / 0.8, auto. `Bennelli_M4` 18 × 5 pellets / 0.60 / 3.2, semi. Each is pooled as a `Bullet` at 85 m/s with a 1.8 s lifetime.
- **Melee** (light / heavy damage, range): `Sword01` 35 / 60, 2.3 m. `Axe01` 40 / 68, 2.2 m. `TH_Sword03` 48 / 78, 2.7 m, two-handed. Unarmed 20 / 30 (1.8 m). Firearm bash 35 (2.0 m).
- **Melee hit**: a sphere overlap placed 0.45 × range ahead, applied at 42% of the swing. Light swings last 0.28 s, heavy 0.28 s (firearm bash) or 0.36 s.
- **Magazine & reload** (`PlayerWeapons.cs`, `WeaponConfig.cs`): firearms track magazine and reserve ammo (`R` / gamepad West reloads; empty mag auto-reloads when reserve > 0). Default starting ammo is `50`.
- **Bullets**: 85 m/s, 1.8 s lifetime. Swept raycast, ignores the shooter's hierarchy. Hits call `Health.TakeDamage` and push rigidbodies with 6 N·s impulses. Aim comes from a center-screen ray, up to 150 m.
- **Camera** (`ThirdPersonCamera`): distance 4.6, range 2.2–9 (scroll zoom step 0.5), pitch clamped −35…65°, mouse sensitivity 0.16, follow smoothing 22, shoulder offset 0.42 m. Hold `Z`: FOV 34°, distance 2.4, shoulder 0.7, look ×0.55, blend speed 10. Height follows `HumanController.CameraFocusHeight` (1.48 standing, 0.98 crouch, 0.48 prone, 1.22 swim). `Esc` or Left Alt toggles the cursor, and Left Click re-locks it.
- **Interaction**: `E` picks up items and mounts or dismounts the bike, within 2.5 m of the sphere in front of the player (view angle 140°, no line-of-sight check). `Tab` swaps the held weapon with the back-holstered one. `Q` drops the held weapon onto the surface 1.15 m ahead.
- **Equip rule** (`PlayerWeapons.Equip`): if the back slot is empty, the held weapon moves to the back. Otherwise the held weapon is dropped and the new one is equipped.

## Rules that must not break
- **Script execution order**: `HumanController` is `[DefaultExecutionOrder(15)]` and must run after `KevinIglesias.SpineProxy`. `PlayerWeapons` is `[DefaultExecutionOrder(25)]` and must run after `HumanController`. Changing these breaks sleep, swim, and hand alignment.
- **Placement**: floors, porches, decks and buildings need raycasts. Use `FloodedGroundsBackground.SampleSurfaceBelow` together with `WeaponPickup.PlaceOnSurface`. `SampleGroundPosition` and `SampleTerrainHeightOnly` return terrain height only, so they are wrong for floors.
- **Zombies** spawn only through the ready-gated path above, at dry land points from `TrySampleDryZombiePoint`, never over water. Never spawn them in the sky.
- **Water**: use `IsDeepWaterAt` for deep-water checks. Water colliders are triggers. Water objects also need `WaterFloat` if they should stay at `WaterLevelY`.
- **Performance pattern**: keep the pools (`Bullet`'s bullet and spark pools, the 18-source `GameAudio` ring), `RaycastNonAlloc` and `OverlapSphereNonAlloc`, shadows off, and the `ZombieAI` IK cutoff beyond 60 m.
- **Shaders**: grass and water use `Shoot/GrassTopWindURP` and `Shoot/FloodedWaterURP`. Don't swap them for built-in shaders.
- **Sound** is synthesized by `GameAudio.cs`. Don't add audio files unless the user asks.
- **Legacy scripts** (`CharController_Motor`, `FPSDisplay`, `DisableRenderer`): leave them alone. Runtime stripping depends on their names.

## Third-party code (read at the file-listing level only)
- `Assets/Flooded_Grounds/PostProcessing/` is a full post-processing stack (`PostProcessingBehaviour`, models, components, editor monitors). Not read in detail.
- `Assets/Flooded_Grounds/PostProcessing/Editor/PropertyDrawers/MinDrawer.cs` was patched for Unity 6 (README). Keep the patch.
- `Assets/Flooded_Grounds/Content/Shaders/FG_*.shader` (PBR_TopBlend, PBR_Water, Skybox_Rotating, Triplanar_BumpSpec), `Resources/TreeCreator/*`, and `Resources/WavingGrass.shader`. Not read. `FG_PBR_Water` is the built-in pipeline water that `FloodedGroundsBackground` replaces at runtime.
- `Assets/Kevin Iglesias/Human Animations/`: the Human Basic Motions pack. `Scripts/SpineProxy.cs` is project-relevant (it copies `B-spineProxy` rotation to `B-spine` in LateUpdate). `Unity Demo Scenes/Human Basic Motions/Script/HumanBasicMotionsDemo.cs` is demo-only (header read; the rest not read). Its shader is `HumanBasicMotionsScene.shader`.
- `Assets/ThirdParty/EasyRoads3D/` (road tool, with `ER Road`, `ER Road Transparency`, and `ER Surface` shaders), `Low Poly Weapons VOL.1/`, and `MYFG-Weapon Pack Lite/`. Assets only, no project scripts.
- `Assets/_Project/Characters/ShirtlessZombieFree/Scripts/FreeZombie_EyesGlow.cs`: an editor helper that toggles `_EMISSION` on `BodyMaterials[0]` from `OnValidate`. It throws if that array is empty.
- `Assets/_Project/Characters/ZombieMale_AAB/Shaders/Standard_SNP_DoubleSided_AAB.shader`: a double-sided copy of Unity's built-in Standard shader (only the header was read). Used by the built-in zombie prefabs, which the setup replaces with the URP ones.
- `Library/PackageCache/` holds Unity packages (URP, Input System, uGUI, AI, Timeline, and so on). Not project code.

## Known quirks (worth knowing before debugging)
- `_to_delete/` sits at the project root, outside `Assets/`. Unity doesn't compile it. It still contains `BananaManController.cs` and a plugin copy.
- `PlayerWeapons.HandleCombatInput` has an operator-precedence quirk: `mouse == null || Cursor.lockState != Locked && leftPressed` returns early when the cursor is unlocked and Left Click is pressed. That is intended, because the same click re-locks the cursor. Keep it in mind when touching input.
- `ZombieSpawner.Start` does nothing if the environment isn't ready yet. Its spawning depends on the call from `FloodedGroundsBackground.ApplyEnvironmentSpawn`.
- `WaterFloat.WaterHeight` defaults to 15.5, while `FloodedGroundsBackground.WaterLevelY` defaults to 15.6, and the value is overwritten at runtime from the first large water renderer.

## Working notes
- Scripts use `///` XML summaries, `[SerializeField] private` fields with `[Header]` and `[Tooltip]`, and `static readonly` animator hashes. Follow that style.
- Unity compiles on import. After script, shader, or scene edits, the user should check the Console for zero errors. Say so when you can't verify it yourself.
- `Resources/Animations/Male/Attack01.fbx` is optional. If it is absent, melee uses procedural IK only.
