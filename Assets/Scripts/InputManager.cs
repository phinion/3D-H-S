using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Moves;

public readonly struct AttackPress
{
    public readonly AttackType Button;
    public readonly Vector2 Direction;
    public readonly bool Running;
    public readonly bool Dodging;
    public readonly bool Airborne;

    public AttackPress(AttackType button, Vector2 direction, bool running, bool dodging, bool airborne)
    {
        Button = button;
        Direction = direction;
        Running = running;
        Dodging = dodging;
        Airborne = airborne;
    }
}

public class InputManager : MonoBehaviour, ICharacterInput
{
    PlayerControls playerControls;
    AnimatorManager animatorManager;
    CharacterLocomotion locomotion;
    MovesManager movesManager;

    EnemyLockOn enemyTargetting;
    CharacterManager character;
    Transform cameraObject;


    public float cameraInputX;
    public float cameraInputY;

    public float verticalInput;
    public float horizontalInput;

    public float movementInputDeadZone = 0.1f; 
    public Vector2 MovementInput
    {
        get
        {
            float x = Mathf.Abs(horizontalInput) > movementInputDeadZone ? horizontalInput : 0f;
            float y = Mathf.Abs(verticalInput) > movementInputDeadZone ? verticalInput : 0f;
            return new Vector2(x, y);
        }
    }
    // Stick input turned into a world direction. A lock-on keeps the yaw from when the stick was first held.
    public Vector3 Move
    {
        get
        {
            var stick = MovementInput;
            if (stick == Vector2.zero || !cameraObject) return Vector3.zero;
            float yaw = cameraObject.eulerAngles.y;
            if (enemyTargetting && character && character.ActiveState == character.moveState &&
                enemyTargetting.MovementYaw is float heldYaw)
                yaw = heldYaw;
            return Quaternion.Euler(0, yaw, 0) * Vector3.ClampMagnitude(new Vector3(stick.x, 0, stick.y), 1f);
        }
    }
    public Transform Target => enemyTargetting && enemyTargetting.CanTrack ? enemyTargetting.currentTarget : null;

    Vector2 CharacterRelative(Vector2 input)
    {
        if (!cameraObject) return input.normalized;
        var relativeYaw = cameraObject.eulerAngles.y - transform.eulerAngles.y;
        var localDirection = Quaternion.AngleAxis(relativeYaw, Vector3.up) * new Vector3(input.x, 0f, input.y);
        return new Vector2(localDirection.x, localDirection.z).normalized;
    }
    public Vector2 CameraInput => new Vector2(cameraInputX, cameraInputY);

    private readonly List<AttackPress> presses = new List<AttackPress>(4);
    public IReadOnlyList<AttackPress> AttackPresses => presses;
    public void EndInputFrame() => presses.Clear();

    [SerializeField, Min(0)] private float dodgeBufferSeconds = 0.15f;
    private float dodgeUntil = float.NegativeInfinity;
    public bool ConsumeDodge()
    {
        if (Time.time > dodgeUntil) return false;
        dodgeUntil = float.NegativeInfinity;
        return true;
    }
    // Drops stored presses and buffers so nothing queued before an interruption fires after it.
    public void ClearBuffered()
    {
        presses.Clear();
        dodgeUntil = float.NegativeInfinity;
        movesManager?.DiscardBuffer();
    }
    public event Action OnRun;
    public event Action OnWalk;

    public bool attack;
    public bool heavyAttack;
    public bool defend;
    public bool dodge;
    public bool run;
    public bool walk = false;
    public bool jump;
    public bool Run => run;
    public bool Walk => walk;
    public bool Jump => jump;
    public bool Defend => defend;
    public void ConsumeJump() => jump = false;

    Vector2 movementInput;
    Vector2 cameraInput;

    private float moveAmount;
    private Vector2 lastMovementInput; // Stores the previous movement input
    private float neutralStateTimer = 0f; // Timer to track how long joystick is in neutral state
    private float neutralStateDelay = 0.2f; // Delay before registering neutral state (in seconds)

    private void Awake()
    {
        animatorManager = GetComponentInChildren<AnimatorManager>();
        locomotion = GetComponent<CharacterLocomotion>();
        movesManager = GetComponent<MovesManager>();

        enemyTargetting = GetComponent<EnemyLockOn>();
        character = GetComponent<CharacterManager>();
        if (character) character.Defeated += ReleaseLock;
        if (Camera.main) cameraObject = Camera.main.transform;
    }

    [SerializeField] Key cursorToggle = Key.F2;
    bool captureMouse = true;

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current[cursorToggle].wasPressedThisFrame)
        {
            captureMouse = !captureMouse;
            ApplyCursor(captureMouse);
        }
    }

    void ReleaseLock()
    {
        if (enemyTargetting) enemyTargetting.ClearTarget();
    }

    private void OnDestroy()
    {
        if (character) character.Defeated -= ReleaseLock;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (isActiveAndEnabled) ApplyCursor(focused && captureMouse);
    }

    private void ApplyCursor(bool capture)
    {
        if (Application.isBatchMode) return;
        Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !capture;
        if (enemyTargetting) enemyTargetting.EnableCameraInput(capture);
    }

    private void OnEnable()
    {
        if (playerControls == null)
        {
            playerControls = new PlayerControls();

            playerControls.PlayerMovement.Movement.performed += i => movementInput = i.ReadValue<Vector2>();
            playerControls.PlayerMovement.Movement.canceled += _ => movementInput = Vector2.zero;
            playerControls.PlayerMovement.Camera.performed += i => cameraInput = i.ReadValue<Vector2>();

            playerControls.PlayerCombat.Dodge.performed += i => { dodge = true; dodgeUntil = Time.time + dodgeBufferSeconds; };
            playerControls.PlayerCombat.Dodge.canceled += i => dodge = false;

            playerControls.PlayerMovement.Jump.performed += i => jump = true;
            playerControls.PlayerMovement.Jump.canceled += i => jump = false;

            playerControls.PlayerCombat.Defend.performed += i => defend = true;
            playerControls.PlayerCombat.Defend.canceled += i => defend = false;
            //Debug.Log("Enable 1");
            playerControls.PlayerCombat.Attack.performed += i => PrimaryAttack(i);
            playerControls.PlayerCombat.Attack.canceled += i => PrimaryAttack(i);
            
            playerControls.PlayerCombat.HeavyAttack.performed += i => SecondaryAttack(i);
            playerControls.PlayerCombat.HeavyAttack.canceled += i => SecondaryAttack(i);
            //Debug.Log("Enable 2");
            playerControls.PlayerMovement.Run.performed += i =>
            {
                run = true;
                OnRun?.Invoke();
            };
            playerControls.PlayerMovement.Run.canceled += i =>
            {
                run = false;
                OnRun?.Invoke();
            };

            playerControls.PlayerMovement.Walk.performed += i =>
            {
                walk = !walk;
                OnWalk?.Invoke();
            };

            playerControls.PlayerCombat.TargetLock.performed += i => TargetLock(i);
        }

        playerControls.Enable();
        ApplyCursor(captureMouse && Application.isFocused);
    }

    private void TargetLock(InputAction.CallbackContext context)
    {
        if (enemyTargetting) enemyTargetting.TryTargetLock();
    }

    private void PrimaryAttack(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            if (!captureMouse && context.control.device is Mouse) return;
            attack = true;
            CaptureAttack(AttackType.light);
        }
        else if (context.canceled)
        {
            attack = false;
        }
    }
    
    private void SecondaryAttack(InputAction.CallbackContext context)
    {
        if (context.performed)
        {
            if (!captureMouse && context.control.device is Mouse) return;
            heavyAttack = true;
            CaptureAttack(AttackType.heavy);
        }
        else if (context.canceled)
        {
            heavyAttack = false;
        }
    }


    private void CaptureAttack(AttackType button)
    {
        Vector2 direction = playerControls.PlayerMovement.Movement.ReadValue<Vector2>();
        if (Mathf.Abs(direction.x) <= movementInputDeadZone) direction.x = 0f;
        if (Mathf.Abs(direction.y) <= movementInputDeadZone) direction.y = 0f;
        Vector2 localDirection = CharacterRelative(direction);
        presses.Add(new AttackPress(button, localDirection, playerControls.PlayerMovement.Run.IsPressed(),
            playerControls.PlayerCombat.Dodge.IsPressed(), !locomotion.isGrounded));
    }

    private void OnDisable()
    {
        ApplyCursor(false);
        playerControls.Disable();
        ClearBuffered();
    }

    public void HandleAllInput()
    {
        HandleMovementInput();
        if (enemyTargetting && enemyTargetting.enemyLocked)
        {
            if (Keyboard.current?.tabKey.wasPressedThisFrame == true || Gamepad.current?.dpad.right.wasPressedThisFrame == true)
                enemyTargetting.Cycle(1);
            else if (Gamepad.current?.dpad.left.wasPressedThisFrame == true)
                enemyTargetting.Cycle(-1);
            else
                HandleTargetSwipe();
        }
        else
        {
            swipe = 0;
            stickReady = true;
        }
    }

    [Header("Target switching")]
    [SerializeField, Min(1), Tooltip("Mouse movement in pixels, gathered over a short moment, that counts as a swipe.")]
    private float mouseSwipeDistance = 120f;
    [SerializeField, Range(0.1f, 1), Tooltip("Right stick push that counts as a flick.")]
    private float stickFlick = 0.85f;
    [SerializeField, Min(0)] private float swipeCooldown = 0.35f;
    float swipe, nextSwipe;
    bool stickReady = true;

    // While locked on, a sideways swipe of the mouse or flick of the right stick picks the next target that way.
    void HandleTargetSwipe()
    {
        float stick = Gamepad.current != null ? Gamepad.current.rightStick.x.ReadValue() : 0f;
        if (Mathf.Abs(stick) < 0.4f) stickReady = true;
        float mouse = captureMouse && Mouse.current != null ? Mouse.current.delta.x.ReadValue() : 0f;
        // Slow drift decays away; a quick sweep adds up past the threshold.
        swipe = Mathf.MoveTowards(swipe, 0f, 200f * Time.deltaTime) + mouse;
        if (Time.time < nextSwipe) return;

        int side = 0;
        if (stickReady && Mathf.Abs(stick) >= stickFlick) { side = stick > 0 ? 1 : -1; stickReady = false; }
        else if (Mathf.Abs(swipe) >= mouseSwipeDistance) side = swipe > 0 ? 1 : -1;
        if (side == 0) return;
        swipe = 0;
        nextSwipe = Time.time + swipeCooldown;
        enemyTargetting.Switch(side);
    }

    private void HandleMovementInput()
    {
        verticalInput = movementInput.y;
        horizontalInput = movementInput.x;

        if (movementInput == Vector2.zero)
        {
            neutralStateTimer += Time.deltaTime;

            if (neutralStateTimer >= neutralStateDelay)
            {
                lastMovementInput = movementInput;
                moveAmount = 0f;
            }
        }
        else
        {
            neutralStateTimer = 0f;

            lastMovementInput = movementInput;
            moveAmount = Mathf.Clamp01(Mathf.Abs(horizontalInput) + Mathf.Abs(verticalInput));
        }

        cameraInputY = cameraInput.y;
        cameraInputX = cameraInput.x;
    }

}
