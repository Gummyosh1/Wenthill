using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class TowerHealth : MonoBehaviour
{
    [NonSerialized] public int towerHealth;
    public LevelManager levelManager;
    private int maxTowerHealth = 7;

    public SpriteRenderer towerMask;
    private Coroutine damageCoroutine;
    private Color originalColor;
    public Image[] hearts;

    public Sprite[] heartAnimation;

    public Sprite deadHeart;
    private float animationRate = 1f;

    private Coroutine[] heartAnimationRoutines = new Coroutine[10];



    public void Awake()
    {
        towerHealth = maxTowerHealth;
        renderHealth();
        for (int i = 0; i < hearts.Length; i++)
        {
            hearts[i].sprite = heartAnimation[0];
            heartAnimationRoutines[i] = StartCoroutine(heartIdle(hearts[i]));
        }
        Transform mask = transform.Find("Mask");

        if (mask != null)
            towerMask = mask.GetComponent<SpriteRenderer>();
    }

    public void TakeDamage(int damage)
    {
        towerHealth -= damage;

        // In a network game, show the new health on every screen.
        LevelNetwork levelNetwork = levelManager != null ? levelManager.GetComponent<LevelNetwork>() : null;
        if (levelNetwork != null)
        {
            levelNetwork.SetTowerHealth(towerHealth);
        }


        if (damage < 0)
        {
            return;
        }

        if (damageCoroutine == null)
        {
            originalColor = towerMask.color;
        }
        else
        {
            StopCoroutine(damageCoroutine);
            damageCoroutine = null;
        }

        damageCoroutine = StartCoroutine(flashRed());
        renderHealth();

        if (towerHealth <= 0)
        {
            levelManager.endGame();
        }
    }

    // A joined player's screen: follow the health the host sends. The host decides
    // game over, so this never ends the game itself.
    public void ApplyRemoteHealth(int health)
    {
        if (health == towerHealth)
        {
            return;
        }

        bool tookDamage = health < towerHealth;
        bool healed = health > towerHealth;
        towerHealth = health;

        // Restart (or a repair): bring the hearts back.
        if (healed)
        {
            RestoreHearts();
        }

        if (tookDamage && towerMask != null)
        {
            if (damageCoroutine == null)
            {
                originalColor = towerMask.color;
            }
            else
            {
                StopCoroutine(damageCoroutine);
                damageCoroutine = null;
            }
            damageCoroutine = StartCoroutine(flashRed());
        }
        renderHealth();
    }

    // Restart: full hearts again, all animating.
    public void ResetHealth()
    {
        towerHealth = maxTowerHealth;
        RestoreHearts();

        LevelNetwork levelNetwork = levelManager != null ? levelManager.GetComponent<LevelNetwork>() : null;
        if (levelNetwork != null)
        {
            levelNetwork.SetTowerHealth(towerHealth);
        }
    }

    // Every heart up to the current health is full and animating again.
    private void RestoreHearts()
    {
        for (int i = 0; i < hearts.Length && i < heartAnimationRoutines.Length; i++)
        {
            if (heartAnimationRoutines[i] != null)
            {
                StopCoroutine(heartAnimationRoutines[i]);
                heartAnimationRoutines[i] = null;
            }

            if (i < towerHealth)
            {
                hearts[i].sprite = heartAnimation[0];
                heartAnimationRoutines[i] = StartCoroutine(heartIdle(hearts[i]));
            }
            else
            {
                hearts[i].sprite = deadHeart;
            }
        }
    }

    private IEnumerator flashRed()
    {
        towerMask.color = new Color(1f, 0f, 0f, originalColor.a);
        yield return new WaitForSeconds(0.12f);
        towerMask.color = originalColor;
        damageCoroutine = null;
    }

    private void renderHealth()
    {
        for (int i = towerHealth; i < maxTowerHealth; i++)
        {
            if (i < 0)
            {
                return;
            }
            hearts[i].sprite = deadHeart;
            if (heartAnimationRoutines[i] != null)
            {
                StopCoroutine(heartAnimationRoutines[i]);
                heartAnimationRoutines[i] = null;
            }
        }
    }

    private IEnumerator heartIdle(Image heart)
    {
        float heartTimer = 0;
        int index = 1;
        while (true)
        {
            heartTimer += Time.deltaTime;
            if (heartTimer >= animationRate)
            {
                heart.sprite = heartAnimation[index];
                index++;
                if (index >= heartAnimation.Length)
                {
                    index = 0;
                }
                heartTimer = 0;
            }
            yield return null;
        }
    }
}
