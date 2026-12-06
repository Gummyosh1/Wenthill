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
    public void BindHud(Image[] hudHearts, Image vignette, CameraFollow followCamera)
    {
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

        currentHealth -= damage;
        Debug.Log("Current health is " + currentHealth);

        if (currentHealth <= 0)
        {
            currentHealth = 0;
            isAlive = false;
            // Dying ends the game, the same as the tower dying.
            levelManager.endGame();
        }
        else
        {
            isAlive = true;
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

        // The attack supplies attackerPosition. Pass this direction to PlayerMove.
        Vector2 hitDirection = (Vector2)transform.position - attackerPosition;
        hitInvulnerableUntil = Time.time + knockbackDuration + postKnockbackIFrames;
        playerMove.ApplyKnockback(hitDirection, knockbackDuration, knockbackSpeed, knockbackLift);

        // Restart the flash on every hit so it never gets stuck partway.
        if (hitFlashRoutine != null)
        {
            StopCoroutine(hitFlashRoutine);
        }
        hitFlashRoutine = StartCoroutine(hitFlash());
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
