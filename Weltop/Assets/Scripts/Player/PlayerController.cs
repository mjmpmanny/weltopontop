using Unity.Cinemachine;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Splines.Interpolators;
using UnityEngine.UIElements;
using static Unity.Burst.Intrinsics.X86.Avx;
using static UnityEngine.InputSystem.InputAction;

public class PlayerController : MonoBehaviour
{
    [Header("Movement Settings")]
    public float speed;
    public float accel;
    public float momentumDampening;
    public bool canMove;
    public bool canJump;
    
    [Header("Jump Settings")]
    public float CoyoteJumpTime;
    public float JumpStrength;
    public float LandingCooldown;
    public float AirAccel;
    public float MaxAirSpeed;
    public float AirDampening;

    [Header("Misc Settings")]
    public Transform holdItemPosition;

    private Vector2 origionaldir;
    private float LandingTimer;

    private PlayerInput inp;
    private System.Action<InputAction.CallbackContext> jump_;
    private Rigidbody rb;
    private GameObject cam;
    [HideInInspector]
    public PlayerAnimationController animationController;
    private ViewSwitcher viewSwitcher;
    
    [Header("Item Drop Safety")]
    public float itemDropEdgeMargin = 0.75f;

    /// <summary>
    /// Last spot player touched solid ground
    /// </summary>
    [HideInInspector] public Vector3 LastSolidGround;

    private PlayerObjectEffects objectEffects;
    public float itemMovementMultiplier;
    public float itemJumpMultiplier;
    private float MovementMultiplier =>
        objectEffects != null ? objectEffects.MovementMultiplier : 1f;
    private float JumpMultiplier =>
        objectEffects != null ? objectEffects.JumpMultiplier : 1f;
    
    //Sound effect handlers
    private Audio audio;
    private bool wasGroundedForAudio;
    private bool movementAudioWasActive;
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    private void Awake()
    {
        audio = FindFirstObjectByType<Audio>();
        objectEffects = GetComponent<PlayerObjectEffects>();
        viewSwitcher = GetComponent<ViewSwitcher>();
        inp = GetComponent<PlayerInput>();
        jump_ = jump;
        inp.actions["Jump"].started += jump_;
    }
    
    private void OnDestroy()
    {
        inp.actions["Jump"].started -= jump_;
    }
    
    void Start()
    {
        canMove = false;
        canJump = true;
        
        cam = transform.parent.GetComponentInChildren<Camera>().gameObject;
        animationController = transform.parent.GetComponentInChildren<PlayerAnimationController>();
        rb = GetComponent<Rigidbody>();
    }

    float OnGround;
    private void Update()
    {
        OnGround -= Time.deltaTime;
        LandingTimer -= Time.deltaTime;
    }

        void jump(CallbackContext ctx)
        {
            if (OnGround <= 0 || !canMove)
                return;

            if (!canJump)
                return;
            
            audio.PlayPlayerSoundEffect(this, Audio.PlayerSoundEffect.Jump);
            OnGround = 0;
            LandingTimer = LandingCooldown;
            rb.linearDamping = 0;
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0, rb.linearVelocity.z)
                + Vector3.up * JumpStrength * (JumpMultiplier + itemJumpMultiplier);
            origionaldir = new Vector2(rb.linearVelocity.x, rb.linearVelocity.z);
        }

   
    void FixedUpdate()
    {

        CapsuleCollider cap = GetComponent<CapsuleCollider>();
        RaycastHit hit;
        bool raycastHit = Physics.SphereCast(
            transform.position + new Vector3(
                0f, cap.height / 2f - cap.radius, 0f),
            cap.radius * 0.9f,
            Vector3.down,
            out hit,
            (cap.radius - cap.radius * 0.1f) + 1.01f,
            1 << 0,
            QueryTriggerInteraction.Ignore);
        
        // Save a drop position only when solid ground is directly below us.
        if (canMove && LandingTimer < 0 &&
            rb.linearVelocity.y <= 0.1f &&
            Physics.Raycast(
                cap.bounds.center,
                Vector3.down,
                out RaycastHit safeGround,
                cap.bounds.extents.y + 0.1f,
                1 << 0,
                QueryTriggerInteraction.Ignore) &&
            safeGround.normal.y >= 0.5f && HasSafeDropSpace(safeGround.point))
        {
            LastSolidGround = safeGround.point;
        }
        
        if (raycastHit && LandingTimer < 0)
        {
           
            OnGround = CoyoteJumpTime;
            rb.linearDamping = momentumDampening;
            animationController.OnLand();
        } else
        {
            animationController.OnJump();
            rb.linearDamping = 0;

        }
        
        UpdateMovementSounds(cap);
        
        //basic movement
        Vector2 moveinput = inp.actions["Move"].ReadValue<Vector2>();
        Vector3 move = new Vector3(cam.transform.forward.x,0,cam.transform.forward.z).normalized * moveinput.y
            + new Vector3(cam.transform.right.x,0, cam.transform.right.z).normalized * moveinput.x;

        if (move != Vector3.zero)
        {
            animationController.StartMoving();
        } else
        {
            animationController.stopMoving();
        }

        if (!canMove)
            return;
        if (raycastHit && LandingTimer < 0)
        {//Ground Movement


            bool goingForward = Vector3.Dot(move, rb.linearVelocity) > 0;
            if (rb.linearVelocity.magnitude > speed * (MovementMultiplier + itemMovementMultiplier) && goingForward) {
                    Vector3 cross = Vector3.Cross(Vector3.up, rb.linearVelocity);
                    move = Vector3.Project(move, cross);

            }
            rb.AddForce(move * accel * (MovementMultiplier + itemMovementMultiplier), ForceMode.VelocityChange);
            
            

        } else//air movement
        {

            Vector3 HorizontalVal = (rb.linearVelocity - Vector3.up * rb.linearVelocity.y);

            bool goingForward = Vector3.Dot(move,rb.linearVelocity) > 0;

            if (goingForward && HorizontalVal.magnitude >= MaxAirSpeed * (MovementMultiplier + itemMovementMultiplier))
            {
                Vector3 cross = Vector3.Cross(Vector3.up,rb.linearVelocity);
                move = Vector3.Project(move,cross);

            }
            rb.linearVelocity = rb.linearVelocity - HorizontalVal * AirDampening / 100;
            rb.AddForce(move * AirAccel * (MovementMultiplier + itemMovementMultiplier), ForceMode.VelocityChange);

        }
    }

    private float footstepCounter = 0;
    private void UpdateMovementSounds(CapsuleCollider cap)
    {
        bool groundedForAudio =
            LandingTimer < 0f &&
            rb.linearVelocity.y <= 0.1f &&
            Physics.Raycast(
                cap.bounds.center,
                Vector3.down,
                out RaycastHit ground,
                cap.bounds.extents.y + 0.1f,
                1 << 0,
                QueryTriggerInteraction.Ignore) &&
            ground.normal.y >= 0.5f;

        if (!canMove || audio == null)
        {
            footstepCounter = 0f;
            wasGroundedForAudio = groundedForAudio;
            movementAudioWasActive = false;
            return;
        }

        // Play once when an active player returns to the ground.
        if (movementAudioWasActive &&
            !wasGroundedForAudio &&
            groundedForAudio)
        {
            audio.PlayPlayerSoundEffect(
                this, Audio.PlayerSoundEffect.Land);
        }

        Vector3 horizontalVelocity = rb.linearVelocity;
        horizontalVelocity.y = 0f;

        if (groundedForAudio &&
            horizontalVelocity.sqrMagnitude > 0.04f)
        {
            FootSteps();
        }
        else
        {
            footstepCounter = 0f;
        }

        wasGroundedForAudio = groundedForAudio;
        movementAudioWasActive = true;
    }

    private void FootSteps()
    {
        footstepCounter += Time.fixedDeltaTime;

        if (footstepCounter >= 0.25f)
        {
            audio.PlayPlayerSoundEffect(
                this, Audio.PlayerSoundEffect.Step);

            footstepCounter = 0f;
        }
    }
    
    private bool HasSafeDropSpace(Vector3 groundPoint)
    {
        const int sampleCount = 8;

        for (int i = 0; i < sampleCount; i++)
        {
            float angle = i * Mathf.PI * 2f / sampleCount;

            Vector3 offset = new Vector3(
                Mathf.Cos(angle),
                0f,
                Mathf.Sin(angle)) * itemDropEdgeMargin;

            if (!Physics.Raycast(
                    groundPoint + offset + Vector3.up * 0.25f,
                    Vector3.down,
                    out RaycastHit support,
                    0.5f,
                    1 << 0,
                    QueryTriggerInteraction.Ignore) ||
                support.normal.y < 0.5f)
            {
                return false;
            }
        }

        return true;
    }
    

}