using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GhostMove : MonoBehaviour
{
    public Transform target;
    public Transform triggerTarget;
    private SpriteRenderer spriteRenderer;
    private BoxCollider2D boxCollider;

    private float speed = 3f;
    private float triggerRange = 4f;
    private bool atPlayer = false;
    private EnemyHealth enemyHealth;
    private Rigidbody2D rb;

    // Stop walking once this close sideways, so the enemy doesn't jitter back and forth on its target.
    private float stopDistance = 0.2f;

    //JUMPING
    private float jumpTriggerHeight = 1f;     // Target must be at least this far above to jump.
    private float jumpHorizontalRange = 3f;   // ...and at most this far away sideways.
    private float jumpExtraHeight = 0.5f;     // Jump a little higher than the target so it actually reaches.
    private float maxJumpHeight = 4f;
    private float jumpCooldown = 1f;
    private float nextJumpTime = 0f;
    private ContactFilter2D groundFilter;

    // Snappier jumps: stronger gravity overall, and extra gravity while falling.
    private float gravityScale = 3f;
    private float fallGravityMultiplier = 1.5f;

    // True while the Ghost is faded out. The slash can't hit it then.
    public bool IsFadedOut { get; private set; }
    private float visibleAlpha = 1f;


    private void OnEnable()
    {
        PlayerRegistry.PlayerAdded += OnPlayerAdded;
    }

    private void OnDisable()
    {
        PlayerRegistry.PlayerAdded -= OnPlayerAdded;
    }

    // A player who joins while this Ghost is faded out can pass through it too.
    private void OnPlayerAdded(PlayerHealth player)
    {
        if (!IsFadedOut || boxCollider == null)
        {
            return;
        }

        Collider2D playerCollider = player.GetComponent<Collider2D>();
        if (playerCollider != null)
        {
            Physics2D.IgnoreCollision(boxCollider, playerCollider, true);
        }
    }

    public void Start()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        boxCollider = GetComponent<BoxCollider2D>();
        enemyHealth = GetComponent<EnemyHealth>();
        rb = GetComponent<Rigidbody2D>();
        target = findTower();

        // Physics does the moving now, so make it smooth and remove the floaty drag.
        rb.linearDamping = 0f;
        rb.gravityScale = gravityScale;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        // Counts as "on the ground" when touching something below (contact normal pointing up).
        groundFilter.useNormalAngle = true;
        groundFilter.SetNormalAngle(45f, 135f);

        visibleAlpha = spriteRenderer.color.a;

        // The host decides when Ghosts fade. Clients follow it through EnemyNetwork.
        if (NetRole.IsAuthority)
        {
            StartCoroutine(phaseOut());
        }
    }

    void FixedUpdate()
    {
        // In a network game only the host runs enemies; clients see the synced copy.
        if (!NetRole.IsAuthority)
        {
            return;
        }

        // Fall faster than we rise, so jumps don't hang in the air.
        if (rb.linearVelocity.y < 0f)
        {
            float extraGravity = Physics2D.gravity.y * rb.gravityScale * (fallGravityMultiplier - 1f);
            rb.linearVelocity += Vector2.up * extraGravity * Time.fixedDeltaTime;
        }

        // Let the knockback push play out without the chase logic fighting it.
        if (enemyHealth != null && enemyHealth.IsKnockedBack)
        {
            return;
        }

        if (target == null)
        {
            target = findTower();
        }

        // Chase whichever living player is closest (there can be more than one).
        PlayerHealth nearestPlayer = PlayerRegistry.GetNearestPlayer(transform.position);
        triggerTarget = nearestPlayer != null ? nearestPlayer.transform : null;

        Transform chaseTarget;
        float playerDistance = triggerTarget != null
            ? Vector2.Distance(transform.position, triggerTarget.position)
            : float.MaxValue;

        if (playerDistance < triggerRange)
        {
            atPlayer = true;
            chaseTarget = triggerTarget;
        }
        else
        {
            if (atPlayer == true)
            {
                target = findTower();
                atPlayer = false;
            }
            chaseTarget = target;
        }

        if (chaseTarget == null)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        Vector2 toTarget = chaseTarget.position - transform.position;

        // Only set sideways speed. Gravity handles up and down.
        float direction = Mathf.Abs(toTarget.x) > stopDistance ? Mathf.Sign(toTarget.x) : 0f;
        rb.linearVelocity = new Vector2(direction * speed, rb.linearVelocity.y);

        FaceDirection(direction);
        TryJump(toTarget);
    }

    private void TryJump(Vector2 toTarget)
    {
        if (Time.time < nextJumpTime || !IsGrounded())
        {
            return;
        }

        if (toTarget.y < jumpTriggerHeight || Mathf.Abs(toTarget.x) > jumpHorizontalRange)
        {
            return;
        }

        // Pick the launch speed that peaks at the target's height: v = sqrt(2 * g * h).
        float jumpHeight = Mathf.Min(toTarget.y + jumpExtraHeight, maxJumpHeight);
        float gravity = Mathf.Abs(Physics2D.gravity.y * rb.gravityScale);
        float jumpVelocity = Mathf.Sqrt(2f * gravity * jumpHeight);

        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpVelocity);
        nextJumpTime = Time.time + jumpCooldown;
    }

    private bool IsGrounded()
    {
        return rb.IsTouching(groundFilter);
    }

    // Face the way the enemy is trying to walk, not the way it got pushed.
    private void FaceDirection(float direction)
    {
        if (direction == 0f)
        {
            return;
        }

        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x) * direction;
        transform.localScale = scale;
    }

    public void DeathSlow()
    {
        speed *= 0.2f;
    }

    public Transform findTower()
    {
        float distance = int.MaxValue;
        GameObject towerReturn = null;

        foreach (GameObject tower in GameObject.FindGameObjectsWithTag("Tower"))
        {
            if (Vector3.Distance(transform.position, tower.transform.position) < distance)
            {
                towerReturn = tower;
                distance = Vector3.Distance(transform.position, tower.transform.position);
            }
        }
        if (towerReturn != null)
        {
            Debug.Log("Found tower!");
            return towerReturn.transform;
        }
        return null;
    }

    public IEnumerator phaseOut()
    {
        while (true)
        {
            SetFaded(true);
            yield return new WaitForSeconds(1.5f);
            SetFaded(false);
            yield return new WaitForSeconds(3f);
        }
        
    }

    // Fades the Ghost out (see-through, players pass through it, attacks miss) or back in.
    // The host's phaseOut calls this; on clients EnemyNetwork calls it to match the host.
    public void SetFaded(bool faded)
    {
        if (spriteRenderer == null)
        {
            return;
        }

        Color color = spriteRenderer.color;
        spriteRenderer.color = new Color(color.r, color.g, color.b, faded ? 0.05f : visibleAlpha);
        SetColliderInvisible(faded);
        IsFadedOut = faded;
    }

    private void SetColliderInvisible(bool invisible)
    {
        // Every player passes through a faded-out Ghost, not just one.
        foreach (PlayerHealth player in PlayerRegistry.Players)
        {
            Collider2D playerCollider = player != null ? player.GetComponent<Collider2D>() : null;
            if (playerCollider != null)
            {
                Physics2D.IgnoreCollision(boxCollider, playerCollider, invisible);
            }
        }

        // Your visibility changes here.
    }
}
