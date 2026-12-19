using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Centralized Input System action map used across player movement, combat, camera, inventory,
/// and pause/menu flows. Replaces scattered direct Keyboard.current/Mouse.current polling so
/// keyboard, mouse, and gamepad bindings work uniformly.
/// </summary>
public static class GameInput
{
    private static InputActionAsset asset;
    private static InputActionMap playerMap;

    private static InputAction moveAction;
    private static InputAction lookAction;
    private static InputAction scrollAction;
    private static InputAction jumpAction;
    private static InputAction sprintAction;
    private static InputAction walkRunToggleAction;
    private static InputAction crouchAction;
    private static InputAction proneAction;
    private static InputAction fireAction;
    private static InputAction heavyAttackAction;
    private static InputAction reloadAction;
    private static InputAction zoomAction;
    private static InputAction swapWeaponAction;
    private static InputAction dropWeaponAction;
    private static InputAction healAction;
    private static InputAction talkAction;
    private static InputAction pauseAction;
    private static InputAction toggleCursorAction;
    private static InputAction confirmAction;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Dispose();
    }

    public static void EnsureInitialized()
    {
        if (asset != null)
        {
            return;
        }

        asset = ScriptableObject.CreateInstance<InputActionAsset>();
        asset.name = "ZombieHunterInputActions";
        playerMap = asset.AddActionMap("Player");

        moveAction = playerMap.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/upArrow")
            .With("Down", "<Keyboard>/downArrow")
            .With("Left", "<Keyboard>/leftArrow")
            .With("Right", "<Keyboard>/rightArrow");
        moveAction.AddBinding("<Gamepad>/leftStick");

        lookAction = playerMap.AddAction("Look", InputActionType.Value, expectedControlLayout: "Vector2");
        lookAction.AddBinding("<Mouse>/delta");
        lookAction.AddBinding("<Gamepad>/rightStick");

        scrollAction = playerMap.AddAction("Scroll", InputActionType.Value, expectedControlLayout: "Vector2");
        scrollAction.AddBinding("<Mouse>/scroll");

        jumpAction = playerMap.AddAction("Jump", InputActionType.Button);
        jumpAction.AddBinding("<Keyboard>/space");
        jumpAction.AddBinding("<Gamepad>/buttonSouth");

        sprintAction = playerMap.AddAction("Sprint", InputActionType.Button);
        sprintAction.AddBinding("<Keyboard>/leftShift");
        sprintAction.AddBinding("<Keyboard>/rightShift");
        sprintAction.AddBinding("<Gamepad>/leftStickPress");

        walkRunToggleAction = playerMap.AddAction("RunModifier", InputActionType.Button);
        walkRunToggleAction.AddBinding("<Keyboard>/leftCtrl");
        walkRunToggleAction.AddBinding("<Keyboard>/rightCtrl");

        crouchAction = playerMap.AddAction("Crouch", InputActionType.Button);
        crouchAction.AddBinding("<Keyboard>/c");
        crouchAction.AddBinding("<Gamepad>/buttonEast");

        proneAction = playerMap.AddAction("Prone", InputActionType.Button);
        proneAction.AddBinding("<Keyboard>/x");

        fireAction = playerMap.AddAction("Fire", InputActionType.Button);
        fireAction.AddBinding("<Mouse>/leftButton");
        fireAction.AddBinding("<Gamepad>/rightTrigger");

        heavyAttackAction = playerMap.AddAction("HeavyAttack", InputActionType.Button);
        heavyAttackAction.AddBinding("<Mouse>/rightButton");
        heavyAttackAction.AddBinding("<Gamepad>/rightShoulder");

        reloadAction = playerMap.AddAction("Reload", InputActionType.Button);
        reloadAction.AddBinding("<Keyboard>/r");
        reloadAction.AddBinding("<Gamepad>/buttonWest");

        zoomAction = playerMap.AddAction("Zoom", InputActionType.Button);
        zoomAction.AddBinding("<Keyboard>/z");
        zoomAction.AddBinding("<Gamepad>/leftTrigger");

        swapWeaponAction = playerMap.AddAction("SwapWeapon", InputActionType.Button);
        swapWeaponAction.AddBinding("<Keyboard>/tab");
        swapWeaponAction.AddBinding("<Gamepad>/dpad/right");

        dropWeaponAction = playerMap.AddAction("DropWeapon", InputActionType.Button);
        dropWeaponAction.AddBinding("<Keyboard>/q");

        healAction = playerMap.AddAction("Heal", InputActionType.Button);
        healAction.AddBinding("<Keyboard>/f");
        healAction.AddBinding("<Gamepad>/dpad/up");

        talkAction = playerMap.AddAction("Talk", InputActionType.Button);
        talkAction.AddBinding("<Keyboard>/t");

        pauseAction = playerMap.AddAction("Pause", InputActionType.Button);
        pauseAction.AddBinding("<Keyboard>/escape");
        pauseAction.AddBinding("<Keyboard>/p");
        pauseAction.AddBinding("<Gamepad>/start");

        toggleCursorAction = playerMap.AddAction("ToggleCursor", InputActionType.Button);
        toggleCursorAction.AddBinding("<Keyboard>/leftAlt");

        confirmAction = playerMap.AddAction("Confirm", InputActionType.Button);
        confirmAction.AddBinding("<Keyboard>/enter");
        confirmAction.AddBinding("<Keyboard>/numpadEnter");

        playerMap.Enable();
    }

    public static void Dispose()
    {
        if (asset != null)
        {
            playerMap?.Disable();
            Object.Destroy(asset);
            asset = null;
            playerMap = null;
        }

        moveAction = null;
        lookAction = null;
        scrollAction = null;
        jumpAction = null;
        sprintAction = null;
        walkRunToggleAction = null;
        crouchAction = null;
        proneAction = null;
        fireAction = null;
        heavyAttackAction = null;
        reloadAction = null;
        zoomAction = null;
        swapWeaponAction = null;
        dropWeaponAction = null;
        healAction = null;
        talkAction = null;
        pauseAction = null;
        toggleCursorAction = null;
        confirmAction = null;
    }

    public static Vector2 Move { get { EnsureInitialized(); return moveAction.ReadValue<Vector2>(); } }
    public static Vector2 LookDelta { get { EnsureInitialized(); return lookAction.ReadValue<Vector2>(); } }
    public static float ScrollY { get { EnsureInitialized(); return scrollAction.ReadValue<Vector2>().y; } }

    public static bool JumpPressed { get { EnsureInitialized(); return jumpAction.WasPressedThisFrame(); } }
    public static bool JumpHeld { get { EnsureInitialized(); return jumpAction.IsPressed(); } }
    public static bool SprintHeld { get { EnsureInitialized(); return sprintAction.IsPressed(); } }
    public static bool RunModifierHeld { get { EnsureInitialized(); return walkRunToggleAction.IsPressed(); } }
    public static bool CrouchPressed { get { EnsureInitialized(); return crouchAction.WasPressedThisFrame(); } }
    public static bool PronePressed { get { EnsureInitialized(); return proneAction.WasPressedThisFrame(); } }

    public static bool FireHeld { get { EnsureInitialized(); return fireAction.IsPressed(); } }
    public static bool FirePressed { get { EnsureInitialized(); return fireAction.WasPressedThisFrame(); } }
    public static bool HeavyAttackPressed { get { EnsureInitialized(); return heavyAttackAction.WasPressedThisFrame(); } }
    public static bool ReloadPressed { get { EnsureInitialized(); return reloadAction.WasPressedThisFrame(); } }
    public static bool ZoomHeld { get { EnsureInitialized(); return zoomAction.IsPressed(); } }
    public static bool SwapWeaponPressed { get { EnsureInitialized(); return swapWeaponAction.WasPressedThisFrame(); } }
    public static bool DropWeaponPressed { get { EnsureInitialized(); return dropWeaponAction.WasPressedThisFrame(); } }
    public static bool HealPressed { get { EnsureInitialized(); return healAction.WasPressedThisFrame(); } }
    public static bool TalkPressed { get { EnsureInitialized(); return talkAction.WasPressedThisFrame(); } }

    public static bool PausePressed { get { EnsureInitialized(); return pauseAction.WasPressedThisFrame(); } }
    public static bool ToggleCursorPressed { get { EnsureInitialized(); return toggleCursorAction.WasPressedThisFrame(); } }
    public static bool ConfirmPressed { get { EnsureInitialized(); return confirmAction.WasPressedThisFrame(); } }
    public static bool EscapePressed
    {
        get
        {
            Keyboard kb = Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
        }
    }
}
