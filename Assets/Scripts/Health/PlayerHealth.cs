using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class PlayerHealth : MonoBehaviour
{
    private PlayerMove playerMove;
    private LevelManager levelManager;
    [NonSerialized] public int currentHealth;
    [NonSerialized] public int maxHealth = 7;
    [NonSerialized] public bool isAlive = true;
    [NonSerialized] public bool isInvincible;
    [NonSerialized] public float invincibilityDuration;
    [NonSerialized] public float invincibilityTimer;

    public Image[] hearts;
    public Sprite[] heartSprites;
    public Sprite emptyHeartSprite;
    private Coroutine[] heartAnimationRoutines = new Coroutine[10];
    private Vector2 attackerPosition;

    private float heartAnimationRate = .75f;

    [Min(0f)] private float postKnockbackIFrames = 0.25f;
    private float hitInvulnerableUntil;

    //LOW HEALTH
    [SerializeField] private Image lowHealthVignette;
    [SerializeField] private CameraFollow cameraFollow;
    private int lowHealthThreshold = 2;
    private bool wasLowHealth;

    //HIT FLASH
    // The color the player flashes when an enemy hits them. The sprite's color
    // multiplies the art, so darker/stronger colors show best.
    public Color hitFlashColor = Color.red;
    private SpriteRenderer spriteRenderer;
    // The player's real color, saved once so repeated hits can't leave it stuck red.
    private Color baseColor;
    private Coroutine hitFlashRoutine;

    //DEATH AND RESPAWN
    // A dead player comes back at their spawn point after this many seconds.
    public float respawnDelay = 5f;
    // Can't be hurt for this long after respawning.
    private float respawnProtection = 1f;
    private Coroutine respawnRoutine;
    private PlayerNetwork playerNetwork;
    private PlayerHud boundHud;
    private Collider2D bodyCollider;


    private void Awake()
    {
        currentHealth = maxHealth;
    }

    // Every player adds itself to the PlayerRegistry, so enemies can find all players.
    private void OnEnable()
    {
        PlayerRegistry.Register(this);
    }

    private void OnDisable()
    {
        PlayerRegistry.Unregister(this);
    }

    public void Start()
    {
        StartHeartAnimations();
        playerMove = GetComponent<PlayerMove>();
        levelManager = FindAnyObjectByType<LevelManager>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        baseColor = spriteRenderer.color;
        playerNetwork = GetComponent<PlayerNetwork>();
        bodyCollider = GetComponent<Collider2D>();
    }

    // Tints the player (used to tell players apart). Also becomes the color the
    // hit flash fades back to.
    public void SetPlayerColor(Color color)
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }
        baseColor = color;
        SetTint(color);
    }

    // Called by PlayerHud for the player at this screen. Other players' copies are
    // never bound, so they have no hearts, vignette or camera to update.
    public void BindHud(PlayerHud hud, Image[] hudHearts, Image vignette, CameraFollow followCamera)
    {
        boundHud = hud;
        hearts = hudHearts;
        lowHealthVignette = vignette;
        cameraFollow = followCamera;
        StartHeartAnimations();
    }

    // Shows full hearts (animated) up to the current health, empty hearts after.
    // Safe to call more than once: it stops the old animations first.
    private void StartHeartAnimations()
    {
        if (hearts == null)
        {
            return;
        }

        for (int i = 0; i < hearts.Length && i < heartAnimationRoutines.Length; i++)
        {
            if (heartAnimationRoutines[i] != null)
            {
                StopCoroutine(heartAnimationRoutines[i]);
                heartAnimationRoutines[i] = null;
            }

            if (hearts[i] == null)
            {
                continue;
            }

            if (i < currentHealth)
            {
                hearts[i].sprite = heartSprites[0];
                heartAnimationRoutines[i] = StartCoroutine(heartAnimation(hearts[i]));
            }
            else
            {
                hearts[i].sprite = emptyHeartSprite;
            }
        }
    }

    private void LateUpdate()
    {
        // Only the player at this screen has a vignette and camera.
        if (lowHealthVignette == null)
        {
            return;
        }

        bool isLowHealth = isAlive && currentHealth <= lowHealthThreshold;

        Color color = lowHealthVignette.color;
        float targetAlpha = isLowHealth ? 0.55f : 0f;
        color.a = Mathf.MoveTowards(color.a, targetAlpha, 3f * Time.deltaTime);
        lowHealthVignette.color = color;

        if (isLowHealth && !wasLowHealth && cameraFollow != null)
            cameraFollow.PlayLowHealthShake();

        wasLowHealth = isLowHealth;
    }

    public void TakeDamage(int damage, Vector2 attackerPosition, float knockbackSpeed, float knockbackLift, float knockbackDuration)
    {
        if (!isAlive || isInvincible || Time.time < hitInvulnerableUntil)
        {
            return;
        }

        // On the host, another player's copy: their own machine applies the hit
        // (it moves them and shows their hearts). Mirror the i-frames here so the
        // host doesn't resend the hit every physics step while they're touching.
        if (playerMove != null && !playerMove.IsLocallyControlled)
        {
            hitInvulnerableUntil = Time.time + knockbackDuration + postKnockbackIFrames;
            if (playerNetwork != null)
            {
                // Send the push direction the host saw, not the enemy's position. Their
                // machine has them slightly further ahead, so if they were running into
                // the enemy they could already be past it there and get pushed forwards.
                Vector2 pushDirection = (Vector2)transform.position - attackerPosition;
                playerNetwork.SendHit(damage, pushDirection, knockbackSpeed, knockbackLift, knockbackDuration);
            }
            return;
        }

        Vector2 hitDirection = (Vector2)transform.position - attackerPosition;
        ApplyHit(damage, hitDirection, knockbackSpeed, knockbackLift, knockbackDuration);
    }

    // On this player's own machine: lose hearts and get pushed in hitDirection.
    public void ApplyHit(int damage, Vector2 hitDirection, float knockbackSpeed, float knockbackLift, float knockbackDuration)
    {
        if (!isAlive || isInvincible || Time.time < hitInvulnerableUntil)
        {
            return;
        }

        currentHealth -= damage;
        Debug.Log("Current health is " + currentHealth);

        if (currentHealth <= 0)
        {
            currentHealth = 0;
            Die();
        }

        for (int i = currentHealth; i < maxHealth && hearts != null && i < hearts.Length; i++)
        {
            if (hearts[i] != null && hearts[i].sprite != emptyHeartSprite)
            {
                hearts[i].sprite = emptyHeartSprite;
            }

            if (heartAnimationRoutines[i] != null)
            {
                StopCoroutine(heartAnimationRoutines[i]);
            }
            heartAnimationRoutines[i] = null;
        }

        hitInvulnerableUntil = Time.time + knockbackDuration + postKnockbackIFrames;
        playerMove.ApplyKnockback(hitDirection, knockbackDuration, knockbackSpeed, knockbackLift);

        // Restart the flash on every hit so it never gets stuck partway.
        if (hitFlashRoutine != null)
        {
            StopCoroutine(hitFlashRoutine);
        }
        hitFlashRoutine = StartCoroutine(hitFlash());
    }

    // ---------------- Death and respawn ----------------

    // Out of hearts: disappear, show the grey respawn countdown, come back in 5 seconds.
    // The game only ends if every player is down at once (or the tower falls).
    private void Die()
    {
        isAlive = false;
        SetBodyVisible(false);

        if (levelManager != null)
        {
            // On the host (or alone) check right away. A joined player's death reaches
            // the host through PlayerNetwork, which checks there.
            if (NetRole.IsAuthority)
            {
                levelManager.CheckAllPlayersDown();
            }
        }

        if (respawnRoutine != null)
        {
            StopCoroutine(respawnRoutine);
        }
        respawnRoutine = StartCoroutine(respawnCountdown());
    }

    private IEnumerator respawnCountdown()
    {
        for (int secondsLeft = Mathf.CeilToInt(respawnDelay); secondsLeft > 0; secondsLeft--)
        {
            // Everyone went down (or the tower fell): no respawn, the game over screen takes over.
            if (levelManager != null && levelManager.isGameOver)
            {
                HideRespawnCountdown();
                respawnRoutine = null;
                yield break;
            }

            if (boundHud != null)
            {
                boundHud.ShowRespawnCountdown(secondsLeft);
            }
            yield return new WaitForSeconds(1f);
        }

        respawnRoutine = null;
        if (levelManager != null && levelManager.isGameOver)
        {
            HideRespawnCountdown();
            yield break;
        }

        Respawn();
    }

    // Back at the spawn point with full hearts and a moment of protection.
    private void Respawn()
    {
        currentHealth = maxHealth;
        isAlive = true;
        hitInvulnerableUntil = Time.time + respawnProtection;
        wasLowHealth = false;

        Vector3 spawn = playerNetwork != null ? playerNetwork.GetSpawnPosition() : transform.position;
        if (playerNetwork != null)
        {
            playerNetwork.MoveTo(spawn, true);
        }

        SetBodyVisible(true);
        StartHeartAnimations();
        HideRespawnCountdown();
    }

    // A new game (restart): stop any countdown and respawn straight away.
    public void ResetForNewGame()
    {
        if (respawnRoutine != null)
        {
            StopCoroutine(respawnRoutine);
            respawnRoutine = null;
        }
        Respawn();
    }

    private void HideRespawnCountdown()
    {
        if (boundHud != null)
        {
            boundHud.HideRespawnCountdown();
        }
    }

    // Hidden players can't be seen, touched or chased.
    private void SetBodyVisible(bool visible)
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (bodyCollider == null) bodyCollider = GetComponent<Collider2D>();

        if (spriteRenderer != null) spriteRenderer.enabled = visible;
        if (bodyCollider != null) bodyCollider.enabled = visible;
        if (playerMove != null && playerMove.rb != null)
        {
            playerMove.rb.linearVelocity = Vector2.zero;
            playerMove.rb.simulated = visible;
        }
        if (playerMove != null && playerMove.trailRenderer != null)
        {
            playerMove.trailRenderer.emitting = false;
        }
    }

    // Another player's copy: follow the health and alive state their machine sends.
    public void ApplyRemoteState(int health, bool alive)
    {
        if (health < currentHealth && alive)
        {
            // They got hurt: flash on our screen too.
            if (hitFlashRoutine != null)
            {
                StopCoroutine(hitFlashRoutine);
            }
            hitFlashRoutine = StartCoroutine(hitFlash());
        }
        currentHealth = health;

        if (alive != isAlive)
        {
            isAlive = alive;
            SetBodyVisible(alive);
        }
    }

    private IEnumerator hitFlash()
    {
        float fadeInTime = 0.05f;
        float holdTime = 0.1f;
        float fadeOutTime = 0.2f;

        // Quickly turn red.
        for (float t = 0; t < fadeInTime; t += Time.deltaTime)
        {
            SetTint(Color.Lerp(baseColor, hitFlashColor, t / fadeInTime));
            yield return null;
        }

        // Stay red for a moment so the hit reads clearly.
        SetTint(hitFlashColor);
        yield return new WaitForSeconds(holdTime);

        // Fade back to the normal color.
        for (float t = 0; t < fadeOutTime; t += Time.deltaTime)
        {
            SetTint(Color.Lerp(hitFlashColor, baseColor, t / fadeOutTime));
            yield return null;
        }

        SetTint(baseColor);
        hitFlashRoutine = null;
    }

    // Changes only the red/green/blue and keeps the current transparency.
    private void SetTint(Color tint)
    {
        spriteRenderer.color = new Color(tint.r, tint.g, tint.b, spriteRenderer.color.a);
    }

    public IEnumerator heartAnimation(Image heart)
    {
        float heartTimer = 0;
        int index = 1;
        while (true)
        {
            heartTimer += Time.deltaTime;
            if (heartTimer >= heartAnimationRate)
            {
                heart.sprite = heartSprites[index];
                index++;
                if (index >= heartSprites.Length)
                {
                    index = 0;
                }
                heartTimer = 0;
            }
            yield return null;
        }
        
    }
}
