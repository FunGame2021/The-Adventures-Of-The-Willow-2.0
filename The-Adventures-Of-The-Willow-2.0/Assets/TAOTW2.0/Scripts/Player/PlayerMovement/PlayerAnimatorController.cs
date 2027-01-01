using UnityEngine;
using System.Collections;

// Animacoes v3 alinhadas com o Willow.controller real:
// Idle/Idle2/Idle3 sao Trigger; Walking/JumpingV/JumpingH/FallingV/FallingH/
// Climbing/ClimbingIdle/Swim/IdleSwim sao Bool; FallingVEnd/FallingHEnd sao
// Trigger sem transicoes (nao disparar); nao existe parametro de morte.
// Clips existentes: Big tem Run, Small tem Walk (estado Player_Run nas duas
// layers); sem clip de wall slide (reutiliza FallingH) nem de morte.
// Campos serializados e metodos publicos mantem nome e assinatura.
public class PlayerAnimatorController : MonoBehaviour
{
    public static PlayerAnimatorController instance;

    [Header("Animation References")]
    [SerializeField] private Animator animationPlayer;
    [SerializeField] private ParticleSystem getPowerUp;

    [Header("Idle Animations")]
    [SerializeField] private int numberOfIdleAnimations = 3;
    [SerializeField] private string[] idleAnimationTriggers = { "Idle", "Idle2", "Idle3" };

    private bool hasRandomizedIdle = false;
    private bool isIdle;
    private bool wasMovingBeforeJump = false;
    private float movementThreshold = 0.1f;
    private float inputThreshold = 0.2f;

    [Header("Fall Detection")]
    [SerializeField] private float fallSpeedThreshold = -0.35f;
    [SerializeField] private float groundCheckDistance = 0.35f;
    [SerializeField] private LayerMask groundLayer;
    private bool wasFalling = false;
    private bool isNearGround = false;

    [Header("V3 Animation Speed")]
    [SerializeField] private float walkReferenceSpeed = 3.5f;
    [SerializeField] private float swimReferenceSpeed = 5f;

    private bool wasGrounded;
    private bool deathAnimationPlaying;

    private void Awake()
    {
        if (instance == null)
            instance = this;
        if (animationPlayer == null)
            animationPlayer = GetComponentInChildren<Animator>();
    }

    public void SetFinishState(bool isFinishing)
    {
        if (animationPlayer == null) return;
        animationPlayer.speed = 1f;
        if (isFinishing)
        {
            ResetAllAnimations();
            animationPlayer.SetBool("Walking", true);
        }
        else
        {
            ResetAllAnimations();
            animationPlayer.SetTrigger("Idle");
            hasRandomizedIdle = false;
        }
    }

    // Aditivo (novo): particulas de powerup se um dia forem ligadas no prefab.
    public void PlayGetPowerUp()
    {
        if (getPowerUp != null)
            getPowerUp.Play();
    }

    private void ResetAllAnimations()
    {
        if (animationPlayer == null) return;
        animationPlayer.SetBool("Walking", false);
        animationPlayer.SetBool("JumpingV", false);
        animationPlayer.SetBool("FallingV", false);
        animationPlayer.SetBool("JumpingH", false);
        animationPlayer.SetBool("FallingH", false);
        animationPlayer.SetBool("Climbing", false);
        animationPlayer.SetBool("ClimbingIdle", false);
        animationPlayer.SetBool("Swim", false);
        animationPlayer.SetBool("IdleSwim", false);
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawLine(transform.position, transform.position + Vector3.down * groundCheckDistance);
    }

    void Update()
    {
        if (animationPlayer == null || PlayerController.instance == null
            || PlayerController.instance.RB == null)
            return;
        if (PlayerController.instance.isFinishing)
            return;
        if (deathAnimationPlaying)
            return;

        PlayerController player = PlayerController.instance;

        if (player.isGrounded)
        {
            wasMovingBeforeJump = Mathf.Abs(player.RB.linearVelocity.x) > movementThreshold
                || Mathf.Abs(player.moveInput) > inputThreshold;
        }

        // Aterragem: voltar a sortear idle na proxima paragem.
        if (player.isGrounded && !wasGrounded)
            hasRandomizedIdle = false;
        wasGrounded = player.isGrounded;

        UpdateMovementAnimations();

        bool stillOnGround = player.isGrounded
            && !player.Swimming
            && !player.isOnWater
            && Mathf.Abs(player.RB.linearVelocity.x) < movementThreshold
            && Mathf.Abs(player.moveInput) < inputThreshold;

        if (stillOnGround)
        {
            animationPlayer.speed = 1f;
            if (!hasRandomizedIdle)
                PlayRandomIdleAnimation();
        }
        else
        {
            hasRandomizedIdle = false;
        }
    }

    private void PlayRandomIdleAnimation()
    {
        if (idleAnimationTriggers != null && idleAnimationTriggers.Length > 0)
        {
            int count = numberOfIdleAnimations > 0
                ? Mathf.Min(numberOfIdleAnimations, idleAnimationTriggers.Length)
                : idleAnimationTriggers.Length;
            int randomIndex = Random.Range(0, count);
            if (!string.IsNullOrEmpty(idleAnimationTriggers[randomIndex]))
                animationPlayer.SetTrigger(idleAnimationTriggers[randomIndex]);
        }
        hasRandomizedIdle = true;
    }

    private void UpdateMovementAnimations()
    {
        PlayerController player = PlayerController.instance;
        if (player.stopPlayer)
        {
            animationPlayer.speed = 1f;
            return;
        }

        ResetAllAnimations();

        if (player.Swimming || player.isOnWater)
            UpdateSwimAnimations(player);
        else if (player.isClimbing)
            UpdateClimbAnimations(player);
        else if (player.isWallSliding)
            UpdateWallSlideAnimations(player);
        else if (player.isGrounded)
            UpdateGroundAnimations(player);
        else
            UpdateAirAnimations(player);
    }

    private void UpdateSwimAnimations(PlayerController player)
    {
        bool isMoving = Mathf.Abs(player.moveInput) > inputThreshold
            || Mathf.Abs(player.moveInputUp) > inputThreshold
            || player.RB.linearVelocity.magnitude > movementThreshold;
        animationPlayer.SetBool(isMoving ? "Swim" : "IdleSwim", true);
        float reference = swimReferenceSpeed > 0f ? swimReferenceSpeed : 5f;
        animationPlayer.speed = isMoving
            ? Mathf.Clamp(player.RB.linearVelocity.magnitude / reference, 0.8f, 1.6f)
            : 1f;
    }

    private void UpdateClimbAnimations(PlayerController player)
    {
        bool isClimbing = Mathf.Abs(player.moveInputUp) > inputThreshold;
        animationPlayer.SetBool(isClimbing ? "Climbing" : "ClimbingIdle", true);
        animationPlayer.speed = isClimbing
            ? Mathf.Clamp(Mathf.Abs(player.RB.linearVelocity.y) / 3f, 0.7f, 1.3f)
            : 1f;
    }

    private void UpdateWallSlideAnimations(PlayerController player)
    {
        // Sem clip/estado de wall slide no controller: FallingH e o mais
        // proximo (queda encostado a parede, virado para ela pelo flip).
        animationPlayer.SetBool("FallingH", true);
        animationPlayer.speed = 1f;
        wasFalling = true;
    }

    private void UpdateGroundAnimations(PlayerController player)
    {
        bool isMoving = Mathf.Abs(player.RB.linearVelocity.x) > movementThreshold
            && Mathf.Abs(player.moveInput) > inputThreshold;
        isIdle = !isMoving;
        if (isMoving)
        {
            animationPlayer.SetBool("Walking", true);
            float reference = walkReferenceSpeed > 0f ? walkReferenceSpeed : 3.5f;
            // Andar (3.5) = 1x; correr (4.4) acelera o clip Run/Walk.
            animationPlayer.speed = Mathf.Clamp(
                Mathf.Abs(player.RB.linearVelocity.x) / reference, 0.8f, 1.4f);
        }
        else
        {
            animationPlayer.speed = 1f;
        }
        wasFalling = false;
    }

    private void UpdateAirAnimations(PlayerController player)
    {
        float velocityY = player.RB.linearVelocity.y;
        // H/V pela velocidade real: wasMovingBeforeJump ficava preso o
        // salto todo e forcava JumpH mesmo num salto vertical parado.
        bool isMovingHorizontally = Mathf.Abs(player.RB.linearVelocity.x) > 0.35f
            || Mathf.Abs(player.moveInput) > inputThreshold;

        isNearGround = Physics2D.Raycast(transform.position, Vector2.down,
            groundCheckDistance, groundLayer);

        animationPlayer.speed = 1f;

        if (velocityY < fallSpeedThreshold)
        {
            // FallingVEnd/FallingHEnd nao tem transicoes: os estados de
            // aterragem entram quando FallingV/FallingH passam a false.
            animationPlayer.SetBool(isMovingHorizontally ? "FallingH" : "FallingV", true);
            wasFalling = true;
        }
        else if (velocityY > 0.35f)
        {
            animationPlayer.SetBool(isMovingHorizontally ? "JumpingH" : "JumpingV", true);
            wasFalling = false;
        }
        else
        {
            // Apice: manter a familia H/V sem piscar entre jump e fall.
            if (wasFalling)
                animationPlayer.SetBool(isMovingHorizontally ? "FallingH" : "FallingV", true);
            else
                animationPlayer.SetBool(isMovingHorizontally ? "JumpingH" : "JumpingV", true);
        }
    }

    public void OnIdleAnimationEnd() => hasRandomizedIdle = false;

    public void PlayDeathAnimation()
    {
        if (animationPlayer == null) return;
        deathAnimationPlaying = true;
        ResetAllAnimations();
        animationPlayer.speed = 1f;
        // Sem parametro/estado de morte no Willow.controller: limpar
        // triggers pendentes para nao dispararem depois do respawn.
        animationPlayer.ResetTrigger("Idle");
        animationPlayer.ResetTrigger("Idle2");
        animationPlayer.ResetTrigger("Idle3");
        animationPlayer.ResetTrigger("FallingVEnd");
        animationPlayer.ResetTrigger("FallingHEnd");
        hasRandomizedIdle = false;
    }

    public void StopDeathAnimation()
    {
        if (animationPlayer == null) return;
        deathAnimationPlaying = false;
        animationPlayer.SetTrigger("Idle");
        hasRandomizedIdle = false;
    }
}
