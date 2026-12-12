using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    private enum MoveState { Grounded, Flying, Landing }

    [SerializeField] private float walkSpeed = 5f; // Speed at which the player moves
    [SerializeField] private float runSpeed = 8f; // Speed at which the player runs
    [SerializeField] private float acceleration = 10f; // How quickly the player accelerates to the target speed
    [SerializeField] private float turnSpeed = 12f; // How quickly the player turns to face the movement direction

    [SerializeField] private float gravity = -25f; // Gravity force applied to the player
    [SerializeField] private float groundStickForce = -2f; // Force applied to keep the player grounded

    [SerializeField] private float strafeTurnSpeed = 15f; // How fast the body snaps to face the camera
    [SerializeField] private float strafeAnimSpeed = 30f; // How fast MoveX/MoveZ follow the real movement

    [SerializeField] private float flightSpeed = 10f; // Speed at which the player flies
    [SerializeField] private float boostSpeed = 25f; // Speed at which the player boosts while flying
    [SerializeField] private float flightSmoothTime = 0.35f;// Higher = slower to reach speed
    [SerializeField] private float flightStopSmoothTime = 0.6f; // Higher = longer glide when you let go
    [SerializeField] private float flightTurnSpeed = 8f; // How quickly the player turns to face the movement direction while flying
    [SerializeField] private float takeoffSpeed = 8f; // Speed at which the player takes off from the ground

    [SerializeField] private float landingSpeed = 5f; // Speed at which the player lands
    [SerializeField] private float landingHorizontalFactor = 0.5f; // Factor to reduce horizontal speed during landing
    [SerializeField] private float takeoffDelay = 0.4f;  // Match the animation's setting

    private CharacterController controller;
    private Transform cam;
    private InputSystem_Actions controls;

    private MoveState state = MoveState.Grounded;
    private float currentSpeed;
    private float verticalVelocity;
    private Vector3 flightVelocity;
    private Vector3 flightVelocityRef; // For SmoothDamp
    private Animator animator;
    private float takeoffTimer;
    private Vector3 lastMoveDirection;
    private bool isStrafing;
    private Vector2 animMoveTarget;
    private Vector2 animMove;


    void Start()
    {
        controller = GetComponent<CharacterController>();
        cam = Camera.main.transform;
        animator = GetComponentInChildren<Animator>();
        lastMoveDirection = transform.forward;
        lastMoveDirection.y = 0f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // Update is called once per frame
    void Update()
    {
        Vector2 input = controls.Player.Move.ReadValue<Vector2>();
        bool wantsToRun = controls.Player.Run.IsPressed();

        switch (state)
        {
            case MoveState.Grounded:
                HandleGroundedMovement(input, wantsToRun);
                break;

            case MoveState.Flying:
                HandleFlightMovement(input, wantsToRun);
                break;

            case MoveState.Landing:
                HandleLanding(input);
                break;
        }

        UpdateAnimator();
    }

    //Grounded movement logic
    private void HandleGroundedMovement(Vector2 input, bool wantsToRun)
    {
        if (controls.Player.Fly.WasPressedThisFrame())
        {
            StartFlight();
            return;
        }

        bool strafing = controls.Player.Strafe.IsPressed();
        isStrafing = strafing;

        Vector3 moveDirection = GetFlatCameraDirection(input);
        bool hasInput = moveDirection.sqrMagnitude > 0.01f;
        if (hasInput) lastMoveDirection = moveDirection;
        float targetSpeed = hasInput ? (wantsToRun ? runSpeed : walkSpeed) : 0f;
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, acceleration * Time.deltaTime);

        if (strafing)
        {
            Vector3 camFlat = GetFlatCameraForward();
            if (camFlat.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(camFlat), strafeTurnSpeed * Time.deltaTime);
            }
        }

        else if (hasInput)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDirection), Smooth(turnSpeed));
        }

       
        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = groundStickForce;
        else
            verticalVelocity += gravity * Time.deltaTime;
        Vector3 horizontalVelocity = lastMoveDirection * currentSpeed;
        controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);

        Vector3 localVelocity = transform.InverseTransformDirection(horizontalVelocity);
        animMoveTarget = new Vector2(localVelocity.x, localVelocity.z);

    }

    //Flying movement logic
    private void StartFlight()
    {
        state = MoveState.Flying;
        isStrafing = false;
        verticalVelocity = 0f;
        flightVelocity = Vector3.zero;
        flightVelocityRef = Vector3.zero;
        takeoffTimer = takeoffDelay;

        if (animator != null) animator.SetTrigger("Takeoff");
    }

    private void HandleFlightMovement(Vector2 input, bool boost)
    {
        if (controls.Player.Land.WasPressedThisFrame())
        {
            state = MoveState.Landing;
            return;
        }
        if (takeoffTimer > 0f)
        {
            takeoffTimer -= Time.deltaTime;
            if (takeoffTimer <= 0f) flightVelocity = Vector3.up * takeoffSpeed;
            else return;
        }
        //Full 3D directions

        Vector3 dir = cam.forward * input.y + cam.right * input.x;
        if (controls.Player.Fly.IsPressed()) dir += Vector3.up;
        bool hasInput = dir.sqrMagnitude > 0.01f;
        if (hasInput) dir.Normalize();

        float targetSpeed = boost ? boostSpeed : flightSpeed;
        Vector3 targetVelocity = hasInput ? dir * targetSpeed : Vector3.zero;

        float smoothTime = hasInput ? flightSmoothTime : flightStopSmoothTime;
        flightVelocity = Vector3.SmoothDamp(flightVelocity, targetVelocity, ref flightVelocityRef, smoothTime);

        controller.Move(flightVelocity * Time.deltaTime);
        RotateDuringFlight();
    }
    //Landing movement logic
    private void HandleLanding(Vector2 input)
    {
        if (controls.Player.Fly.WasPressedThisFrame())
        {
            state = MoveState.Flying;
            return;
        }

        Vector3 flatDir = GetFlatCameraDirection(input);
        Vector3 targetVelocity = flatDir * (flightSpeed * landingHorizontalFactor) + Vector3.down * landingSpeed;
        flightVelocity = Vector3.SmoothDamp(flightVelocity, targetVelocity, ref flightVelocityRef, flightSmoothTime);        controller.Move(flightVelocity * Time.deltaTime);
        //Stand upright while descending
        Vector3 flatForward = transform.forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flatForward.normalized), flightTurnSpeed * Time.deltaTime);

        if (controller.isGrounded)
        {
            state = MoveState.Grounded;
            currentSpeed = 0f;
            verticalVelocity = groundStickForce;
        }

    }

    private void UpdateAnimator()
    {
        if (animator == null) return;

        bool grounded = state == MoveState.Grounded;

        Vector2 target = grounded ? animMoveTarget : Vector2.zero;
        animMove = Vector2.MoveTowards(animMove, target, strafeAnimSpeed * Time.deltaTime);

        animator.SetFloat("Speed", currentSpeed);
        animator.SetFloat("FlightSpeed", flightVelocity.magnitude);
        animator.SetFloat("MoveX", animMove.x);
        animator.SetFloat("MoveZ", animMove.y);
        animator.SetBool("IsStrafing", grounded && isStrafing);
        animator.SetBool("IsFlying", !grounded);
        animator.SetBool("IsLanding", state == MoveState.Landing);
    }

    private static float Smooth(float speed)
    {
        return 1f - Mathf.Exp(-speed * Time.deltaTime);
    }

    private Vector3 GetFlatCameraForward()
    {
        Vector3 camForward = cam.forward;
        camForward.y = 0f;
        return camForward.normalized;
    }
    private Vector3 GetFlatCameraDirection(Vector2 input)

    {
        Vector3 camForward = cam.forward;
        Vector3 camRight = cam.right;
        camForward.y = 0f;
        camRight.y = 0f;
        camForward.Normalize();
        camRight.Normalize();

        Vector3 moveDirection = camForward * input.y + camRight * input.x;
        return moveDirection.sqrMagnitude > 0.01f ? moveDirection.normalized : Vector3.zero;
    }

    private void RotateDuringFlight()
    {
        Vector3 horizontal = new Vector3(flightVelocity.x, 0f, flightVelocity.z);

        float t = Smooth(flightTurnSpeed);

        if (horizontal.magnitude > 1f)
        {
            Quaternion target = Quaternion.LookRotation(flightVelocity.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, t);

        }
        else
        {
            RotateUpright(t);
        }
    }
        private void RotateUpright(float t)
    {
        Vector3 flatForward = transform.forward;
        flatForward.y = 0f;
        if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flatForward.normalized), t);
    }

      
        
           
          void Awake() => controls = new InputSystem_Actions();
          void OnEnable() => controls.Player.Enable();
          void OnDisable() => controls.Player.Disable();
         


}
