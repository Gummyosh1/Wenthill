using System.Collections;
using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    private int health = 10;
    private SpriteRenderer spriteRenderer;
    private Coroutine takeDamageAnimationInstance;
    private EnemyMove enemyMove;
    private GhostMove ghostMove;
    private Rigidbody2D rb;
    private EnemyNetwork enemyNetwork;

    private SpriteRenderer explosionRenderer;
    public Sprite[] explosionList;
    private float explosionFrameTime = 0.06f;
    private bool isDying;

    public bool IsDying => isDying;

    // Knockback: while this is true, EnemyMove / GhostMove skip their own movement.
    private float knockbackUntil = 0f;
    private Coroutine knockbackRoutine;
    public bool IsKnockedBack => Time.time < knockbackUntil;

    // The enemy's real color, saved once so repeated hits can't leave it stuck red.
    private Color baseColor;

    // The color the enemy flashes when hit. Set per prefab in the Inspector
    // (Wasps use black since they're already red). Only darker colors show,
    // because the sprite's color multiplies the art: white looks like no change.
    public Color hitFlashColor = Color.red;


    public void Start()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        enemyNetwork = GetComponent<EnemyNetwork>();
        baseColor = spriteRenderer.color;
        if (gameObject.name.Contains("Wasp"))
        {
            enemyMove = GetComponent<EnemyMove>();
        }
        else
        {
            ghostMove = GetComponent<GhostMove>();
        }

        Transform explosion = transform.Find("BlowUp");

        if (explosion != null)
            explosionRenderer = explosion.GetComponent<SpriteRenderer>();
    }

    public void TakeDamage(int damage)
    {
        // Only the host changes enemy health. (Client attacks reach the host in Stage 3.)
        if (!NetRole.IsAuthority || isDying)
        {
            return;
        }

        health -= damage;
        
        if (health <= 0)
        {
            Die();
            return;
        }

        if (takeDamageAnimationInstance != null)
        {
            StopCoroutine(takeDamageAnimationInstance);
        }
        takeDamageAnimationInstance = StartCoroutine(takeDamageAnimation());

        // Flash on everyone else's screen too.
        if (enemyNetwork != null)
        {
            enemyNetwork.SendHitFlash();
        }
    }

    // Clients: play the hit flash the host told us about.
    public void PlayHitFlash()
    {
        if (isDying || spriteRenderer == null)
        {
            return;
        }

        if (takeDamageAnimationInstance != null)
        {
            StopCoroutine(takeDamageAnimationInstance);
        }
        takeDamageAnimationInstance = StartCoroutine(takeDamageAnimation());
    }

    // Damage plus a push away from sourcePosition (the player for the slash, the hat for the hat).
    public void TakeDamage(int damage, Vector2 sourcePosition, float knockbackDistance, float knockbackDuration)
    {
        if (!NetRole.IsAuthority || isDying)
        {
            return;
        }

        TakeDamage(damage);

        // No knockback on the killing hit, so the explosion plays where the enemy died.
        if (isDying)
        {
            return;
        }

        if (knockbackDistance > 0f && knockbackDuration > 0f)
        {
            float direction = transform.position.x >= sourcePosition.x ? 1f : -1f;
            if (knockbackRoutine != null)
            {
                StopCoroutine(knockbackRoutine);
            }
            knockbackRoutine = StartCoroutine(knockback(direction, knockbackDistance, knockbackDuration));
        }
    }

    private IEnumerator knockback(float direction, float distance, float duration)
    {
        knockbackUntil = Time.time + duration;

        // Push with velocity so physics (gravity, walls, ground) still applies.
        // Speed eases from startSpeed down to 0, which covers 'distance' over 'duration'.
        float startSpeed = 2f * distance / duration;

        for (float t = 0; t < duration; t += Time.fixedDeltaTime)
        {
            float speedNow = startSpeed * (1f - t / duration);
            rb.linearVelocity = new Vector2(direction * speedNow, rb.linearVelocity.y);
            yield return new WaitForFixedUpdate();
        }

        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        knockbackRoutine = null;
    }

    public void Die()
    {
        if (!NetRole.IsAuthority || isDying)
        {
            return;
        }

        isDying = true;
        if (enemyNetwork != null)
        {
            enemyNetwork.SendDeath();
        }
        if (enemyMove != null)
        {
            enemyMove.DeathSlow();
        }
        else
        {
            ghostMove.DeathSlow();
        }
        StartCoroutine(PlayExplosion());
    }

    // Clients: play the explosion the host told us about. The host removes the
    // enemy for everyone when its own explosion ends.
    public void PlayDeathVisuals()
    {
        if (isDying)
        {
            return;
        }
        isDying = true;
        StartCoroutine(PlayExplosion());
    }

    public IEnumerator takeDamageAnimation()
    {
        float transitionTime = 0.08f;
        Color flash = hitFlashColor;

        // Quickly fade to the flash color.
        for (float t = 0; t < transitionTime; t += Time.deltaTime)
        {
            SetTint(Color.Lerp(baseColor, flash, t / transitionTime));
            yield return null;
        }

        SetTint(flash);

        // Fade back to the normal color.
        for (float t = 0; t < transitionTime; t += Time.deltaTime)
        {
            SetTint(Color.Lerp(flash, baseColor, t / transitionTime));
            yield return null;
        }

        SetTint(baseColor);
        takeDamageAnimationInstance = null;
    }

    // Changes only the red/green/blue, keeping the current transparency,
    // so a Ghost fading in or out isn't undone by the flash.
    private void SetTint(Color tint)
    {
        spriteRenderer.color = new Color(tint.r, tint.g, tint.b, spriteRenderer.color.a);
    }


    private IEnumerator PlayExplosion()
    {
        explosionRenderer.gameObject.SetActive(true);

        WaitForSeconds frameDelay = new WaitForSeconds(explosionFrameTime);
        int index = 0;
        foreach (Sprite frame in explosionList)
        {
            explosionRenderer.sprite = frame;
            index ++;

            if (index == 5)
            {
                spriteRenderer.enabled = false;
            }
            yield return frameDelay;
        }

        RemoveEnemy();
    }

    private void RemoveEnemy()
    {
        Unity.Netcode.NetworkObject networkObject = GetComponent<Unity.Netcode.NetworkObject>();
        if (networkObject != null && networkObject.IsSpawned)
        {
            // Networked: only the host removes it, which removes it on every screen.
            if (NetRole.IsNetworkServer)
            {
                networkObject.Despawn(true);
            }
            return;
        }

        Destroy(gameObject);
    }
}
