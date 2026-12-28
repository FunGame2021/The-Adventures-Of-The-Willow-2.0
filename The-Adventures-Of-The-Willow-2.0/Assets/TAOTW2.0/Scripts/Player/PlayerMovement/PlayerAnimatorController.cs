using UnityEngine;
using System.Collections;

public class PlayerAnimatorController : MonoBehaviour
{
    public static PlayerAnimatorController instance;

    [Header("Animation References")]
    [SerializeField] private Animator animationPlayer;
    [SerializeField] private ParticleSystem getPowerUp;

    [Header("Idle Animations")]
    [SerializeField] private int numberOfIdleAnimations = 3;
    [SerializeField] private string[] idleAnimationTriggers = { "Idle2", "Idle3" };

    private bool hasRandomizedIdle = false;
    private bool isIdle;
    private bool wasMovingBeforeJump = false;
    private float movementThreshold = 0.1f;
    private float inputThreshold = 0.2f;

    [Header("Fall Detection")]
    [SerializeField] private float fallSpeedThreshold = -1f; // Ajustado para melhor detecção
    [SerializeField] private float groundCheckDistance = 0.5f; // Distância reduzida
    [SerializeField] private LayerMask groundLayer;
    private bool wasFalling = false;
    private bool wasNearGround = false;
    private bool isNearGround = false;
    private bool triggerLock = false; // Evita múltiplos triggers

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
    }

    public void SetFinishState(bool isFinishing)
    {
        if (animationPlayer == null) return;
        if (isFinishing)
        {
            ResetAllAnimations();
            animationPlayer.SetBool("Walking", true);
        }
        else
        {
            ResetAllAnimations();
            animationPlayer.SetBool("Idle", true);
        }
    }

    private void ResetAllAnimations()
    {
        if (animationPlayer == null) return;
        // Idle tambem e reposto (antes ficava true para sempre). "dead" NAO:
        // este reset corre todos os frames e cancelaria a animacao de morte;
        // dead e reposto em StopDeathAnimation().
        animationPlayer.SetBool("Idle", false);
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
    // Adicionar no OnDrawGizmos para visualização (opcional)
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawLine(transform.position, transform.position + Vector3.down * groundCheckDistance);
    }
    void Update()
    {
        if (animationPlayer == null || PlayerController.instance == null ||
            PlayerController.instance.RB == null) return;
        if (PlayerController.instance.isFinishing) return;

        // Atualiza o estado de movimento antes do salto
        if (PlayerController.instance.isGrounded)
        {
            wasMovingBeforeJump = Mathf.Abs(PlayerController.instance.RB.linearVelocity.x) > movementThreshold ||
                                Mathf.Abs(PlayerController.instance.moveInput) > inputThreshold;
        }

        UpdateMovementAnimations();

        // Só verifica animações idle se não estiver em movimento
        if (PlayerController.instance.isGrounded &&
           !PlayerController.instance.Swimming &&
           !PlayerController.instance.isOnWater &&
           Mathf.Abs(PlayerController.instance.RB.linearVelocity.x) < movementThreshold &&
           Mathf.Abs(PlayerController.instance.moveInput) < inputThreshold)
        {
            HandleIdleAnimations();
        }
        else
        {
            // Ao sair do idle, a proxima paragem volta a sortear a variacao.
            hasRandomizedIdle = false;
        }
    }

    private void HandleIdleAnimations()
    {
        if (!hasRandomizedIdle)
        {
            PlayRandomIdleAnimation();
        }
    }

    private void PlayRandomIdleAnimation()
    {
        // "Idle" e um bool neste Animator; um trigger com o mesmo nome nao pode
        // coexistir e falhava em silencio. Filtra-o mesmo que ainda esteja
        // guardado no array serializado da cena/prefab.
        // CONFIRMAR no Animator Controller: Idle=Bool, Idle2/Idle3=Trigger.
        var validTriggers = new System.Collections.Generic.List<string>();
        if (idleAnimationTriggers != null)
        {
            foreach (string trigger in idleAnimationTriggers)
            {
                if (!string.IsNullOrEmpty(trigger) && trigger != "Idle")
                    validTriggers.Add(trigger);
            }
        }
        if (validTriggers.Count > 0)
        {
            int randomIndex = Random.Range(0, validTriggers.Count);
            animationPlayer.SetTrigger(validTriggers[randomIndex]);
        }
        hasRandomizedIdle = true;
    }

    private void UpdateMovementAnimations()
    {
        if (PlayerController.instance.stopPlayer) return;

        bool isGrounded = PlayerController.instance.isGrounded;
        bool isSwimming = PlayerController.instance.Swimming || PlayerController.instance.isOnWater;
        bool isClimbing = PlayerController.instance.isClimbing;

        ResetAllAnimations();

        if (isSwimming)
        {
            UpdateSwimAnimations();
        }
        else if (isClimbing)
        {
            UpdateClimbAnimations();
        }
        else if (isGrounded)
        {
            wasFalling = false;
            wasNearGround = false;
            UpdateGroundAnimations();
        }
        else
        {
            UpdateAirAnimations();
        }
    }

    private void UpdateSwimAnimations()
    {
        bool isMoving = Mathf.Abs(PlayerController.instance.moveInput) > inputThreshold || Mathf.Abs(PlayerController.instance.moveInputUp) > inputThreshold;
        animationPlayer.SetBool(isMoving ? "Swim" : "IdleSwim", true);
    }

    private void UpdateClimbAnimations()
    {
        bool isClimbing = Mathf.Abs(PlayerController.instance.moveInputUp) > inputThreshold;
        animationPlayer.SetBool(isClimbing ? "Climbing" : "ClimbingIdle", true);
    }

    private void UpdateGroundAnimations()
    {
        // Velocity real chega (gelo/plataforma movel sem input nao e Idle);
        // input tambem chega (arrancar contra uma parede mostra Walking).
        bool isMoving = Mathf.Abs(PlayerController.instance.RB.linearVelocity.x) > movementThreshold ||
                       Mathf.Abs(PlayerController.instance.moveInput) > inputThreshold;

        animationPlayer.SetBool(isMoving ? "Walking" : "Idle", true);
        isIdle = !isMoving;
    }

    private void UpdateAirAnimations()
    {
        float velocityY = PlayerController.instance.RB.linearVelocity.y;
        bool isMovingHorizontally = Mathf.Abs(PlayerController.instance.RB.linearVelocity.x) > movementThreshold ||
                                  Mathf.Abs(PlayerController.instance.moveInput) > inputThreshold;

        // Verificação mais precisa do chão
        isNearGround = Physics2D.Raycast(transform.position, Vector2.down, groundCheckDistance, groundLayer);

        bool isFalling = velocityY < fallSpeedThreshold;

        // Resetar estados
        animationPlayer.SetBool("JumpingV", false);
        animationPlayer.SetBool("FallingV", false);
        animationPlayer.SetBool("JumpingH", false);
        animationPlayer.SetBool("FallingH", false);

        if (isFalling)
        {
            if (isMovingHorizontally)
            {
                animationPlayer.SetBool("FallingH", true);

                // Trigger na transicao para perto do chao durante a queda
                // (antes exigia !wasFalling, falso desde o 1o frame de queda).
                if (isNearGround && !wasNearGround && !triggerLock)
                {
                    animationPlayer.SetTrigger("FallingHEnd");
                    triggerLock = true;
                    StartCoroutine(ResetTriggerLock());
                }
            }
            else
            {
                animationPlayer.SetBool("FallingV", true);

                if (isNearGround && !wasNearGround && !triggerLock)
                {
                    animationPlayer.SetTrigger("FallingVEnd");
                    triggerLock = true;
                    StartCoroutine(ResetTriggerLock());
                }
            }
            wasFalling = true;
        }
        else
        {
            // Estado de subida
            if (isMovingHorizontally)
            {
                animationPlayer.SetBool("JumpingH", true);
            }
            else
            {
                animationPlayer.SetBool("JumpingV", true);
            }
            wasFalling = false;
            triggerLock = false;
        }
        wasNearGround = isNearGround;
    }

    private IEnumerator ResetTriggerLock()
    {
        yield return new WaitForSeconds(0.5f);
        triggerLock = false;
    }
    public void OnIdleAnimationEnd() => hasRandomizedIdle = false;

    public void PlayDeathAnimation()
    {
        if (animationPlayer == null) return;
        ResetAllAnimations();
        animationPlayer.SetBool("dead", true);
    }

    public void StopDeathAnimation()
    {
        if (animationPlayer != null) animationPlayer.SetBool("dead", false);
    }
}