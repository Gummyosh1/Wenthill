using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HatProjectile : MonoBehaviour
{
    // The player who threw this hat. Set by PlayerHatAttack right after Instantiate.
    [NonSerialized] public PlayerHatAttack thrower;
    [NonSerialized] public bool right = false;
    [NonSerialized] public int damage = 5;

    // The hat flies at this multiple of the player's walk speed.
    private float speedMultiplier = 1.5f;
    private float speed;
    private bool initialized;
    private HatNetwork hatNetwork;
    private float knockbackDistance = 0.75f;
    private float knockbackDuration = 0.15f;

    // +1 = moving right, -1 = moving left. Flips each time the hat bounces off an enemy.
    private float direction;
    private bool moving = true;

    // The player can't catch the hat right after throwing it, only after this buffer,
    // or straight away once it bounces back off an enemy.
    private bool canPickUp = false;
    private float spawnBufferTimer = 1f;
    private float timeout = 5f;
    private Coroutine spawnBufferRoutine;

    private Rigidbody2D rb;
    private Collider2D hatCollider;
    private ContactFilter2D terrainFilter;
    private readonly List<RaycastHit2D> castHits = new List<RaycastHit2D>();
    // Small gap left between the hat and a wall when it stops.
    private const float skinWidth = 0.02f;

    // The enemy the hat bounced off last. It can't be hit again until the hat
    // hits a different enemy, so the hat can ping-pong between enemies
    // but never hits the same one twice in a row.
    private EnemyHealth lastHitEnemy;

    void Awake()
    {
        hatCollider = GetComponent<Collider2D>();

        // A kinematic Rigidbody lets the hat move with physics and get trigger
        // events, without gravity or anything pushing it around.
        rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody2D>();
        }
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.sleepMode = RigidbodySleepMode2D.NeverSleep;

        // Terrain = anything on the Ground layer (one-way platforms are skipped below).
        terrainFilter.SetLayerMask(LayerMask.GetMask("Ground"));
        terrainFilter.useTriggers = false;

        hatNetwork = GetComponent<HatNetwork>();
    }

    // Speed and direction come from the thrower. Runs on the host (or alone), either
    // when the hat is spawned on the network or in Start, whichever comes first.
    public void EnsureInitialized()
    {
        if (initialized)
        {
            return;
        }
        initialized = true;
        speed = thrower.GetComponent<PlayerMove>().getWalkSpeed() * speedMultiplier;
        // 'thrower' and 'right' are set by PlayerHatAttack after Instantiate, so read it here, not in Awake.
        direction = right ? 1f : -1f;
    }

    public Vector2 Position => rb.position;
    public float Direction => direction;
    public float Speed => speed;
    public bool IsMoving => moving;

    // A joined player's screen: the host says where the hat is and where it's going.
    // The hat then flies on its own here, so it moves straight away and smoothly.
    public void ApplyNetworkState(Vector2 position, float newDirection, float newSpeed, bool isMoving)
    {
        rb.position = position;
        transform.position = position;
        direction = newDirection;
        speed = newSpeed;
        moving = isMoving;
    }

    void Start()
    {
        // In a network game the host runs the hat; clients just fly their copy the
        // same way (see ApplyNetworkState).
        if (!NetRole.IsAuthority)
        {
            return;
        }

        // Make sure nothing (like a network component) has turned the hat into a
        // normal physics body: it must never fall or be pushed, only fly and stop.
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;

        EnsureInitialized();

        spawnBufferRoutine = StartCoroutine(spawnBuffer());
        StartCoroutine(hatTimeout());
    }

    void FixedUpdate()
    {
        // A joined player's copy: fly, stop at terrain, nothing else.
        if (!NetRole.IsAuthority)
        {
            if (moving && speed > 0f)
            {
                Move();
            }
            return;
        }

        // On the host, another player's copy is kinematic (their own machine moves it),
        // and two kinematic bodies don't trigger each other. So check the catch directly:
        // same rule as before, the hat has to touch the thrower's collider.
        if (canPickUp && thrower != null)
        {
            Collider2D throwerCollider = thrower.GetComponent<Collider2D>();
            if (throwerCollider != null && hatCollider.Distance(throwerCollider).isOverlapped)
            {
                thrower.hatInstance = null;
                RemoveHat();
                return;
            }
        }

        if (!moving)
        {
            return;
        }

        Move();
    }

    private void Move()
    {
        Vector2 dir = new Vector2(direction, 0f);
        float step = speed * Time.fixedDeltaTime;

        // Look ahead one step. If terrain is there, stop right against it.
        if (findTerrainAhead(dir, step, out float terrainDistance))
        {
            rb.MovePosition(rb.position + dir * Mathf.Max(0f, terrainDistance - skinWidth));
            stopMoving();
            return;
        }

        rb.MovePosition(rb.position + dir * step);
    }

    private bool findTerrainAhead(Vector2 dir, float distance, out float closest)
    {
        closest = float.MaxValue;
        bool found = false;

        int count = hatCollider.Cast(dir, terrainFilter, castHits, distance + skinWidth, true);
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = castHits[i];

            // Already overlapping at the start (e.g. a low throw grazing the floor). Not a wall.
            if (hit.distance <= 0f)
            {
                continue;
            }

            // The hat flies through one-way platforms, like the player can jump through them.
            if (hit.collider.CompareTag("OneWayPlatform"))
            {
                continue;
            }

            if (hit.distance < closest)
            {
                closest = hit.distance;
                found = true;
            }
        }

        return found;
    }

    // Stay (not Enter) so a Ghost that fades back in while inside the hat still gets hit,
    // and a player already standing on the hat can pick it up as soon as it's allowed.
    void OnTriggerStay2D(Collider2D other)
    {
        if (!NetRole.IsAuthority)
        {
            return;
        }

        if (other.CompareTag("Enemy"))
        {
            hitEnemy(other);
        }
        else if (canPickUp && thrower != null && other.GetComponentInParent<PlayerHatAttack>() == thrower)
        {
            // Only the player who threw it can catch it.
            thrower.hatInstance = null;
            RemoveHat();
        }
    }

    private void hitEnemy(Collider2D other)
    {
        // A hat that has stopped is harmless.
        if (!moving)
        {
            return;
        }

        EnemyHealth enemy = other.GetComponent<EnemyHealth>();
        if (enemy == null || enemy.IsDying || enemy == lastHitEnemy)
        {
            return;
        }

        // Faded-out Ghosts can't be hit, same as the slash.
        GhostMove ghost = other.GetComponent<GhostMove>();
        if (ghost != null && ghost.IsFadedOut)
        {
            return;
        }

        lastHitEnemy = enemy;
        enemy.TakeDamage(damage, transform.position, knockbackDistance, knockbackDuration);

        // Bounce away from the enemy at the same speed.
        direction = other.transform.position.x >= transform.position.x ? -1f : 1f;
        SendState();

        // Let the player catch it on the way back.
        allowPickUp();
    }

    private void stopMoving()
    {
        moving = false;
        // Only the host decides; a joined player's copy just stops and waits.
        if (!NetRole.IsAuthority)
        {
            return;
        }
        allowPickUp();
        SendState();
    }

    private void SendState()
    {
        if (hatNetwork != null)
        {
            hatNetwork.SendState();
        }
    }

    private void allowPickUp()
    {
        canPickUp = true;
        if (spawnBufferRoutine != null)
        {
            StopCoroutine(spawnBufferRoutine);
            spawnBufferRoutine = null;
        }
    }

    public IEnumerator spawnBuffer()
    {
        yield return new WaitForSeconds(spawnBufferTimer);
        canPickUp = true;
        spawnBufferRoutine = null;
    }

    public IEnumerator hatTimeout()
    {
        yield return new WaitForSeconds(timeout);
        if (thrower != null)
        {
            thrower.hatInstance = null;
        }
        RemoveHat();
    }

    // Restart: take the hat away and give it back to its thrower. Host or offline only.
    public void ForceRemove()
    {
        if (thrower != null)
        {
            thrower.hatInstance = null;
        }
        RemoveHat();
    }

    // Networked: the host despawns it, which removes it on every screen.
    private void RemoveHat()
    {
        Unity.Netcode.NetworkObject networkObject = GetComponent<Unity.Netcode.NetworkObject>();
        if (networkObject != null && networkObject.IsSpawned)
        {
            networkObject.Despawn(true);
            return;
        }
        Destroy(gameObject);
    }
}
