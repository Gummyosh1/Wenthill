using UnityEngine;

public class EnemyDamage : MonoBehaviour
{
    private DamageManager damageManager;
    private EnemyHealth enemyHealth;
    private bool isWasp;
    private int damage = 1;
    private int towerDamage = 1;
    private float knockbackSpeed = 8f;
    private float knockbackLift = 5f;
    private float knockbackDuration = 0.25f;

    public void Start()
    {
        damageManager = GameObject.Find("GameManager").GetComponent<DamageManager>();
        enemyHealth = GetComponent<EnemyHealth>();
        isWasp = GetComponent<EnemyMove>() != null;
    }

    void OnCollisionEnter2D(Collision2D collision)
    {
        // Only the host decides hits.
        if (!NetRole.IsAuthority)
        {
            return;
        }

        Debug.Log("Hit: " + collision.gameObject.name);
        TryDamagePlayer(collision);
    }

    // Keeps trying while touching, so damage lands as soon as the player's invincibility ends.
    // PlayerHealth ignores the extra calls while the player is still invincible.
    void OnCollisionStay2D(Collision2D collision)
    {
        if (!NetRole.IsAuthority)
        {
            return;
        }

        TryDamagePlayer(collision);
    }

    private void TryDamagePlayer(Collision2D collision)
    {
        if (enemyHealth.IsDying)
        {
            return;
        }

        // Any player counts, not just the one named "Player" (spawned players are
        // called "Player(Clone)").
        PlayerHealth playerHealth = collision.gameObject.GetComponentInParent<PlayerHealth>();
        if (playerHealth == null)
        {
            return;
        }

        // Until Stage 4, only the host's own player takes damage. Another player's copy
        // on the host is moved by that player's machine, so the host can't knock it back.
        // (Wasps still blow up on contact with anyone.)
        PlayerMove playerMove = playerHealth.GetComponent<PlayerMove>();
        if (playerMove != null && !playerMove.IsLocallyControlled)
        {
            if (isWasp)
            {
                enemyHealth.Die();
            }
            return;
        }

        damageManager.enemyDealDamage(playerHealth, damage, transform.position, knockbackSpeed, knockbackLift, knockbackDuration);

        // Wasps blow up on contact, like they do at the tower. (If the player is still
        // invincible the damage is skipped, but the Wasp still explodes.) Ghosts keep going.
        if (isWasp)
        {
            enemyHealth.Die();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!NetRole.IsAuthority)
        {
            return;
        }

        if (other.gameObject.name == "Mask")
        {
            if (enemyHealth.IsDying)
            {
                return;
            }
            Debug.Log("Wasp entered Mask trigger");
            damageManager.enemyDealTowerDamage(towerDamage);
            enemyHealth.Die();
            
        }
    }
}
