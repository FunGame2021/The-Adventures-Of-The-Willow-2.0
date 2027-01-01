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
    [SerializeField] private string[] idleAnimationTriggers = { "Idle", "Idle2", "Idle3" };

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
    private bool isNearGround = false;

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
            // "Idle" e um Trigger no Willow.controller (nao um Bool).
            animationPlayer.SetTrigger("Idle");
        }
    }

    private void ResetAllAnimations()
    {
        if (animationPlayer == null) return;
        // So bools: os triggers Idle/Idle2/Idle3 nao sao repostos aqui porque
        // este reset corre todos os frames e as transicoes de idle tem exit
        // time (o trigger tem de ficar pendente ate la).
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
        // Idle/Idle2/Idle3 sao todos Triggers no Willow.controller.
        if (idleAnimationTriggers != null && idleAnimationTriggers.Length > 0)
        {
            int randomIndex = Random.Range(0, idleAnimationTriggers.Length);
            if (!string.IsNullOrEmpty(idleAnimationTriggers[randomIndex]))
                animationPlayer.SetTrigger(idleAnimationTriggers[randomIndex]);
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
            UpdateGroundAnimations();
        }
        else
        {
            UpdateAirAnimations();
        }
    }

    private void UpdateSwimAnimations()
    {
        bool isMoving = PlayerController.instance.moveInput != 0 || PlayerController.instance.moveInputUp != 0;
        animationPlayer.SetBool(isMoving ? "Swim" : "IdleSwim", true);
    }

    private void UpdateClimbAnimations()
    {
        bool isClimbing = PlayerController.instance.moveInputUp != 0;
        animationPlayer.SetBool(isClimbing ? "Climbing" : "ClimbingIdle", true);
    }

    private void UpdateGroundAnimations()
    {
        bool isMoving = Mathf.Abs(PlayerController.instance.RB.linearVelocity.x) > movementThreshold &&
                       Mathf.Abs(PlayerController.instance.moveInput) > inputThreshold;

        // "Idle" e Trigger, nao Bool: parado nao se poe bool nenhum, quem
        // trata do idle e o HandleIdleAnimations() com os triggers.
        if (isMoving)
            animationPlayer.SetBool("Walking", true);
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
            // Nota: FallingVEnd/FallingHEnd existem como Trigger no
            // Willow.controller mas nenhuma transicao os usa; os estados
            // de aterragem entram quando FallingV/FallingH passam a false.
            // Por isso nao se disparam esses triggers (ficariam pendentes).
            if (isMovingHorizontally)
            {
                animationPlayer.SetBool("FallingH", true);
            }
            else
            {
                animationPlayer.SetBool("FallingV", true);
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
        }
    }

    public void OnIdleAnimationEnd() => hasRandomizedIdle = false;

    public void PlayDeathAnimation()
    {
        if (animationPlayer == null) return;
        ResetAllAnimations();
        // O Willow.controller nao tem parametro nem estado de morte ("dead"
        // nao existe): a morte e tratada no PlayerController (RB.simulated
        // = false + timer). Aqui so se limpam triggers pendentes para nao
        // dispararem depois do respawn.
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
        // Volta ao idle base no respawn (Idle e Trigger).
        animationPlayer.SetTrigger("Idle");
        hasRandomizedIdle = false;
    }
}