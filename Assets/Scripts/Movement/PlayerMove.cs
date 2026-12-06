using System;
using System.Collections;
using UnityEngine;

public class PlayerMove : MonoBehaviour
{
    public Rigidbody2D rb;
    public Transform groundCheck;
    public Transform slideCheck;
    public LayerMask groundLayer;
    public TrailRenderer trailRenderer;
    private CircleCollider2D playerCollider;
    private LevelManager levelManager;
    private PlayerNetwork playerNetwork;
    private PlayerHealth playerHealth;

    // True on the machine that controls this player. Other players' copies skip
    // input and physics; their NetworkTransform moves them instead.
    public bool IsLocallyControlled => playerNetwork == null || playerNetwork.IsLocal;

    //DASHING
    private bool canDash = true;
    private bool isDashing = false;
    private float dashPower = 24f;
    private float dashTime = 0.2f;
    private float dashCooldown = 1f;

    //SLIDING
    private float slideSpeed = 10f;
    private float slideTime = 0.5f;
    private float slideCooldown = 2f;
    private bool canSlide = false;
    [NonSerialized] public bool isSliding = false;
    private Coroutine slidingCoroutine = null;


    //RUNNING UP HILLS FIX
    private float groundProbeDistance = 0.35f;
    private float groundStickSpeed = 2f;
    private float maxSlopeAngle = 60f;
    private bool isJumping;


    //MOVEMENT
    private float horizontal;
    private float speed = 8f;
    private float jumpPower = 16f;
    private float fallGravityMultiplier = 1.5f; // Extra gravity while falling, so jumps don't hang.
    private bool isFacingRight = true;
    [NonSerialized] public bool isMoving = false;

    //KNOCKBACK
    public bool IsKnockedBack => Time.time < knockbackUntil;
    private float knockbackUntil;



    private void Awake()
    {
        playerCollider = GetComponent<CircleCollider2D>();
        levelManager = FindAnyObjectByType<LevelManager>();
        playerNetwork = GetComponent<PlayerNetwork>();
        playerHealth = GetComponent<PlayerHealth>();
    }

    // Dead (waiting to respawn) or game over: no movement input.
    private bool InputBlocked => levelManager.isGameOver || (playerHealth != null && !playerHealth.isAlive);

    public void Update()
    {
        if (!IsLocallyControlled)
        {
            return;
        }

        // Game over or dead: ignore all movement input and let the player come to a stop.
        if (InputBlocked)
        {
            horizontal = 0f;
            return;
        }

        if (isDashing || IsKnockedBack)
        {
            return;
        }

        //MOVEMENT INPUT
        horizontal = Input.GetAxisRaw("Horizontal");

        //JUMP
        if (Input.GetButtonDown("Jump") && IsGrounded())
        {
            isJumping = true;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpPower);
        }


        //HALF JUMP
        if (Input.GetButtonUp("Jump") && rb.linearVelocity.y > 0f)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * 0.5f);
        }

        if (Input.GetKeyDown(KeyCode.LeftShift) && canDash)
        {
            Coroutine dash = StartCoroutine(Dash());
        }

        //UPDATING IF WE CAN SLIDE OR NOT
        CanSlide();

        //FLIP HANDLING
        Flip();
    }

    public void FixedUpdate()
    {
        if (!IsLocallyControlled)
        {
            return;
        }

        if (isDashing || IsKnockedBack)
        {
            return;
        }
        
        if (isJumping && rb.linearVelocity.y <= 0f && IsGrounded())
        {
            isJumping = false;
        }


        if (canSlide && Input.GetKey(KeyCode.Tab) && !InputBlocked)
        {
            if (slidingCoroutine == null)
            {
                slidingCoroutine = StartCoroutine(Slide());
            }
        }

        float moveSpeed = isSliding ? slideSpeed : speed;

        // Start slightly above the feet so the ray begins outside the ground.
        Vector2 probeOrigin =
            (Vector2)groundCheck.position + Vector2.up * 0.1f;

        RaycastHit2D groundHit = Physics2D.Raycast(
            probeOrigin,
            Vector2.down,
            groundProbeDistance,
            groundLayer
        );

        bool onWalkableGround =
            groundHit.collider != null &&
            !Physics2D.GetIgnoreCollision(playerCollider, groundHit.collider) &&
            Vector2.Angle(groundHit.normal, Vector2.up) <= maxSlopeAngle;

        if (onWalkableGround && !isJumping && !isSliding)
        {
            // A direction parallel to the ground, pointing right.
            Vector2 groundDirection = new Vector2(
                groundHit.normal.y,
                -groundHit.normal.x
            );

            rb.linearVelocity =
                groundDirection * horizontal * moveSpeed
                - groundHit.normal * groundStickSpeed;
        }
        else
        {
            // Preserve vertical velocity during jumps, falls, and slides.
            float verticalVelocity = rb.linearVelocity.y;

            // Fall faster than we rise.
            if (verticalVelocity < 0f)
            {
                verticalVelocity += Physics2D.gravity.y * rb.gravityScale * (fallGravityMultiplier - 1f) * Time.fixedDeltaTime;
            }

            rb.linearVelocity = new Vector2(
                horizontal * moveSpeed,
                verticalVelocity
            );
        }

        isMoving = IsMoving();
    }

    private bool IsMoving()
    {
        if (horizontal != 0)
        {
            return true;
        }
        else
        {
            return false;
        }
    }

    public bool IsGrounded()
    {
        return Physics2D.OverlapCircle(groundCheck.position, 0.2f, groundLayer);
    }

    private void CanSlide()
    {
        canSlide = Physics2D.OverlapCircle(slideCheck.position, 0.4f, groundLayer) && !IsGrounded() && !isSliding;
    }

    private void Flip()
    {
        if (isFacingRight && horizontal < 0f || !isFacingRight && horizontal > 0f)
        {
            isFacingRight = !isFacingRight;
            Vector3 localScale = transform.localScale;
            localScale.x *= -1f;
            transform.localScale = localScale;
        }
    }

    // Normal walking speed (not sliding). The thrown hat flies at a multiple of this.
    public float getWalkSpeed()
    {
        return speed;
    }

    public bool getIsFacingRight()
    {
        return isFacingRight;
    }

    public void ApplyKnockback(Vector2 hitDirection, float knockbackDuration, float knockbackSpeed, float knockbackLift)
    {
        float horizontalDirection = Mathf.Sign(hitDirection.x);

        knockbackUntil = Time.time + knockbackDuration;
        isMoving = false;
        rb.linearVelocity = new Vector2(
            horizontalDirection * knockbackSpeed,
            knockbackLift
        );
    }

    private IEnumerator Slide()
    {
        isSliding = true;
        canSlide = false;
        yield return new WaitForSeconds(slideTime);
        isSliding = false;
        yield return new WaitForSeconds(slideCooldown);
        canSlide = true;
        slidingCoroutine = null;
    }

    private IEnumerator Dash()
    {
        canDash = false;
        isDashing = true;
        float originalGravity = rb.gravityScale;
        rb.gravityScale = 0f;
        rb.linearVelocity = new Vector2(transform.localScale.x * dashPower, 0f);
        trailRenderer.emitting = true;
        yield return new WaitForSeconds(dashTime);
        trailRenderer.emitting = false;
        rb.gravityScale = originalGravity;
        isDashing = false;
        yield return new WaitForSeconds(dashCooldown);
        canDash = true;
    }
}
