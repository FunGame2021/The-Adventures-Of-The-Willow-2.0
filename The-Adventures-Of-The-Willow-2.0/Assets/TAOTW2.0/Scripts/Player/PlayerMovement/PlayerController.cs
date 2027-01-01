using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using FMOD.Studio;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

// Player v3/v4: movimentacao estilo Mario (aceleracao/desaceleracao, coyote,
// jump buffer, salto variavel, queda mais pesada com hang no apice) e
// natacao estilo Ori (velocity do Rigidbody, drag, rotacao suave), mantendo
// altura do salto, velocidades e todos os movimentos originais.
// Compatibilidade: todos os campos serializados e metodos publicos da versao
// original mantem nome, tipo e semantica (incl. facingRight invertido:
// false = direita, Turn(true) = esquerda). Valores de referencia do prefab:
// andar 3.5, correr 4.4, jumpPower 4, gravidade efetiva 19.62 (sameGravity 2),
// salto segurado 2.31u / boost 2.91u, nadar 5 / boost 8, gelo teto 5,
// sticky x0.2, wall jump vy 10/10.7 (2.55/2.92u, como o salto normal).
public class PlayerController : MonoBehaviour
{
    public static PlayerController instance;

    private enum MoveState
    {
        Ground,
        Air,
        WallSlide,
        Climb,
        Swim,
        Knockback,
        Dead,
        Auto,
        Frozen
    }

    private MoveState currentState = MoveState.Air;

    #region Walk
    [Header("Walk")]
    [HideInInspector] public float moveInput;
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float speedChangeSmoothTime = 0.2f;
    [SerializeField] private float boostSpeed = 3f;
    private bool speedBoost;

    private float currentMoveSpeed;
    private float targetMoveSpeed;
    private float moveSpeedSmoothVelocity;
    #endregion

    #region Jump
    [Header("Jump")]
    private bool jump;
    [HideInInspector] public bool isGrounded;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private Vector2 sizeCapsule;
    [SerializeField] private float angleCapsule = -90f;
    [SerializeField] private LayerMask whatIsGround;

    [SerializeField] private float jumpPower = 6f;
    [SerializeField] private float fallMultiplier = 6f;
    [SerializeField] private float jumpMultiplier = 6f;
    Vector2 vecGravity;
    [SerializeField] private float jumpTime = 0.5f;
    [SerializeField] private float normalJumpTime = 0.5f;
    private float jumpTimeCounter;
    private bool jumpBoost;
    [SerializeField] private float boostedJumpTime;

    [SerializeField] private float coyoteTime;
    private float coyoteTimeCounter;

    [Header("Mobile Jump")]
    [SerializeField] private float mobileJumpBufferTime = 0.2f;
    private float lastMobileJumpTime;
    private bool mobileJumpWasPressed;
    private bool mobileJumpWasReleased;
    #endregion

    public Rigidbody2D RB;
    [HideInInspector] public bool facingRight;
    [SerializeField] private float sameGravityPlayer;
    private float normalGravity;
    public bool stopPlayer = false;
    public float autoMoveSpeed = 5f;

    [SerializeField] public PhysicsMaterial2D withFriction2;
    [SerializeField] public PhysicsMaterial2D withFriction;
    [SerializeField] public PhysicsMaterial2D noFriction;

    #region WallJump
    [Header("WallJump")]
    [SerializeField] private Transform wallCheck;
    [SerializeField] private LayerMask whatIsWall;
    [SerializeField] private float rayDistance = 0.2f;
    public bool isWallSliding;
    [SerializeField] private float wallSlidingSpeed = 1.5f;
    public bool isWallJumping;
    [SerializeField] private float wallJumpingDirection;
    [SerializeField] private float wallJumpingTime = 0.2f;
    public float wallJumpingCounter;
    [SerializeField] private float wallJumpingDuration = 0.15f;
    [SerializeField] private Vector2 wallJumpingPower = new Vector2(4.5f, 10f);
    [SerializeField] private Vector2 wallJumpingBoostPower = new Vector2(5f, 10.7f);
    #endregion

    #region Ladder
    [SerializeField] private float upSpeed;
    [HideInInspector] public float moveInputUp;
    [HideInInspector] public bool isOnLadder;
    [HideInInspector] public bool isClimbing;
    #endregion

    #region Swim
    [SerializeField] private Transform waterCheck;
    [SerializeField] private LayerMask whatIsWater;
    private bool isTouchingWater;

    [HideInInspector] public bool Swimming;
    [HideInInspector] public bool isOnWater;
    private float SwimGravity = 0f;
    private Vector2 swimMoveDirection;
    [SerializeField] private float SwimSpeed;
    [SerializeField] private float RotationSpeed;

    [SerializeField] private float waterJumpForce = 10f;
    private bool canJumpingOutOfWater;
    [SerializeField] private float SwimBoostSpeed = 6f;
    private float waterExitTime = 0f;
    private bool isHeadFirst = false;
    private float rotationSpeed = 5f;
    private float canJumpWaterNow = 0;

    [SerializeField] private bool afterWaterOutside;
    [SerializeField] private Transform castOrigin;
    [SerializeField] private Vector2 castSize;
    [SerializeField] private LayerMask whatIsHit;
    private Vector3 originalRotation;
    #endregion

    #region enemies
    public float stompForce = 10f;
    #endregion

    #region states
    [SerializeField] private PlayerStates playerstates;
    [SerializeField] private Collider2D[] SmallColliders;
    [SerializeField] private Collider2D[] BigColliders;
    [SerializeField] private CapsuleCollider2D footCollider;
    [SerializeField] private CapsuleCollider2D footCollider2;
    #endregion

    #region knockback
    public float KnockBack;
    public float KnockBackCount;
    public float KnockBackLength;
    private bool knocked;
    public bool KnockFromRight;
    private float knockbackTimer = 0f;
    #endregion

    #region Dead animation
    private bool isDead = false;
    public float deathAnimationDuration = 2.0f;
    private float deathAnimationTimer = 0.0f;
    #endregion

    #region movingPlatforms
    private Transform originalParent;
    private Transform currentPlatform;
    [SerializeField] private LayerMask whatIsMovingPlatform;
    private bool isOnPlatform;
    private Rigidbody2D platform;
    public Transform PlayerTrans;
    public float zRotation = 0f;
    #endregion

    #region GroundTypes
    public bool isOnStickyPlatform;
    public bool isOnIcePlatform;

    public float iceSlideMaxSpeed = 5f;
    public float iceSlideAccelAmount = 2.5f;
    public float iceSlipFactor = 0.5f;

    public float stickyPlatformSlowdownFactor = 2f;
    #endregion

    #region particles
    public ParticleSystem Bubble;
    private bool WindParticlesPlayNow;
    [SerializeField] private ParticleSystem WindParticles;
    [SerializeField] private ParticleSystem WaterParticles;
    private Vector2 _lastVelocity;
    #endregion

    #region finishline
    [Header("Finish Settings")]
    [SerializeField] private float finishJumpForce = 12f;
    [SerializeField] private float finishWalkSpeed = 1f;
    [SerializeField] private float finishGravity = 3f;
    public bool isFinishing = false;
    #endregion

    #region Automatic Movement Variables
    private bool autoMovementEnabled = false;
    private bool isAutoMoving = false;
    private bool isAutoJumping = false;
    private Coroutine autoMoveCoroutine;
    #endregion

    #region V3 tuning (novos, defaults seguros)
    [Header("V3 Movement")]
    [SerializeField] private float jumpBufferTime = 0.12f;
    [SerializeField] private float groundAcceleration = 50f;
    [SerializeField] private float groundDeceleration = 60f;
    [SerializeField] private float airAcceleration = 30f;
    [SerializeField] private float airDeceleration = 8f;
    [SerializeField] private float turnAccelerationMultiplier = 1.8f;
    [SerializeField] private float fallGravityMultiplier = 1.35f;
    [SerializeField] private float apexHangThreshold = 1.5f;
    [SerializeField] private float apexGravityFactor = 0.35f;
    [SerializeField] private float maxFallSpeed = 14f;
    [SerializeField] private float wallJumpMaxHorizontalSpeed = 5f;
    [SerializeField] private float swimAcceleration = 18f;
    [SerializeField] private float swimDrag = 2.5f;
    [SerializeField] private float waterEntryDamping = 0.35f;
    // Raio do detetor de agua (posicao no prefab, junto aos pes).
    [SerializeField] private float waterCheckRadius = 0.2f;
    #endregion

    // Estado interno v3
    private bool jumpHeld;
    private bool shootHeld;
    private float jumpBufferCounter;
    private bool jumpCutPending;
    private bool jumpCutApplied;
    private float jumpCooldownTimer;
    private float wallJumpLockoutTimer;
    private bool wasGrounded;
    private bool touchingWall;
    private bool touchingNormalWall;
    private int waterVolumeCount;
    private int ladderVolumeCount;
    private readonly Dictionary<int, int> iceContacts = new Dictionary<int, int>();
    private readonly Dictionary<int, int> stickyContacts = new Dictionary<int, int>();
    private readonly Dictionary<int, int> platformContacts = new Dictionary<int, int>();
    private Vector3 lastPlatformPosition;
    private Vector2 platformVelocity;
    private bool hasPlatformSample;
    private float originalLinearDamping;
    private RigidbodyConstraints2D originalConstraints;
    private PhysicsMaterial2D currentFrictionMaterial;
    private bool appliedSmallState;
    private bool sizeStateInitialized;
    private float autoMoveVelocityX;
    private bool frozen;

    private void Awake()
    {
        if (instance == null)
            instance = this;
        if (RB == null)
            RB = GetComponent<Rigidbody2D>();
    }

    void Start()
    {
        if (instance == null)
            instance = this;
        if (RB == null)
            RB = GetComponent<Rigidbody2D>();

        if (UserInput.instance != null)
            UserInput.instance.EnableInput();

        originalParent = transform.parent;
        if (PlayerTrans == null)
            PlayerTrans = transform;

        if (CameraZoom.instance != null && RB != null)
        {
            CameraZoom.instance.playerRb = RB;
            CameraZoom.instance.playerObject = RB.gameObject;
            if (CameraZoom.instance._vCam != null)
                CameraZoom.instance._vCam.Follow = CameraZoom.instance.playerObject.transform;
            CameraZoom.instance.AdjustGridColliderSize();
        }

        vecGravity = new Vector2(0, -Physics2D.gravity.y);
        currentMoveSpeed = moveSpeed;
        targetMoveSpeed = moveSpeed;
        normalGravity = sameGravityPlayer > 0f ? sameGravityPlayer : 2f;
        originalRotation = transform.eulerAngles;
        stopPlayer = false;

        if (RB != null)
        {
            originalLinearDamping = RB.linearDamping;
            originalConstraints = RB.constraints;
            RB.gravityScale = normalGravity;
        }

        ApplySizeState(playerstates != null && playerstates.isSmall, true);
    }

    void Update()
    {
        ReadInput();

        // Troca andar/correr suave como antes (SmoothDamp do prefab).
        speedBoost = shootHeld;
        jumpBoost = shootHeld;
        targetMoveSpeed = speedBoost ? boostSpeed : moveSpeed;
        currentMoveSpeed = Mathf.SmoothDamp(currentMoveSpeed, targetMoveSpeed,
            ref moveSpeedSmoothVelocity, Mathf.Max(0.01f, speedChangeSmoothTime));

        if (jumpBufferCounter > 0f)
            jumpBufferCounter -= Time.deltaTime;

        if (!autoMovementEnabled && !isWallJumping && !stopPlayer && !isDead)
        {
            if (Swimming)
            {
                // A rotacao de nado trata da orientacao; manter a semantica
                // de facingRight (true = esquerda) sem flip de escala.
                if (moveInput < -0.01f) facingRight = true;
                else if (moveInput > 0.01f) facingRight = false;
            }
            else if (moveInput < 0f)
            {
                Turn(true); // esquerda (convencao original)
            }
            else if (moveInput > 0f)
            {
                Turn(false); // direita
            }
        }

        if (isDead)
        {
            deathAnimationTimer += Time.deltaTime;
            if (deathAnimationTimer >= deathAnimationDuration)
                BackToLife();
        }
    }

    private void ReadInput()
    {
        if (UserInput.instance == null)
        {
            moveInput = 0f;
            moveInputUp = 0f;
            jumpHeld = false;
            shootHeld = false;
            return;
        }

        Vector2 moveVector = UserInput.instance.GetMoveInput();
        moveInput = Mathf.Clamp(moveVector.x, -1f, 1f);
        moveInputUp = Mathf.Clamp(moveVector.y, -1f, 1f);

        bool hasActions = UserInput.instance.playerMoveAndExtraActions != null;
        bool keyboardJumpHeld = hasActions
            && UserInput.instance.playerMoveAndExtraActions.PlayerActions.Jump.IsPressed();
        bool keyboardJumpPressed = hasActions
            && UserInput.instance.playerMoveAndExtraActions.PlayerActions.Jump.WasPressedThisFrame();
        bool keyboardJumpReleased = hasActions
            && UserInput.instance.playerMoveAndExtraActions.PlayerActions.Jump.WasReleasedThisFrame();
        bool mobileJumpPressed = UserInput.instance.jumpButtonPressed && !mobileJumpWasPressed;
        bool mobileJumpReleased = !UserInput.instance.jumpButtonPressed && mobileJumpWasPressed;

        jumpHeld = keyboardJumpHeld || UserInput.instance.jumpButtonPressed;
        shootHeld = (hasActions
            && UserInput.instance.playerMoveAndExtraActions.PlayerActions.Shoot.IsPressed())
            || UserInput.instance.shootButtonPressed;

        if (keyboardJumpPressed
            || (mobileJumpPressed && Time.time > lastMobileJumpTime + mobileJumpBufferTime))
        {
            jumpBufferCounter = jumpBufferTime;
            if (mobileJumpPressed)
                lastMobileJumpTime = Time.time;
        }

        if ((keyboardJumpReleased || mobileJumpReleased) && jump && !jumpCutApplied)
            jumpCutPending = true;

        mobileJumpWasPressed = UserInput.instance.jumpButtonPressed;
        mobileJumpWasReleased = mobileJumpReleased;
    }

    private void PlayJumpSound()
    {
        if (AudioManager.instance != null && FMODEvents.instance != null)
            AudioManager.instance.PlayOneShot(FMODEvents.instance.playerJump, transform.position);
    }

    private void FixedUpdate()
    {
        if (RB == null)
            return;

        float dt = Time.fixedDeltaTime;

        UpdateTimers(dt);
        UpdateChecks();
        UpdateSizeState();
        CarryByPlatform(dt);
        DetermineState();
        ApplyMovement(dt);
        ApplyGravity(dt);
        ApplyFrictionMaterial();
        UpdateParticles();

        _lastVelocity = RB.linearVelocity;
        wasGrounded = isGrounded;
    }

    private void UpdateTimers(float dt)
    {
        if (jumpCooldownTimer > 0f) jumpCooldownTimer -= dt;
        if (wallJumpLockoutTimer > 0f) wallJumpLockoutTimer -= dt;
        if (wallJumpLockoutTimer <= 0f) isWallJumping = false;
        if (wallJumpingCounter > 0f && !isWallSliding) wallJumpingCounter -= dt;
        if (knockbackTimer > 0f)
        {
            knockbackTimer -= dt;
            knocked = knockbackTimer > 0f;
        }
        else
        {
            knocked = false;
        }
        if (canJumpWaterNow > 0f) canJumpWaterNow -= dt;
        if (waterExitTime > 0f)
        {
            waterExitTime -= dt;
            isHeadFirst = waterExitTime > 0f;
        }
        else
        {
            isHeadFirst = false;
        }
    }

    private void UpdateChecks()
    {
        bool platformOverlap = false;
        Collider2D platformCollider = null;

        if (groundCheck != null)
        {
            isGrounded = Physics2D.OverlapCapsule(groundCheck.position, sizeCapsule,
                CapsuleDirection2D.Horizontal, angleCapsule,
                whatIsGround | whatIsMovingPlatform) != null;
            platformCollider = Physics2D.OverlapCapsule(groundCheck.position, sizeCapsule,
                CapsuleDirection2D.Horizontal, angleCapsule, whatIsMovingPlatform);
            platformOverlap = platformCollider != null;
        }
        else
        {
            isGrounded = false;
        }

        if (platformCollider != null && platformCollider.CompareTag("MovingPlatform"))
        {
            if (currentPlatform != platformCollider.transform)
            {
                currentPlatform = platformCollider.transform;
                platform = platformCollider.GetComponent<Rigidbody2D>();
                lastPlatformPosition = currentPlatform.position;
                hasPlatformSample = true;
                platformVelocity = Vector2.zero;
            }
        }

        isOnPlatform = platformContacts.Count > 0 || platformOverlap;
        if (isOnPlatform)
            isGrounded = true;

        touchingWall = IsCollidingWithWall();
        touchingNormalWall = IsCollidingWithNormalWall();
        isTouchingWater = waterCheck != null
            && Physics2D.OverlapCircle(waterCheck.position,
                Mathf.Max(0.01f, waterCheckRadius), whatIsWater) != null;

        isOnIcePlatform = iceContacts.Count > 0;
        isOnStickyPlatform = stickyContacts.Count > 0;
        isOnLadder = ladderVolumeCount > 0;
        Swimming = waterVolumeCount > 0;
        isOnWater = Swimming;

        if (isGrounded && RB.linearVelocity.y <= 0.5f && jumpCooldownTimer <= 0f)
            coyoteTimeCounter = coyoteTime;
        else if (!isGrounded)
            coyoteTimeCounter -= Time.fixedDeltaTime;

        if (isGrounded && !Swimming)
            afterWaterOutside = false;
    }

    private void DetermineState()
    {
        if (isDead) { currentState = MoveState.Dead; return; }
        if (frozen) { currentState = MoveState.Frozen; return; }
        if (autoMovementEnabled) { currentState = MoveState.Auto; return; }
        if (Swimming) { currentState = MoveState.Swim; isClimbing = false; return; }
        if (knocked) { currentState = MoveState.Knockback; return; }

        if (isOnLadder && Mathf.Abs(moveInputUp) > 0.1f && !stopPlayer)
            isClimbing = true;
        if (!isOnLadder)
            isClimbing = false;
        if (isClimbing) { currentState = MoveState.Climb; return; }

        // Direcao de saida da parede (o detetor frontal esta virado para
        // ela): registar sempre que toca, para o wall jump funcionar
        // tambem a subir encostado, nao so ja em slide.
        if (touchingWall && !isGrounded)
            wallJumpingDirection = -Mathf.Sign(transform.localScale.x == 0f ? 1f : transform.localScale.x);

        // Slide com input para a parede ou neutro; input para longe sai
        // do slide (antes qualquer input, mesmo para longe, colava).
        float towardWall = Mathf.Sign(transform.localScale.x == 0f ? 1f : transform.localScale.x);
        isWallSliding = touchingWall && !isGrounded && RB.linearVelocity.y <= 0.5f
            && moveInput * towardWall >= -0.01f && !stopPlayer;
        if (isWallSliding)
        {
            wallJumpingCounter = wallJumpingTime;
            currentState = MoveState.WallSlide;
            return;
        }

        currentState = isGrounded ? MoveState.Ground : MoveState.Air;
    }

    private void CarryByPlatform(float dt)
    {
        platformVelocity = Vector2.zero;
        if (currentPlatform == null)
        {
            hasPlatformSample = false;
            return;
        }

        Vector3 platformPos = currentPlatform.position;
        if (!hasPlatformSample)
        {
            lastPlatformPosition = platformPos;
            hasPlatformSample = true;
            return;
        }

        Vector3 delta = platformPos - lastPlatformPosition;
        lastPlatformPosition = platformPos;
        if (dt > 0f)
            platformVelocity = new Vector2(delta.x, delta.y) / dt;

        // Transportar pelo deslocamento real (plataformas usam MovePosition,
        // a linearVelocity nao e fiavel), sem parenting nem distorcao.
        if (isOnPlatform && isGrounded && !isDead && !Swimming)
            RB.position += new Vector2(delta.x, delta.y);
    }

    private void ApplyMovement(float dt)
    {
        switch (currentState)
        {
            case MoveState.Dead:
            case MoveState.Frozen:
                return;

            case MoveState.Swim:
                ApplySwimMovement(dt);
                return;

            case MoveState.Climb:
                TryJump();
                if (isClimbing)
                {
                    float climbTargetX = stopPlayer ? 0f : moveInput * currentMoveSpeed;
                    float climbX = Mathf.MoveTowards(RB.linearVelocity.x, climbTargetX,
                        groundAcceleration * dt);
                    RB.linearVelocity = new Vector2(climbX, moveInputUp * upSpeed);
                }
                return;

            case MoveState.Auto:
                RB.linearVelocity = new Vector2(autoMoveVelocityX, RB.linearVelocity.y);
                return;

            case MoveState.Knockback:
                return;
        }

        TryJump();
        ApplyHorizontalMovement(dt);

        if (currentState == MoveState.WallSlide)
        {
            float clampedY = Mathf.Max(RB.linearVelocity.y, -Mathf.Abs(wallSlidingSpeed));
            RB.linearVelocity = new Vector2(RB.linearVelocity.x, clampedY);
        }

        if (!Swimming)
            RotateUpright(dt);
    }

    private void ApplyHorizontalMovement(float dt)
    {
        if (stopPlayer)
        {
            float stoppedX = Mathf.MoveTowards(RB.linearVelocity.x, 0f, groundDeceleration * dt);
            RB.linearVelocity = new Vector2(stoppedX, RB.linearVelocity.y);
            return;
        }

        // O transporte e feito pelo delta da plataforma (CarryByPlatform);
        // somar tambem a velocidade aqui contaria o movimento a dobrar.
        float platformX = 0f;
        float targetX;
        float acceleration;

        if (isGrounded && isOnIcePlatform)
        {
            float iceTopSpeed = Mathf.Max(iceSlideMaxSpeed, currentMoveSpeed);
            targetX = moveInput * iceTopSpeed + platformX;
            if (Mathf.Abs(moveInput) > 0.01f)
            {
                bool reversing = Mathf.Sign(moveInput) != Mathf.Sign(RB.linearVelocity.x - platformX)
                    && Mathf.Abs(RB.linearVelocity.x - platformX) > 0.1f;
                acceleration = iceSlideAccelAmount * (reversing ? turnAccelerationMultiplier : 1f);
            }
            else
            {
                // Deslize longo: desaceleracao fraca (accel * slipFactor).
                acceleration = Mathf.Max(0.05f, iceSlideAccelAmount * iceSlipFactor);
            }
        }
        else if (isGrounded && isOnStickyPlatform)
        {
            targetX = moveInput * currentMoveSpeed * stickyPlatformSlowdownFactor + platformX;
            acceleration = groundAcceleration;
        }
        else
        {
            targetX = moveInput * currentMoveSpeed + platformX;
            if (isGrounded)
            {
                acceleration = Mathf.Abs(moveInput) > 0.01f ? groundAcceleration : groundDeceleration;
            }
            else
            {
                acceleration = Mathf.Abs(moveInput) > 0.01f ? airAcceleration : airDeceleration;
            }
            bool reversing = Mathf.Abs(moveInput) > 0.01f
                && Mathf.Sign(moveInput) != Mathf.Sign(RB.linearVelocity.x - platformX)
                && Mathf.Abs(RB.linearVelocity.x - platformX) > 0.1f;
            if (reversing)
                acceleration *= turnAccelerationMultiplier;
        }

        // Durante o lockout curto do wall jump (0.15s), preservar o
        // impulso horizontal tal como saiu da parede; depois o controlo
        // no ar volta normal (antes 0.5s a lutar com o input).
        if (isWallJumping && wallJumpLockoutTimer > 0f && !isGrounded)
            return;

        float newX = Mathf.MoveTowards(RB.linearVelocity.x, targetX, acceleration * dt);
        RB.linearVelocity = new Vector2(newX, RB.linearVelocity.y);
    }

    private void TryJump()
    {
        if (jumpCutPending)
        {
            jumpCutPending = false;
            if (jump && !jumpCutApplied && RB.linearVelocity.y > 0f && !Swimming)
            {
                RB.linearVelocity = new Vector2(RB.linearVelocity.x, RB.linearVelocity.y * 0.6f);
                jumpCutApplied = true;
            }
            jump = false;
        }

        if (jumpBufferCounter <= 0f || stopPlayer || isDead || Swimming)
            return;

        // Wall jump: encostado a parede no ar (slide, janela de coyote
        // da parede, ou ainda a subir encostado a ela -- ritmo entre
        // duas paredes sem esperar pelo slide).
        if (!isGrounded && touchingWall && wallJumpLockoutTimer <= 0f
            && (isWallSliding || wallJumpingCounter > 0f || RB.linearVelocity.y <= 2.5f))
        {
            DoWallJump();
            return;
        }

        if ((isGrounded || coyoteTimeCounter > 0f || isClimbing) && jumpCooldownTimer <= 0f)
        {
            float platformBoostY = isOnPlatform ? Mathf.Max(0f, platformVelocity.y) : 0f;
            float platformBoostX = isOnPlatform ? platformVelocity.x : 0f;
            RB.linearVelocity = new Vector2(RB.linearVelocity.x + platformBoostX, jumpPower + platformBoostY);
            jump = true;
            jumpCutApplied = false;
            jumpTimeCounter = 0f;
            coyoteTimeCounter = 0f;
            jumpBufferCounter = 0f;
            jumpCooldownTimer = 0.1f;
            isClimbing = false;
            isGrounded = false;
            PlayJumpSound();
        }
    }

    private void DoWallJump()
    {
        Vector2 power = shootHeld ? wallJumpingBoostPower : wallJumpingPower;
        float direction = wallJumpingDirection != 0f
            ? Mathf.Sign(wallJumpingDirection)
            : -Mathf.Sign(transform.localScale.x == 0f ? 1f : transform.localScale.x);
        // vy afinado para a altura do salto normal (10 -> 2.55u,
        // boost 10.7 -> 2.92u com gravidade 19.62); vx firme e
        // controlavel para longe da parede.
        float horizontal = direction * Mathf.Clamp(Mathf.Abs(power.x), 0f, wallJumpMaxHorizontalSpeed);
        if (Mathf.Abs(power.x) < 0.01f)
            horizontal = direction * currentMoveSpeed;

        RB.linearVelocity = new Vector2(horizontal, power.y);
        currentState = MoveState.Air;
        isWallJumping = true;
        isWallSliding = false;
        wallJumpLockoutTimer = wallJumpingDuration;
        wallJumpingCounter = 0f;
        jumpBufferCounter = 0f;
        jumpCooldownTimer = 0.1f;
        jump = true;
        jumpCutApplied = false;
        jumpTimeCounter = 0f;

        // Virar para longe da parede (semantica facingRight mantida).
        Turn(direction < 0f);
        PlayJumpSound();
        CancelInvoke(nameof(StopWallJumping));
        Invoke(nameof(StopWallJumping), Mathf.Max(0.01f, wallJumpingDuration));
    }

    private void StopWallJumping()
    {
        isWallJumping = false;
    }

    private void ApplyGravity(float dt)
    {
        switch (currentState)
        {
            case MoveState.Swim:
            case MoveState.Climb:
            case MoveState.Frozen:
            case MoveState.Dead:
                RB.gravityScale = SwimGravity;
                return;
        }

        RB.gravityScale = isFinishing && finishGravity > 0f
            ? finishGravity
            : normalGravity;

        // Impulso ascendente original enquanto segura o salto: e isto que
        // define a altura (2.31u normal / 2.91u boost com os valores do
        // prefab). Manter a formula mantem a altura por construcao.
        jumpTime = jumpBoost ? boostedJumpTime : normalJumpTime;
        if (jump && (jumpHeld || autoMovementEnabled) && RB.linearVelocity.y > 0f && !isWallJumping)
        {
            jumpTimeCounter += dt;
            if (jumpTimeCounter > jumpTime)
            {
                jump = false;
            }
            else
            {
                float t = jumpTime > 0f ? jumpTimeCounter / jumpTime : 1f;
                float currentJumpM = jumpMultiplier;
                if (t > 0.5f)
                    currentJumpM = jumpMultiplier * (1f - t);
                RB.linearVelocity += vecGravity * currentJumpM * dt;
            }
        }
        else if (RB.linearVelocity.y <= 0f)
        {
            jump = false;
        }

        // Queda mais pesada estilo Mario, com hang no apice. Nao toca na
        // subida, logo nao muda a altura maxima.
        if (RB.linearVelocity.y < 0f && !isGrounded && currentState != MoveState.WallSlide)
        {
            float extra = Mathf.Max(0f, fallGravityMultiplier - 1f)
                + Mathf.Max(0f, fallMultiplier - 1f);
            if (Mathf.Abs(RB.linearVelocity.y) < apexHangThreshold && jumpHeld)
                extra *= apexGravityFactor;
            if (extra > 0f)
                RB.linearVelocity += Vector2.down * (-Physics2D.gravity.y) * normalGravity * extra * dt;
        }

        if (RB.linearVelocity.y < -Mathf.Abs(maxFallSpeed) && currentState != MoveState.WallSlide)
            RB.linearVelocity = new Vector2(RB.linearVelocity.x, -Mathf.Abs(maxFallSpeed));
    }

    private void RotateUpright(float dt)
    {
        float targetZ = zRotation;
        float currentZ = transform.eulerAngles.z;
        if (Mathf.Abs(Mathf.DeltaAngle(currentZ, targetZ)) < 0.5f)
        {
            if (PlayerTrans != null)
            {
                Vector3 eulers = PlayerTrans.eulerAngles;
                PlayerTrans.eulerAngles = new Vector3(eulers.x, eulers.y, targetZ);
            }
            return;
        }
        float speed = RotationSpeed > 0f ? RotationSpeed : 360f;
        float newZ = Mathf.MoveTowardsAngle(currentZ, targetZ, speed * dt);
        transform.rotation = Quaternion.Euler(0f, 0f, newZ);
    }

    private void ApplySwimMovement(float dt)
    {
        swimMoveDirection = new Vector2(moveInput, moveInputUp);
        float inputMagnitude = Mathf.Clamp01(swimMoveDirection.magnitude);
        Vector2 direction = inputMagnitude > 0.01f
            ? swimMoveDirection.normalized
            : Vector2.zero;

        bool boosting = jumpHeld && isTouchingWater;
        float topSpeed = boosting ? SwimBoostSpeed : SwimSpeed;
        if (topSpeed <= 0f)
            topSpeed = 5f;
        Vector2 targetVelocity = direction * (topSpeed * inputMagnitude);

        float rate = inputMagnitude > 0.01f
            ? swimAcceleration
            : Mathf.Max(0.1f, swimDrag * 2f);
        RB.linearVelocity = Vector2.MoveTowards(RB.linearVelocity, targetVelocity, rate * dt);
        RB.gravityScale = SwimGravity;
        RB.linearDamping = originalLinearDamping;

        canJumpingOutOfWater = jumpHeld && moveInputUp > -0.1f;

        if (direction != Vector2.zero)
        {
            Quaternion toRotation = Quaternion.LookRotation(Vector3.forward, direction);
            float speed = RotationSpeed > 0f ? RotationSpeed : 360f;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, toRotation, speed * dt);
        }

        if (Bubble != null && !Bubble.isPlaying)
            Bubble.Play();
    }

    private void UpdateSizeState()
    {
        bool wantSmall = playerstates != null && playerstates.isSmall;
        if (!sizeStateInitialized)
        {
            ApplySizeState(wantSmall, true);
            return;
        }
        if (wantSmall == appliedSmallState)
            return;
        if (wantSmall)
        {
            ApplySizeState(true, false); // encolher sempre
        }
        else if (HasHeadroomToGrow())
        {
            ApplySizeState(false, false); // crescer so com espaco
        }
        // Sem espaco: fica pequeno e tenta outra vez no proximo passo.
    }

    private bool HasHeadroomToGrow()
    {
        // Corpo grande: topo +0.63; pequeno: +0.47 (prefab v4, sola
        // comum -0.51, largura 0.48). Verificar a faixa entre os dois
        // topos numa largura ligeiramente menor que a do corpo.
        Vector2 center = (Vector2)transform.position + new Vector2(-0.07f, 0.55f);
        Vector2 size = new Vector2(0.44f, 0.34f);
        return Physics2D.OverlapBox(center, size, 0f, whatIsGround | whatIsWall) == null;
    }

    private void ApplySizeState(bool small, bool force)
    {
        if (!force && sizeStateInitialized && small == appliedSmallState)
            return;
        appliedSmallState = small;
        sizeStateInitialized = true;

        // A geometria vive no prefab (fonte de verdade): colliders
        // grande/pequeno, pes e sizeCapsule nao sao sobrescritos em
        // runtime. Aqui so se troca qual o conjunto ativo.
        if (small)
        {
            SetCollidersEnabled(BigColliders, false);
            SetCollidersEnabled(SmallColliders, true);
        }
        else
        {
            SetCollidersEnabled(SmallColliders, false);
            SetCollidersEnabled(BigColliders, true);
        }
        currentFrictionMaterial = null; // reaplicar material nos colliders novos
    }

    private void SetCollidersEnabled(Collider2D[] colliders, bool enabled)
    {
        if (colliders == null)
            return;
        foreach (Collider2D collider in colliders)
        {
            if (collider != null)
                collider.enabled = enabled;
        }
    }

    private void ApplyFrictionMaterial()
    {
        PhysicsMaterial2D wanted;
        if (touchingNormalWall && isGrounded && Mathf.Abs(moveInput) <= 0.01f)
            wanted = withFriction2;
        else if (isGrounded && Mathf.Abs(moveInput) <= 0.01f && !isOnIcePlatform && !Swimming)
            wanted = withFriction;
        else
            wanted = noFriction;

        if (wanted == currentFrictionMaterial)
            return;
        currentFrictionMaterial = wanted;
        ApplyMaterialToAll(wanted);
    }

    private void ApplyMaterialToAll(PhysicsMaterial2D material)
    {
        if (RB != null)
            RB.sharedMaterial = material;
        if (footCollider != null)
            footCollider.sharedMaterial = material;
        if (footCollider2 != null)
            footCollider2.sharedMaterial = material;
        ApplyMaterialToArray(BigColliders, material);
        ApplyMaterialToArray(SmallColliders, material);
    }

    private void ApplyMaterialToArray(Collider2D[] colliders, PhysicsMaterial2D material)
    {
        if (colliders == null)
            return;
        foreach (Collider2D collider in colliders)
        {
            if (collider != null)
                collider.sharedMaterial = material;
        }
    }

    private void UpdateParticles()
    {
        if (WaterParticles != null && isGrounded && isOnIcePlatform
            && Mathf.Abs(RB.linearVelocity.x) > 0.5f)
        {
            bool reversing = Mathf.Sign(RB.linearVelocity.x) != Mathf.Sign(_lastVelocity.x)
                && Mathf.Abs(_lastVelocity.x) > 0.5f;
            if (reversing || !WaterParticles.isPlaying)
            {
                WaterParticles.transform.rotation = Quaternion.Euler(0f, 178.554f,
                    facingRight ? 38.72f : 139.186f);
                WaterParticles.Play();
            }
        }

        if (WindParticles != null)
        {
            bool shouldPlay = !isGrounded && RB.linearVelocity.y < -maxFallSpeed * 0.7f;
            if (shouldPlay && !WindParticlesPlayNow)
            {
                WindParticles.Play();
                WindParticlesPlayNow = true;
            }
            else if (!shouldPlay && WindParticlesPlayNow)
            {
                WindParticles.Stop();
                WindParticlesPlayNow = false;
            }
        }
    }

    private bool IsCollidingWithWall()
    {
        return wallCheck != null
            && Physics2D.OverlapCircle(wallCheck.position, rayDistance, whatIsWall) != null;
    }

    private bool IsCollidingWithNormalWall()
    {
        return wallCheck != null
            && Physics2D.OverlapCircle(wallCheck.position, rayDistance, whatIsGround) != null;
    }

    public void EnableAutoMovement()
    {
        autoMovementEnabled = true;
    }

    public void DisableAutoMovement()
    {
        autoMovementEnabled = false;
        autoMoveVelocityX = 0f;
        isAutoMoving = false;
    }

    public void AutoJump(float jumpForce)
    {
        if (RB == null || (!isGrounded && !isWallSliding))
            return;

        isAutoJumping = true;
        if (isGrounded || coyoteTimeCounter > 0f)
        {
            RB.linearVelocity = new Vector2(RB.linearVelocity.x, jumpForce);
            jumpTimeCounter = 0f;
            jump = true;
            jumpCutApplied = true;
            if (!Swimming)
                PlayJumpSound();
        }
        else if (isWallSliding)
        {
            float direction = wallJumpingDirection != 0f
                ? Mathf.Sign(wallJumpingDirection)
                : -Mathf.Sign(transform.localScale.x == 0f ? 1f : transform.localScale.x);
            float horizontal = direction
                * Mathf.Clamp(Mathf.Abs(wallJumpingPower.x), 0f, wallJumpMaxHorizontalSpeed);
            RB.linearVelocity = new Vector2(horizontal, wallJumpingPower.y);
            isWallJumping = true;
            isWallSliding = false;
            wallJumpLockoutTimer = wallJumpingDuration;
            wallJumpingCounter = 0f;
            TurnInternal(direction < 0f);
        }
        isAutoJumping = false;
    }

    public Coroutine AutoMove(float moveSpeed, bool moveRight, float duration)
    {
        if (autoMoveCoroutine != null)
            StopCoroutine(autoMoveCoroutine);
        autoMoveCoroutine = StartCoroutine(AutoMoveRoutine(moveSpeed, moveRight, duration));
        return autoMoveCoroutine;
    }

    private IEnumerator AutoMoveRoutine(float speed, bool moveRight, float duration)
    {
        isAutoMoving = true;
        float direction = moveRight ? 1f : -1f;
        TurnInternal(!moveRight);

        float elapsedTime = 0f;
        while (elapsedTime < duration)
        {
            autoMoveVelocityX = (!isWallJumping && !Swimming && !isDead) ? direction * speed : 0f;
            elapsedTime += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }

        autoMoveVelocityX = 0f;
        isAutoMoving = false;
    }

    public void FreezePlayer()
    {
        if (RB == null)
            return;
        frozen = true;
        originalConstraints = RB.constraints;
        RB.constraints = RigidbodyConstraints2D.FreezePositionY
            | RigidbodyConstraints2D.FreezeRotation;
        RB.freezeRotation = true;
        RB.linearVelocity = Vector2.zero;
        stopPlayer = true;
        vecGravity = new Vector2(0, -Physics2D.gravity.y);
        RB.gravityScale = 0f;
        if (UserInput.instance != null)
            UserInput.instance.DisableInput();
    }

    public void UnFreezePlayer()
    {
        if (RB == null)
            return;
        frozen = false;
        RB.constraints = originalConstraints;
        RB.freezeRotation = true;
        stopPlayer = false;
        RB.gravityScale = normalGravity;
        if (UserInput.instance != null)
            UserInput.instance.EnableInput();
    }

    public void ApplyKnockBack(float knockbackForce, float knockbackDuration,
        float knockbackUpForce, bool knockFromRight)
    {
        if (RB == null)
            return;
        KnockBackCount = knockbackDuration;
        KnockFromRight = knockFromRight;
        knockbackTimer = knockbackDuration;
        knocked = knockbackDuration > 0f;
        jump = false;

        // Convencao original mantida: knockFromRight=true empurra para a
        // direita (chamador invisivel, por confirmar).
        Vector2 knockbackDirection = knockFromRight ? Vector2.right : Vector2.left;
        RB.linearVelocity = new Vector2(knockbackDirection.x * knockbackForce,
            Mathf.Max(RB.linearVelocity.y, 0f) + knockbackUpForce);
    }

    public void Turn(bool faceRight)
    {
        if (autoMovementEnabled)
            return;
        TurnInternal(faceRight);
    }

    private void TurnInternal(bool faceRight)
    {
        if (facingRight != faceRight)
        {
            transform.localScale = new Vector3(-transform.localScale.x,
                transform.localScale.y, transform.localScale.z);
            facingRight = faceRight;
        }
    }

    public void SetPlayerParent(Transform newParent)
    {
        transform.parent = newParent;
    }

    public void ResetPlayerParent()
    {
        transform.parent = originalParent;
    }

    public void AddPlayerFriction2()
    {
        currentFrictionMaterial = withFriction2;
        ApplyMaterialToAll(withFriction2);
    }

    public void AddPlayerFriction()
    {
        currentFrictionMaterial = withFriction;
        ApplyMaterialToAll(withFriction);
    }

    public void RemovePlayerFriction()
    {
        currentFrictionMaterial = noFriction;
        ApplyMaterialToAll(noFriction);
    }

    public void PlayerDie()
    {
        if (isDead)
            return;
        isDead = true;
        deathAnimationTimer = 0f;
        jump = false;
        jumpBufferCounter = 0f;

        if (PlayerAnimatorController.instance != null)
            PlayerAnimatorController.instance.PlayDeathAnimation();

        if (RB != null)
        {
            RB.linearVelocity = Vector2.zero;
            RB.simulated = false;
        }
        SetCollidersTrigger(SmallColliders, true);
        SetCollidersTrigger(BigColliders, true);
        if (footCollider != null) footCollider.isTrigger = true;
        if (footCollider2 != null) footCollider2.isTrigger = true;
    }

    public void BackToLife()
    {
        if (!isDead)
            return;
        isDead = false;
        deathAnimationTimer = 0f;

        if (PlayerAnimatorController.instance != null)
            PlayerAnimatorController.instance.StopDeathAnimation();

        if (RB != null)
        {
            RB.simulated = true;
            RB.linearVelocity = Vector2.zero;
            RB.gravityScale = normalGravity;
        }
        SetCollidersTrigger(SmallColliders, false);
        SetCollidersTrigger(BigColliders, false);
        if (footCollider != null) footCollider.isTrigger = false;
        if (footCollider2 != null) footCollider2.isTrigger = false;

        waterVolumeCount = 0;
        ladderVolumeCount = 0;
        iceContacts.Clear();
        stickyContacts.Clear();
        platformContacts.Clear();
        currentPlatform = null;
        platform = null;
        hasPlatformSample = false;
        transform.rotation = Quaternion.Euler(originalRotation);
    }

    private void SetCollidersTrigger(Collider2D[] colliders, bool isTrigger)
    {
        if (colliders == null)
            return;
        foreach (Collider2D collider in colliders)
        {
            if (collider != null)
                collider.isTrigger = isTrigger;
        }
    }

    public void StartFinishSequence(bool moveRight)
    {
        isFinishing = true;
        if (RB != null)
            RB.linearVelocity = Vector2.zero;
        if (PlayerAnimatorController.instance != null)
            PlayerAnimatorController.instance.SetFinishState(true);
        StartCoroutine(FinishMovement(moveRight));
        DisableOtherSystems();
    }

    private IEnumerator FinishMovement(bool moveRight)
    {
        EnableAutoMovement();
        // Valores do prefab (finishJumpForce=4, finishWalkSpeed=2,
        // finishGravity=2 = gravidade normal): mesmo comportamento
        // que os hardcoded anteriores, agora afinavel no Inspector.
        AutoJump(finishJumpForce > 0f ? finishJumpForce : 4f);
        yield return AutoMove(finishWalkSpeed > 0f ? finishWalkSpeed : 2f, moveRight, 6f);
        yield return null;

        DisableAutoMovement();
        if (RB != null)
            RB.linearVelocity = Vector2.zero;
        if (PlayerAnimatorController.instance != null)
            PlayerAnimatorController.instance.SetFinishState(false);
        isFinishing = false;
    }

    private void DisableOtherSystems()
    {
        jump = false;
        isWallJumping = false;
        isClimbing = false;
        jumpBufferCounter = 0f;
        mobileJumpWasPressed = false;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Ladder"))
        {
            ladderVolumeCount++;
            isOnLadder = true;
        }

        if (collision.CompareTag("water"))
        {
            waterVolumeCount++;
            if (waterVolumeCount == 1)
            {
                afterWaterOutside = true;
                Swimming = true;
                isOnWater = true;
                isClimbing = false;
                jump = false;
                if (RB != null)
                {
                    if (RB.linearVelocity.y < 0f)
                    {
                        RB.linearVelocity = new Vector2(RB.linearVelocity.x,
                            RB.linearVelocity.y * Mathf.Clamp01(waterEntryDamping));
                    }
                    RB.gravityScale = SwimGravity;
                    RB.linearDamping = originalLinearDamping;
                }
                if (Bubble != null && !Bubble.isPlaying)
                    Bubble.Play();
            }
        }
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        if (collision.CompareTag("water"))
        {
            isOnWater = true;
            afterWaterOutside = true;
        }
        if (collision.CompareTag("Ladder"))
            isOnLadder = true;
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Ladder"))
        {
            ladderVolumeCount = Mathf.Max(0, ladderVolumeCount - 1);
            if (ladderVolumeCount == 0)
            {
                isOnLadder = false;
                isClimbing = false;
            }
        }

        if (collision.CompareTag("water"))
        {
            waterVolumeCount = Mathf.Max(0, waterVolumeCount - 1);
            if (waterVolumeCount == 0)
            {
                isOnWater = false;
                Swimming = false;
                if (Bubble != null)
                    Bubble.Stop();
                if (RB != null)
                {
                    RB.gravityScale = normalGravity;
                    RB.linearDamping = originalLinearDamping;
                    bool wantsOut = canJumpingOutOfWater || (jumpHeld && moveInputUp > -0.1f);
                    if (wantsOut && canJumpWaterNow <= 0f)
                    {
                        canJumpWaterNow = 1.5f;
                        canJumpingOutOfWater = false;
                        RB.linearVelocity = new Vector2(RB.linearVelocity.x, waterJumpForce);
                        waterExitTime = 1f;
                        jump = false;
                    }
                }
            }
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        RegisterContact(collision, true);
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        RegisterContact(collision, true);
    }

    private void OnCollisionExit2D(Collision2D collision)
    {
        RegisterContact(collision, false);
    }

    private void RegisterContact(Collision2D collision, bool entering)
    {
        if (collision == null || collision.collider == null)
            return;

        bool contactFromBelow = false;
        if (collision.contactCount > 0)
        {
            for (int i = 0; i < collision.contactCount; i++)
            {
                if (collision.GetContact(i).normal.y > 0.5f)
                {
                    contactFromBelow = true;
                    break;
                }
            }
        }

        int id = collision.collider.GetInstanceID();

        if (collision.gameObject.CompareTag("IcePlatform"))
            UpdateContactCount(iceContacts, id, entering && contactFromBelow, entering);
        if (collision.gameObject.CompareTag("StickyPlatform"))
            UpdateContactCount(stickyContacts, id, entering && contactFromBelow, entering);
        if (collision.gameObject.CompareTag("MovingPlatform"))
        {
            UpdateContactCount(platformContacts, id, entering && contactFromBelow, entering);
            if (entering && contactFromBelow)
            {
                if (currentPlatform != collision.transform)
                {
                    currentPlatform = collision.transform;
                    platform = collision.rigidbody;
                    lastPlatformPosition = currentPlatform.position;
                    hasPlatformSample = true;
                }
                isOnPlatform = true;
            }
            else if (!entering && platformContacts.Count == 0
                && currentPlatform == collision.transform)
            {
                // Manter currentPlatform para heranca de velocidade no salto;
                // CarryByPlatform so transporta enquanto isOnPlatform.
                isOnPlatform = false;
            }
        }
    }

    private void UpdateContactCount(Dictionary<int, int> contacts, int id,
        bool shouldCount, bool entering)
    {
        if (entering)
        {
            if (!shouldCount)
                return;
            int count;
            contacts.TryGetValue(id, out count);
            // Stay repete todos os passos: contar no maximo os colliders do
            // player que tocam (enter/stay nao distinguem o collider proprio),
            // por isso registar presenca em vez de somar sem limite.
            contacts[id] = Mathf.Max(1, count);
        }
        else
        {
            contacts.Remove(id);
        }
    }

    private void OnDrawGizmos()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(groundCheck.position,
                new Vector3(sizeCapsule.x, sizeCapsule.y, 0.1f));
        }
        if (wallCheck != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(wallCheck.position, rayDistance);
        }
        if (waterCheck != null)
        {
            Gizmos.color = Color.blue;
            Gizmos.DrawWireSphere(waterCheck.position,
                Mathf.Max(0.01f, waterCheckRadius));
        }
        if (castOrigin != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(castOrigin.position,
                new Vector3(castSize.x, castSize.y, 0.1f));
        }
    }
}
