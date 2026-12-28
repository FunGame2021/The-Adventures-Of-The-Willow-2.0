using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using FMOD.Studio;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

public class PlayerController : MonoBehaviour
{
    public static PlayerController instance;
    #region Touch Mobile


    #endregion
    #region Walk
    [Header ("Walk")]
    [HideInInspector] public float moveInput;
    [SerializeField] private float moveSpeed = 3f; 
    [SerializeField] private float speedChangeSmoothTime = 0.2f; // Tempo de interpola��o suave para mudan�a de velocidade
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

    [SerializeField] private float coyoteTime = 0.12f;
    private float coyoteTimeCounter;
    [SerializeField] private float jumpBufferTime = 0.12f;
    private float jumpBufferCounter;

    [Header("Mobile Jump")]
    [SerializeField] private float mobileJumpBufferTime = 0.2f; // Tempo mínimo entre saltos no mobile
    private float lastMobileJumpTime;
    private bool mobileJumpWasPressed;
    private bool mobileJumpWasReleased;

    #endregion

    public Rigidbody2D RB;
    [HideInInspector] public bool facingRight;
    [SerializeField] private float sameGravityPlayer;
    private float normalGravity;
    public bool stopPlayer = false;
    public float autoMoveSpeed = 5f; // Velocidade do movimento autom�tico

    [SerializeField] public PhysicsMaterial2D withFriction2;
    [SerializeField] public PhysicsMaterial2D withFriction;
    [SerializeField] public PhysicsMaterial2D noFriction;

    #region WallJump

    [Header("WallJump")]
    [SerializeField] private Transform wallCheck;
    [SerializeField] private LayerMask whatIsWall;
    [SerializeField] private float rayDistance = 0.2f;
    public bool isWallSliding;
    [SerializeField] private float wallSlidingSpeed = 2f;
    public bool isWallJumping;
    [SerializeField] private float wallJumpingDirection;
    [SerializeField] private float wallJumpingTime = 0.2f;
    public float wallJumpingCounter;
    [SerializeField] private float wallJumpingDuration = 0.4f;
    [SerializeField] private Vector2 wallJumpingPower = new Vector2(10f, 22f);
    [SerializeField] private Vector2 wallJumpingBoostPower = new Vector2(16f, 26f);
    #endregion

    #region Ladder
    [SerializeField] private float upSpeed = 3f;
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
    [SerializeField] private float SwimSpeed = 4f;
    [SerializeField] private float RotationSpeed = 540f;

    [SerializeField] private float waterJumpForce = 10f;
    private bool canJumpingOutOfWater; 
    [SerializeField] private float SwimBoostSpeed = 6f;
    private float waterExitTime = 0f; // Tempo de sa�da da �gua em segundos
    private bool isHeadFirst = false;
    private float rotationSpeed = 5f; // interpola��o da rota��o
    private float canJumpWaterNow = 0;
    
    [SerializeField] private bool afterWaterOutside;
    [SerializeField] private Transform castOrigin; // O ponto de origem do lan�amento da caixa
    [SerializeField] private Vector2 castSize;     // O tamanho da caixa de colis�o
    [SerializeField] private LayerMask whatIsHit;  // A camada de objetos que queremos verificar colis�es
    private Vector3 originalRotation;
	
    #endregion

    //stomp
    #region enemies
    public float stompForce = 10f; // Ajuste a for�a do salto conforme necess�rio.
    #endregion

    #region states
    [SerializeField] private PlayerStates playerstates;
    //small
    [SerializeField] private Collider2D[] SmallColliders;

    //Big
    [SerializeField] private Collider2D[] BigColliders;
    [SerializeField] private CapsuleCollider2D footCollider;
    [SerializeField] private CapsuleCollider2D footCollider2;
    #endregion
    
    #region knockback

    //KnockBack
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
    //Sticky and Icy Platforms
    public bool isOnStickyPlatform;
    public bool isOnIcePlatform;

    public float iceSlideMaxSpeed = 5f; // velocidade m�xima quando escorregando
    public float iceSlideAccelAmount = 2.5f; // acelera��o quando escorregando
    public float iceSlipFactor = 0.5f;

    public float stickyPlatformSlowdownFactor = 2f;
    #endregion

    #region particles
    //Particles
    public ParticleSystem Bubble;
    private bool WindParticlesPlayNow;
    [SerializeField] private ParticleSystem WindParticles;
    [SerializeField] private ParticleSystem WaterParticles;
    private Vector2 _lastVelocity;

    // Contadores de volumes/contactos sobrepostos (evita desligar estado ao sair de um de varios volumes)
    private int waterVolumeCount;
    private int ladderVolumeCount;
    private int iceContactCount;
    private int stickyContactCount;
    private bool swimBoostHeld;
    private float originalLinearDamping;
    private PhysicsMaterial2D currentFrictionMaterial;
    private bool colliderStateInitialized;
    private bool appliedIsSmall;
    private RigidbodyConstraints2D constraintsBeforeFreeze;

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

    void Start()
    {
        if (instance == null)
        { 
            instance = this;
        }

        if (UserInput.instance != null) UserInput.instance.EnableInput();
        originalParent = transform.parent;
        // Inicialize a c�mera ou realize outras a��es, se necess�rio.
        if (CameraZoom.instance != null)
        {
            CameraZoom.instance.playerRb = RB;
            CameraZoom.instance.playerObject = RB.gameObject;
            // Configura o follow do CinemachineVirtualCamera para seguir o jogador
            CameraZoom.instance._vCam.Follow = CameraZoom.instance.playerObject.transform;
            CameraZoom.instance.AdjustGridColliderSize();
        }
        vecGravity = new Vector2(0, -Physics2D.gravity.y);
        currentMoveSpeed = moveSpeed;
        targetMoveSpeed = moveSpeed;
        normalGravity = sameGravityPlayer > 0f ? sameGravityPlayer
            : (RB != null && RB.gravityScale > 0f ? RB.gravityScale : 1f);
        if (coyoteTime <= 0f) coyoteTime = 0.12f;
        if (jumpBufferTime <= 0f) jumpBufferTime = 0.12f;
        if (SwimSpeed <= 0f) SwimSpeed = 4f;
        if (RotationSpeed <= 0f) RotationSpeed = 540f;
        if (upSpeed <= 0f) upSpeed = 3f;
        if (RB != null) originalLinearDamping = RB.linearDamping;
        originalRotation = transform.eulerAngles;
        stopPlayer = false;

        ApplyPlayerSizeState(playerstates == null || playerstates.isSmall, true);
    }

    void Update()
    {
        if (RB == null) return;
        Vector2 moveVector = Vector2.zero;
        if (UserInput.instance != null)
            moveVector = UserInput.instance.GetMoveInput();
        
        moveInput = moveVector.x;
        moveInputUp = moveVector.y;




        // Friccao e gerida num unico sitio (FixedUpdate), para nao lutar entre Update/FixedUpdate.

        //fix player rotation on platform rotation
        if (!Swimming)
        {
            if (PlayerTrans == null) PlayerTrans = transform;
            Vector3 eulers = PlayerTrans.eulerAngles;
            PlayerTrans.eulerAngles = new Vector3(eulers.x, eulers.y, zRotation);
        }

        #region PlayerStates
        // So reaplica colliders/tamanhos quando o estado muda (nao todos os frames).
        // Crescer small->big espera por espaco livre por cima da cabeca.
        if (playerstates != null)
        {
            bool wantSmall = playerstates.isSmall;
            if (!colliderStateInitialized || wantSmall != appliedIsSmall)
            {
                if (wantSmall || !appliedIsSmall || HasHeadroomToGrow())
                    ApplyPlayerSizeState(wantSmall, false);
            }
        }
        #endregion

        #region checks wall, ground, platforms, water
        // isOnPlatform vem dos contactos de colisao (normal para cima), nao de overlap:
        // encostar de lado a uma plataforma movel ja nao conta como estar em cima dela,
        // e o Rigidbody nunca alterna Kinematic/Dynamic (isso anulava saltos).
        if (groundCheck != null)
        {
            isGrounded = Physics2D.OverlapCapsule(groundCheck.position, sizeCapsule,
                CapsuleDirection2D.Horizontal, angleCapsule,
                whatIsGround | whatIsMovingPlatform);
        }
        isTouchingWater = waterCheck != null &&
            Physics2D.OverlapCircle(waterCheck.position, 0.2f, whatIsWater);
        #endregion
        // Verifica se o jogador est� colidindo com uma parede
        IsCollidingWithWall();

        if (!autoMovementEnabled && UserInput.instance != null)
        {
            if (!isWallJumping && !stopPlayer)
            {
                if (moveInput < 0)
                {
                    Turn(true); // Vire para a esquerda
                }
                else if (moveInput > 0)
                {
                    Turn(false); // Vire para a direita
                }
            }

            #region coyote
            if (isGrounded)
            {
                coyoteTimeCounter = coyoteTime;
            }
            else
            {
                coyoteTimeCounter -= Time.deltaTime;
            }
            #endregion

            #region Jump
            // Edge-detection unificada teclado/mobile + jump buffer:
            // premir um instante antes de aterrar ja nao perde o salto, e o
            // coyote e consumido ao saltar (sem segundo salto no ar).
            bool mobileJumpPressedNow = UserInput.instance.jumpButtonPressed;
            bool jumpPressedThisFrame =
                UserInput.instance.playerMoveAndExtraActions.PlayerActions.Jump.WasPressedThisFrame() ||
                (mobileJumpPressedNow && !mobileJumpWasPressed &&
                 Time.time > lastMobileJumpTime + mobileJumpBufferTime);
            mobileJumpWasPressed = mobileJumpPressedNow;

            if (jumpPressedThisFrame)
                jumpBufferCounter = jumpBufferTime;
            else if (jumpBufferCounter > 0f)
                jumpBufferCounter -= Time.deltaTime;

            if (jumpBufferCounter > 0f && !Swimming && !stopPlayer)
            {
                if (isGrounded || coyoteTimeCounter > 0f)
                {
                    jump = true;
                    RB.linearVelocity = new Vector2(RB.linearVelocity.x, jumpPower);
                    jumpTimeCounter = 0;
                    coyoteTimeCounter = 0f;
                    jumpBufferCounter = 0f;
                    lastMobileJumpTime = Time.time;
                    PlayJumpSound();
                }
                else if (isClimbing)
                {
                    jump = true;
                    RB.linearVelocity = new Vector2(RB.linearVelocity.x, jumpPower);
                    jumpTimeCounter = 0;
                    isClimbing = false;
                    jumpBufferCounter = 0f;
                    lastMobileJumpTime = Time.time;
                    PlayJumpSound();
                }
                // Wall jump consome o buffer em WallJump(), chamado abaixo.
            }

            bool jumpReleasedThisFrame =
                UserInput.instance.playerMoveAndExtraActions.PlayerActions.Jump.WasReleasedThisFrame() ||
                UserInput.instance.jumpButtonReleased;
            if (jumpReleasedThisFrame && jump && !Swimming)
            {
                // Salto variavel: largar cedo corta a subida (uma so vez, via flag jump).
                jump = false;
                jumpTimeCounter = 0;
                if (RB.linearVelocity.y > 0)
                    RB.linearVelocity = new Vector2(RB.linearVelocity.x, RB.linearVelocity.y * 0.6f);
            }
            #endregion
            #region shoot
            if (UserInput.instance.playerMoveAndExtraActions.PlayerActions.Shoot.IsPressed()
                || UserInput.instance.shootButtonPressed)
            {
                jumpBoost = true;
                speedBoost = true;
                targetMoveSpeed = boostSpeed;
            }
            if (UserInput.instance.playerMoveAndExtraActions.PlayerActions.Shoot.WasReleasedThisFrame()
                || UserInput.instance.shootButtonReleased)
            {
                jumpBoost = false;
                speedBoost = false;
                targetMoveSpeed = moveSpeed;
            }
            #endregion
            // Interpola��o suave da velocidade atual em rela��o � velocidade alvo
            currentMoveSpeed = Mathf.SmoothDamp(currentMoveSpeed, targetMoveSpeed, ref moveSpeedSmoothVelocity, speedChangeSmoothTime);

            WallJump();

            #region climb ladder
            if (isOnLadder && Mathf.Abs(moveInputUp) > 0)
            {
                isClimbing = true;
            }
            #endregion
            #region swim
            // A velocidade de natacao e aplicada no FixedUpdate (velocity do
            // Rigidbody); aqui so guardamos direcao/boost e rodamos o sprite.
            // transform.Translate contornava a fisica e atravessava paredes.
            if (Swimming && !stopPlayer)
            {
                swimBoostHeld =
                    UserInput.instance.playerMoveAndExtraActions.PlayerActions.Jump.IsPressed() ||
                    UserInput.instance.jumpButtonPressed;
                swimMoveDirection = new Vector2(moveInput, moveInputUp);
                if (swimMoveDirection.sqrMagnitude > 0.0001f)
                {
                    Quaternion toRotation = Quaternion.LookRotation(Vector3.forward, swimMoveDirection.normalized);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, toRotation, RotationSpeed * Time.deltaTime);
                }
                // Sair da agua: salto premido perto da superficie ou a nadar para cima.
                canJumpingOutOfWater = swimBoostHeld && (isTouchingWater || moveInputUp > 0f);
            }
            else
            {
                swimBoostHeld = false;
                swimMoveDirection = Vector2.zero;
            }

            // Verifica colis�es para cada dire��o separadamente
            bool castHitAny = false;
            if (afterWaterOutside && castOrigin != null)
            {
                castHitAny =
                    Physics2D.BoxCast(castOrigin.position, castSize, 0f, Vector2.down, 0.01f, whatIsHit).collider != null ||
                    Physics2D.BoxCast(castOrigin.position, castSize, 0f, Vector2.up, 0.01f, whatIsHit).collider != null ||
                    Physics2D.BoxCast(castOrigin.position, castSize, 0f, Vector2.left, 0.01f, whatIsHit).collider != null ||
                    Physics2D.BoxCast(castOrigin.position, castSize, 0f, Vector2.right, 0.01f, whatIsHit).collider != null;
            }

            if (isHeadFirst && !isGrounded && RB.linearVelocity.y < 0 && !Swimming && !isWallJumping && !isOnLadder && afterWaterOutside)
            {

                if (moveInput != 0)
                {
                    float targetRotationZ = moveInput < 0 ? -180f : 180f;
                    Quaternion targetRotation = Quaternion.Euler(0f, 0f, targetRotationZ);
                    transform.rotation = Quaternion.Lerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);

                }
                else
                {
                    Quaternion targetRotation = Quaternion.Euler(0f, 0f, 180f);
                    transform.rotation = targetRotation;

                }

            }
            if (castHitAny && afterWaterOutside)
            {
                transform.eulerAngles = originalRotation;
                afterWaterOutside = false;
            }
            if (!afterWaterOutside)
            {
                transform.eulerAngles = originalRotation;
            }

            // canJumpWaterNow e so um temporizador de graca apos sair da agua;
            // a gravidade e gerida num unico sitio (FixedUpdate, por estado).
            // Antes, este bloco punha SwimGravity mesmo em terra e lutava com o FixedUpdate.
            if (canJumpWaterNow > 0)
                canJumpWaterNow = Mathf.Max(0f, canJumpWaterNow - Time.deltaTime);

            if (waterExitTime > 0)
            {
                isHeadFirst = true;
                waterExitTime -= Time.deltaTime;
            }

            if (waterExitTime <= 0)
            {
                isHeadFirst = false;
                waterExitTime = 0;
            }

            #endregion
        }
        //Death Animation
        if (isDead)
        {
            deathAnimationTimer += Time.deltaTime;

            // Realize a anima��o de morte aqui, como interpola��o da posi��o do personagem para o centro da tela.

            if (deathAnimationTimer >= deathAnimationDuration)
            {
                // Quando a anima��o de morte estiver completa
                // Ative uma tela de "Game Over" ou execute outras a��es necess�rias
                BackToLife();
            }
        }


    }

    public void EnableAutoMovement()
    {
        autoMovementEnabled = true;
    }

    public void DisableAutoMovement()
    {
        autoMovementEnabled = false;
    }
    public void AutoJump(float jumpForce)
    {
        if (!isGrounded && !isWallSliding) return;

        isAutoJumping = true;

        // Executa o pulo imediatamente
        if (isGrounded || coyoteTimeCounter > 0)
        {
            RB.linearVelocity = new Vector2(RB.linearVelocity.x, jumpForce);
            jumpTimeCounter = 0;

            if (!Swimming) PlayJumpSound();
        }
        else if (isWallSliding)
        {
            // Wall jump automático
            RB.linearVelocity = new Vector2(-wallJumpingDirection * wallJumpingPower.x, wallJumpingPower.y);
        }

        isAutoJumping = false;
    }

    public Coroutine AutoMove(float moveSpeed, bool moveRight, float duration)
    {
        // Cancela movimento automático anterior se existir
        if (autoMoveCoroutine != null)
        {
            StopCoroutine(autoMoveCoroutine);
        }

        autoMoveCoroutine = StartCoroutine(AutoMoveRoutine(moveSpeed, moveRight, duration));
        return autoMoveCoroutine;
    }

    private IEnumerator AutoMoveRoutine(float speed, bool moveRight, float duration)
    {
        isAutoMoving = true;
        float direction = moveRight ? 1f : -1f;

        // Vira o player na direcao correta (Turn() publico e bloqueado em auto-move)
        TurnInternal(!moveRight);

        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            if (!isWallJumping && !Swimming && !isDead && RB != null)
            {
                float platformVelocityX = isOnPlatform && platform != null ? platform.linearVelocity.x : 0f;
                RB.linearVelocity = new Vector2(direction * speed + platformVelocityX, RB.linearVelocity.y);
            }

            elapsedTime += Time.deltaTime;
            yield return null;
        }

        isAutoMoving = false;
    }


    private void FixedUpdate()
    {
        if (RB == null) return;

        // Gravidade gerida num unico sitio, por estado. Antes era escrita no
        // Update e no FixedUpdate com regras contraditorias (ex.: SwimGravity em terra).
        if (stopPlayer)
        {
            // FreezePlayer trata da gravidade/constraints.
        }
        else if (Swimming)
            RB.gravityScale = SwimGravity;
        else if (isClimbing)
            RB.gravityScale = 0f;
        else
            RB.gravityScale = normalGravity;

        if (knockbackTimer > 0)
            knockbackTimer -= Time.fixedDeltaTime;
        knocked = knockbackTimer > 0;

        // Friccao num unico sitio; materiais so sao repostos quando mudam.
        if (isWallSliding)
            AddPlayerFriction2();
        else if (moveInput != 0 && !Swimming)
            RemovePlayerFriction();
        else
            AddPlayerFriction();

        if (!autoMovementEnabled && !knocked && !stopPlayer && !isDead)
        {
            float platformVelocityX = isOnPlatform && platform != null ? platform.linearVelocity.x : 0f;

            if (Swimming)
            {
                // Natacao por velocity: colide com paredes/chao e respeita knockback.
                float speed = swimBoostHeld ? SwimBoostSpeed : SwimSpeed;
                Vector2 direction = swimMoveDirection;
                float magnitude = Mathf.Clamp01(direction.magnitude);
                if (magnitude > 0.0001f)
                    direction = direction.normalized * magnitude;
                RB.linearVelocity = direction * speed;
            }
            else if (isClimbing)
            {
                RB.linearVelocity = new Vector2(moveInput * currentMoveSpeed, moveInputUp * upSpeed);
            }
            else if (!isWallJumping)
            {
                // Walk (plataforma movel soma a sua velocidade, sem parenting/Kinematic)
                if (isOnIcePlatform && isGrounded)
                {
                    float targetVelocity = Mathf.Clamp(moveInput * iceSlideMaxSpeed,
                        -iceSlideMaxSpeed, iceSlideMaxSpeed) + platformVelocityX;
                    float accel = moveInput == 0f
                        ? iceSlideAccelAmount * Mathf.Max(0.01f, iceSlipFactor)
                        : iceSlideAccelAmount;
                    float newVelocityX = Mathf.MoveTowards(RB.linearVelocity.x, targetVelocity,
                        accel * Time.fixedDeltaTime);
                    // Particulas ao inverter direcao no gelo (_lastVelocity agora e atualizado)
                    if (WaterParticles != null && Mathf.Abs(_lastVelocity.x) > 0.1f &&
                        Mathf.Abs(newVelocityX) > 0.1f &&
                        Mathf.Sign(newVelocityX) != Mathf.Sign(_lastVelocity.x))
                    {
                        WaterParticles.transform.rotation = Quaternion.Euler(0, 178.554f,
                            facingRight ? 38.72f : 139.186f);
                        WaterParticles.Play();
                    }
                    RB.linearVelocity = new Vector2(newVelocityX, RB.linearVelocity.y);
                }
                else if (isOnStickyPlatform && isGrounded)
                {
                    // stickyPlatformSlowdownFactor > 1 significa mais lento: divide, nao multiplica.
                    float slowdown = Mathf.Max(0.01f, stickyPlatformSlowdownFactor);
                    RB.linearVelocity = new Vector2(
                        moveInput * currentMoveSpeed / slowdown + platformVelocityX,
                        RB.linearVelocity.y);
                }
                else
                {
                    RB.linearVelocity = new Vector2(
                        moveInput * currentMoveSpeed + platformVelocityX,
                        RB.linearVelocity.y);
                }
            }
            // isWallJumping: nao sobrescrever a velocity do wall jump neste passo.
        }

        // Gravidade extra de salto/queda com o passo fixo (antes Time.deltaTime:
        // dependia dos FPS de render) e nunca a nadar/escalar.
        if (!Swimming && !isClimbing && !stopPlayer)
        {
            jumpTime = jumpBoost && !isDead ? boostedJumpTime : normalJumpTime;
            if (RB.linearVelocity.y > 0 && jump)
            {
                jumpTimeCounter += Time.fixedDeltaTime;
                if (jumpTimeCounter > jumpTime)
                    jump = false;
                float t = jumpTime > 0f ? jumpTimeCounter / jumpTime : 1f;
                float currentJumpM = t > 0.5f ? jumpMultiplier * (1f - t) : jumpMultiplier;
                RB.linearVelocity += vecGravity * currentJumpM * Time.fixedDeltaTime;
            }
            if (RB.linearVelocity.y < 0)
                RB.linearVelocity += vecGravity * (fallMultiplier - 1.0f) * Time.fixedDeltaTime;
        }

        // Wall slide no passo de fisica, sem exigir input direcional.
        if (!autoMovementEnabled)
            WallSlide();

        _lastVelocity = RB.linearVelocity;
    }

    public void FreezePlayer()
    {
        if (RB == null) return;
        constraintsBeforeFreeze = RB.constraints;
        RB.constraints = RigidbodyConstraints2D.FreezePositionY;
        RB.freezeRotation = true;
        stopPlayer = true;
        vecGravity = new Vector2(0, -Physics2D.gravity.y);
        RB.gravityScale = 0;
        if (UserInput.instance != null) UserInput.instance.DisableInput();
    }
    public void UnFreezePlayer()
    {
        if (RB == null) return;
        // Repoem as constraints que existiam antes do freeze (nao so FreezePositionY).
        RB.constraints = constraintsBeforeFreeze;
        RB.freezeRotation = true;
        stopPlayer = false;
        RB.gravityScale = normalGravity;
        if (UserInput.instance != null) UserInput.instance.EnableInput();
    }
    public void ApplyKnockBack(float knockbackForce, float knockbackDuration, float knockbackUpForce, bool knockFromRight)
    {
        if (RB == null) return;
        KnockBackCount = knockbackDuration;
        KnockFromRight = knockFromRight;
        knockbackTimer = knockbackDuration;
        // NOTA: convencao existente mantida (knockFromRight=true empurra para a direita);
        // confirmar com quem chama antes de inverter.
        Vector2 knockbackDirection = knockFromRight ? Vector2.right : Vector2.left;
        // Impulso vertical sem stacking: nunca soma por cima de uma subida ja maior.
        float newVelocityY = knockbackUpForce > 0f
            ? Mathf.Max(RB.linearVelocity.y, knockbackUpForce)
            : RB.linearVelocity.y + knockbackUpForce;
        RB.linearVelocity = new Vector2(knockbackDirection.x * knockbackForce, newVelocityY);
    }

    public void Turn(bool faceRight)
    {
        if (autoMovementEnabled) return;
        TurnInternal(faceRight);
    }

    // NOTA: facingRight tem semantica invertida face ao nome (input esquerda ->
    // Turn(true) -> facingRight=true) e ha consumidores externos
    // (PlayerMapController). Mantida de proposito; nao trocar sem auditar todos.
    private void TurnInternal(bool faceRight)
    {
        if (facingRight != faceRight)
        {
            transform.localScale = new Vector3(-transform.localScale.x, transform.localScale.y, transform.localScale.z);
            facingRight = faceRight;
        }
    }

    private void PlayJumpSound()
    {
        if (AudioManager.instance != null && FMODEvents.instance != null)
            AudioManager.instance.PlayOneShot(FMODEvents.instance.playerJump, transform.position);
    }

    // Colliders small/big: valores reconciliados com os que o Update aplicava
    // em jogo (footCollider2 small 0.35 / big 0.5929367); os do Start eram codigo morto.
    private void ApplyPlayerSizeState(bool isSmall, bool force)
    {
        if (!force && colliderStateInitialized && appliedIsSmall == isSmall) return;
        appliedIsSmall = isSmall;
        colliderStateInitialized = true;
        if (isSmall)
        {
            sizeCapsule = new Vector2(0.37f, 0.14f);
            if (footCollider != null)
                footCollider.size = new Vector2(0.33f, footCollider.size.y);
            if (footCollider2 != null)
                footCollider2.size = new Vector2(0.35f, footCollider2.size.y);
            SetCollidersEnabled(BigColliders, false);
            SetCollidersEnabled(SmallColliders, true);
        }
        else
        {
            sizeCapsule = new Vector2(0.55f, 0.14f);
            if (footCollider != null)
                footCollider.size = new Vector2(0.5945079f, footCollider.size.y);
            if (footCollider2 != null)
                footCollider2.size = new Vector2(0.5929367f, footCollider2.size.y);
            SetCollidersEnabled(SmallColliders, false);
            SetCollidersEnabled(BigColliders, true);
        }
        // Material de friccao tem de ser reaplicado aos colliders recem-ativados.
        PhysicsMaterial2D material = currentFrictionMaterial;
        currentFrictionMaterial = null;
        if (material != null) ApplyFrictionMaterial(material);
    }

    private void SetCollidersEnabled(Collider2D[] colliders, bool enabled)
    {
        if (colliders == null) return;
        foreach (Collider2D collider in colliders)
            if (collider != null) collider.enabled = enabled;
    }

    private bool HasHeadroomToGrow()
    {
        // Espaco livre acima dos pes para crescer small->big sem ficar preso.
        Vector2 origin = groundCheck != null ? (Vector2)groundCheck.position : (Vector2)transform.position;
        return Physics2D.OverlapCircle(origin + Vector2.up * 1.1f, 0.25f, whatIsGround) == null;
    }

    #region MovingPlatformsParents
    public void SetPlayerParent(Transform newParent)
    {
        transform.parent = newParent;
    }
    public void ResetPlayerParent()
    {
        transform.parent = originalParent;
    }
    #endregion

    public void AddPlayerFriction2() => ApplyFrictionMaterial(withFriction2);
    public void AddPlayerFriction() => ApplyFrictionMaterial(withFriction);
    public void RemovePlayerFriction() => ApplyFrictionMaterial(noFriction);

    private void ApplyFrictionMaterial(PhysicsMaterial2D material)
    {
        if (material == null || material == currentFrictionMaterial) return;
        currentFrictionMaterial = material;
        if (RB != null) RB.sharedMaterial = material;
        if (footCollider != null) footCollider.sharedMaterial = material;
        if (footCollider2 != null) footCollider2.sharedMaterial = material;
        SetCollidersMaterial(BigColliders, material);
        SetCollidersMaterial(SmallColliders, material);
    }

    private void SetCollidersMaterial(Collider2D[] colliders, PhysicsMaterial2D material)
    {
        if (colliders == null) return;
        foreach (Collider2D collider in colliders)
            if (collider != null) collider.sharedMaterial = material;
    }

    #region WallJumping
    private void WallSlide()
    {
        // Chamado no FixedUpdate. Sem exigir input: largar o direcional
        // encostado a parede ja nao cancela o slide.
        if (IsCollidingWithWall() && !isGrounded && !Swimming && !isWallJumping)
        {
            isWallSliding = true;
            if (RB.linearVelocity.y < -wallSlidingSpeed)
                RB.linearVelocity = new Vector2(RB.linearVelocity.x, -wallSlidingSpeed);
        }
        else
        {
            isWallSliding = false;
        }
    }
    private bool IsCollidingWithWall()
    {
        return wallCheck != null &&
            Physics2D.OverlapCircle(wallCheck.position, rayDistance, whatIsWall);
    }
    private bool IsCollidingWithNormalWall()
    {
        return wallCheck != null &&
            Physics2D.OverlapCircle(wallCheck.position, rayDistance, whatIsGround);
    }
    private void WallJump()
    {
        if (isWallSliding)
        {
            isWallJumping = false;
            wallJumpingDirection = -Mathf.Sign(transform.localScale.x);
            wallJumpingCounter = wallJumpingTime;
            CancelInvoke(nameof(StopWallJumping));
        }
        else if (wallJumpingCounter > 0f)
        {
            // O contador expira tambem fora da parede (sem wall jump "guardado").
            wallJumpingCounter -= Time.deltaTime;
        }

        // Consome o jump buffer (edge-detection teclado/mobile ja feita no Update):
        // segurar o botao mobile ja nao repete wall jumps.
        if (jumpBufferCounter > 0f && wallJumpingCounter > 0f && !Swimming && !isGrounded && !stopPlayer)
        {
            // Boost testado ANTES de zerar o contador (antes nunca disparava).
            bool boosted = UserInput.instance != null &&
                (UserInput.instance.playerMoveAndExtraActions.PlayerActions.Shoot.IsPressed() ||
                 UserInput.instance.shootButtonPressed);
            Vector2 power = boosted ? wallJumpingBoostPower : wallJumpingPower;

            isWallJumping = true;
            isWallSliding = false;
            wallJumpingCounter = 0f;
            jumpBufferCounter = 0f;
            jump = false;
            RB.linearVelocity = new Vector2(wallJumpingDirection * power.x, power.y);

            if (Mathf.Sign(transform.localScale.x) != wallJumpingDirection)
            {
                transform.localScale = new Vector3(-transform.localScale.x, transform.localScale.y, transform.localScale.z);
                facingRight = !facingRight;
            }
            CancelInvoke(nameof(StopWallJumping));
            Invoke(nameof(StopWallJumping), wallJumpingDuration);
        }
    }

    private void StopWallJumping()
    {
        isWallJumping = false;
    }

    private void SetCollidersTrigger(Collider2D[] colliders, bool isTrigger)
    {
        if (colliders == null) return;
        foreach (Collider2D collider in colliders)
            if (collider != null) collider.isTrigger = isTrigger;
    }

    public void PlayerDie()
    {
        /*/Quando o personagem morrer, desativa o Rigidbody para evitar que ele seja afetado pela f�sica do jogo.
        Ativa a anima��o para o personagem est� morto.
Alterar os colisores do personagem para Trigger para garantir que ele n�o colida com outros objetos durante a anima��o.
Inicie a anima��o de morte.
Durante a anima��o de morte,  mover o GameObject do personagem para o centro da tela.
        Usar uma abordagem de interpola��o suave, como a fun��o Vector3.Lerp, para animar o movimento.
Quando a anima��o de morte estiver completa e o personagem estiver no centro da tela, voc� pode realizar qualquer a��o adicional necess�ria, 
        como exibir uma tela de "Game Over" ou permitir que o jogador reinicie o jogo.
       
        /*/
        if (!isDead)
        {
            isDead = true; 
            if (PlayerAnimatorController.instance != null)
                PlayerAnimatorController.instance.PlayDeathAnimation();

            // Desativar o Rigidbody para parar a f�sica
            if (RB != null) { RB.simulated = false; RB.linearVelocity = Vector2.zero; }

            // Defina todos os colisores como Trigger
            SetCollidersTrigger(SmallColliders, true);
            SetCollidersTrigger(BigColliders, true);
            if (footCollider != null) footCollider.isTrigger = true;
            if (footCollider2 != null) footCollider2.isTrigger = true;
        }
    }
    public void BackToLife()
    {
        if (isDead)
        {
            isDead = false;
            if (PlayerAnimatorController.instance != null)
                PlayerAnimatorController.instance.StopDeathAnimation();

            // Reativar o Rigidbody para permitir que o personagem seja afetado pela f�sica novamente
            if (RB != null) RB.simulated = true;

            // Defina todos os colisores como Trigger
            SetCollidersTrigger(SmallColliders, false);
            SetCollidersTrigger(BigColliders, false);
            if (footCollider != null) footCollider.isTrigger = false;
            if (footCollider2 != null) footCollider2.isTrigger = false;
        }
    }


    #endregion

    #region finishline
    public void StartFinishSequence(bool moveRight)
    {
        isFinishing = true;

        //UserInput.instance.DisableInput();

        // Stop any existing movement
        RB.linearVelocity = new Vector2(0, 0);

        // Notify animator
        if (PlayerAnimatorController.instance != null)
            PlayerAnimatorController.instance.SetFinishState(true);

        StartCoroutine(FinishMovement(moveRight));

        // Disable other systems
        DisableOtherSystems();
    }
    private IEnumerator FinishMovement(bool moveRight)
    {
        // Usa o sistema de auto movimento para a sequência de finalização
        EnableAutoMovement();

        AutoJump(4);
        yield return AutoMove(2, moveRight, 6); // Aguarda o fim da movimentação automática
        yield return null;
        

        // Finaliza o movimento automático
        DisableAutoMovement();

        // Resto da lógica de finalização
        RB.linearVelocity = Vector2.zero;
        if (PlayerAnimatorController.instance != null)
            PlayerAnimatorController.instance.SetFinishState(false);
        //UserInput.instance.EnableInput();
    }
    private void DisableOtherSystems()
    {
        jump = false;
        isWallJumping = false;
        isClimbing = false;
        Swimming = false;
        mobileJumpWasPressed = false;
    }
    #endregion

    #region debug
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        if (groundCheck != null)
            Gizmos.DrawWireCube(groundCheck.position, new Vector3(sizeCapsule.x, sizeCapsule.y, 0.1f));

        // Define o tamanho e a posi��o de origem do raio
        float raycastDistance = 0.5f; // Dist�ncia do raio para detectar a colis�o com a parede
        Vector2 raycastOrigin = transform.position; // Posi��o de origem do raio

        // Desenha o raio
        Gizmos.DrawRay(raycastOrigin, transform.right * raycastDistance);

        //Ground check after outside water   
        // Desenha os raycasts adicionais
        Gizmos.color = Color.blue;

        // Raio para baixo
        if (castOrigin == null) return;
        Gizmos.DrawRay(castOrigin.position, Vector2.down * 0.01f);
        Gizmos.DrawWireCube(castOrigin.position + Vector3.down * 0.01f, new Vector3(castSize.x, 0.01f, castSize.y));

        // Raio para cima
        Gizmos.DrawRay(castOrigin.position, Vector2.up * 0.01f);
        Gizmos.DrawWireCube(castOrigin.position + Vector3.up * 0.01f, new Vector3(castSize.x, 0.01f, castSize.y));

        // Raio para a esquerda
        Gizmos.DrawRay(castOrigin.position, Vector2.left * 0.01f);
        Gizmos.DrawWireCube(castOrigin.position + Vector3.left * 0.01f, new Vector3(0.01f, castSize.y, castSize.x));

        // Raio para a direita
        Gizmos.DrawRay(castOrigin.position, Vector2.right * 0.01f);
        Gizmos.DrawWireCube(castOrigin.position + Vector3.right * 0.01f, new Vector3(0.01f, castSize.y, castSize.x));

    }
    #endregion

    #region Triggers
    // Volumes sobrepostos usam contadores: sair de um volume nao desliga o
    // estado se ainda estivermos dentro de outro do mesmo tipo.
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Ladder"))
        {
            ladderVolumeCount++;
            isOnLadder = true;
        }
        if (collision.gameObject.CompareTag("water"))
        {
            waterVolumeCount++;
            afterWaterOutside = true;
            isOnWater = true;
            if (waterVolumeCount == 1 && RB != null)
            {
                Swimming = true;
                jump = false;
                // Entrada suave: amortece a queda em vez de zerar a velocidade.
                RB.linearVelocity = new Vector2(RB.linearVelocity.x,
                    Mathf.Max(RB.linearVelocity.y, -2f));
                // Damping moderado; a velocity de natacao e controlada no FixedUpdate.
                RB.linearDamping = Mathf.Max(originalLinearDamping, 1f);
            }
        }
    }
    private void OnTriggerStay2D(Collider2D collision)
    {
        if (collision.gameObject.CompareTag("water"))
        {
            isOnWater = true;
            afterWaterOutside = true;
            if (waterVolumeCount > 0) Swimming = true;
        }
        if (collision.CompareTag("Ladder") && ladderVolumeCount > 0)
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

        if (collision.gameObject.CompareTag("water"))
        {
            waterVolumeCount = Mathf.Max(0, waterVolumeCount - 1);
            if (waterVolumeCount > 0) return; // ainda dentro de outro volume de agua

            isOnWater = false;
            Swimming = false;
            swimBoostHeld = false;
            if (RB != null)
            {
                RB.gravityScale = normalGravity;
                RB.linearDamping = originalLinearDamping;
                if (canJumpingOutOfWater && canJumpWaterNow <= 0f)
                {
                    canJumpWaterNow = 1.5f;
                    transform.localRotation = Quaternion.Euler(0, 0, 0);
                    canJumpingOutOfWater = false;
                    RB.linearVelocity = new Vector2(RB.linearVelocity.x, waterJumpForce);
                    waterExitTime = 1f;
                }
            }
        }
    }
    #endregion
    #region Colliders
    // Contacto "por cima": normal a apontar para cima (player pousado no objeto).
    // Tocar de lado/por baixo ja nao conta como estar sobre gelo/sticky/plataforma.
    private bool HasUpwardContact(Collision2D collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y > 0.5f)
                return true;
        }
        return false;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        bool onTop = HasUpwardContact(collision);
        if (!onTop) return;

        if (collision.gameObject.CompareTag("StickyPlatform"))
        {
            stickyContactCount++;
            isOnStickyPlatform = true;
        }
        if (collision.gameObject.CompareTag("IcePlatform"))
        {
            iceContactCount++;
            isOnIcePlatform = true;
        }
        if (collision.gameObject.CompareTag("MovingPlatform"))
        {
            // Sem parenting nem Kinematic: a velocidade da plataforma e somada
            // no FixedUpdate, o que nao distorce escala/rotacao nem anula saltos.
            isOnPlatform = true;
            currentPlatform = collision.transform;
            platform = collision.rigidbody; // pode ser null; usos estao protegidos
        }
    }
    private void OnCollisionStay2D(Collision2D collision)
    {
        if (!HasUpwardContact(collision)) return;
        if (collision.gameObject.CompareTag("StickyPlatform") && stickyContactCount > 0)
            isOnStickyPlatform = true;
        if (collision.gameObject.CompareTag("IcePlatform") && iceContactCount > 0)
            isOnIcePlatform = true;
        if (collision.gameObject.CompareTag("MovingPlatform"))
        {
            isOnPlatform = true;
            currentPlatform = collision.transform;
            platform = collision.rigidbody;
        }
    }
    private void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("StickyPlatform"))
        {
            stickyContactCount = Mathf.Max(0, stickyContactCount - 1);
            isOnStickyPlatform = stickyContactCount > 0;
        }
        if (collision.gameObject.CompareTag("IcePlatform"))
        {
            iceContactCount = Mathf.Max(0, iceContactCount - 1);
            isOnIcePlatform = iceContactCount > 0;
        }
        if (collision.transform == currentPlatform)
        {
            isOnPlatform = false;
            currentPlatform = null;
            platform = null;
        }
    }
    #endregion
}
