using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;

public class PlayerSlashAttack : MonoBehaviour
{
    [Header("Animation")]
    public Sprite[] slashSprites;
    public float frameTime = 0.05f;
    // Untick if the slash frames are drawn facing left.
    public bool spritesFaceRight = true;

    [Header("Damage")]
    [NonSerialized] public int damage = 5;
    // Which frame of slashSprites (0 = first) checks for enemies.
    public int hitFrame = 1;
    public float cooldown = 0.2f;
    public float knockbackDistance = 0.75f;
    public float knockbackDuration = 0.15f;

    private Transform slashPointRight;
    private Transform slashPointLeft;
    private SpriteRenderer slashRendererRight;
    private SpriteRenderer slashRendererLeft;
    private Vector3 slashOffsetRight;
    private Vector3 slashOffsetLeft;
    private Coroutine slashRoutine = null;
    private PlayerMove playerMove;
    private PlayerNetwork playerNetwork;

    // The slash that is playing right now, held in place every frame by LateUpdate.
    private Transform activePoint;
    private SpriteRenderer activeSlash;
    private Vector3 activeOffset;
    private bool activeRight;

    // Last hit box, kept so it can be drawn in the Scene view.
    private Vector2 lastHitCenter;
    private Vector2 lastHitSize;

    public void Start()
    {
        playerMove = GetComponent<PlayerMove>();
        playerNetwork = GetComponent<PlayerNetwork>();
        // Look inside this player only, so each player slashes from their own points.
        slashPointRight = PlayerChildFinder.Find(transform, "SlashPointRight");
        slashPointLeft = PlayerChildFinder.Find(transform, "SlashPointLeft");
        slashRendererRight = GetSlashRenderer(slashPointRight);
        slashRendererLeft = GetSlashRenderer(slashPointLeft);
        slashRendererRight.enabled = false;
        slashRendererLeft.enabled = false;

        // Remember where each point was placed, measured outward from the player.
        slashOffsetRight = slashPointRight.localPosition;
        slashOffsetLeft = slashPointLeft.localPosition;
        slashOffsetRight.x = Mathf.Abs(slashOffsetRight.x);
        slashOffsetLeft.x = Mathf.Abs(slashOffsetLeft.x);
    }

    private SpriteRenderer GetSlashRenderer(Transform point)
    {
        SpriteRenderer renderer = point.GetComponent<SpriteRenderer>();
        if (renderer == null)
        {
            renderer = point.gameObject.AddComponent<SpriteRenderer>();
        }

        // Always draw the slash on the player's sorting layer, just above the player.
        // On the Default layer it gets drawn behind the Background and Ground layers.
        SpriteRenderer playerRenderer = GetComponent<SpriteRenderer>();
        if (playerRenderer != null)
        {
            renderer.sortingLayerID = playerRenderer.sortingLayerID;
            renderer.sortingOrder = playerRenderer.sortingOrder + 1;
        }
        return renderer;
    }

    public void attack()
    {
        if (slashRoutine != null)
        {
            return;
        }

        // Moving: slash the way the player is facing.
        // Standing still: slash toward the side the mouse is on.
        // Either way the side is locked in here, so turning mid-slash doesn't change it.
        bool slashRight;
        if (playerMove != null && playerMove.isMoving)
        {
            slashRight = playerMove.getIsFacingRight();
        }
        else
        {
            Vector3 mouseWorld = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            slashRight = mouseWorld.x >= transform.position.x;
        }

        slashRoutine = StartCoroutine(attackCoroutine(slashRight, true));

        // Everyone else sees the slash too.
        if (playerNetwork != null)
        {
            playerNetwork.SendSlash(slashRight);
        }
    }

    // Another player's slash on our screen: same animation, but no damage
    // (their machine and the host handle the hits).
    public void PlayVisualOnly(bool right)
    {
        if (slashRoutine != null)
        {
            return;
        }
        slashRoutine = StartCoroutine(attackCoroutine(right, false));
    }

    // The slash points are children of the Player, and the Player flips by setting
    // localScale.x to -1. This puts the slash on the clicked side and mirrors the art
    // so it points away from the player, whichever way the player is facing.
    private void PlaceSlash(Transform point, SpriteRenderer slash, Vector3 offset, bool right)
    {
        float playerScaleSign = Mathf.Sign(transform.localScale.x);
        float sideSign = right ? 1f : -1f;
        point.localPosition = new Vector3(offset.x * sideSign * playerScaleSign, offset.y, offset.z);

        bool parentMirrored = point.lossyScale.x < 0f;
        bool wantArtFacingRight = right;
        bool artFacesRightUnflipped = spritesFaceRight != parentMirrored;
        slash.flipX = artFacesRightUnflipped != wantArtFacingRight;
    }

    public IEnumerator attackCoroutine(bool right, bool dealsDamage)
    {
        Transform point = right ? slashPointRight : slashPointLeft;
        SpriteRenderer slash = right ? slashRendererRight : slashRendererLeft;
        Vector3 offset = right ? slashOffsetRight : slashOffsetLeft;

        WaitForSeconds frameDelay = new WaitForSeconds(frameTime);
        activePoint = point;
        activeSlash = slash;
        activeOffset = offset;
        activeRight = right;
        PlaceSlash(point, slash, offset, right);
        slash.enabled = true;

        for (int i = 0; i < slashSprites.Length; i++)
        {
            slash.sprite = slashSprites[i];
            if (dealsDamage && i == Mathf.Clamp(hitFrame, 0, slashSprites.Length - 1))
            {
                DealDamage(slash);
            }
            yield return frameDelay;
        }

        slash.enabled = false;
        activeSlash = null;
        yield return new WaitForSeconds(cooldown);
        slashRoutine = null;
    }

    // Runs every frame after the player has moved and possibly turned around,
    // so the slash stays on the side it started on until its animation ends.
    private void LateUpdate()
    {
        if (activeSlash != null)
        {
            PlaceSlash(activePoint, activeSlash, activeOffset, activeRight);
        }
    }

    private void DealDamage(SpriteRenderer slash)
    {
        // Box from the player's center to the far edge of the slash sprite.
        Bounds slashBounds = slash.bounds;
        float playerX = transform.position.x;
        bool slashIsRight = slashBounds.center.x >= playerX;
        float farEdge = slashIsRight ? slashBounds.max.x : slashBounds.min.x;

        float width = Mathf.Abs(farEdge - playerX);
        lastHitCenter = new Vector2((playerX + farEdge) / 2f, slashBounds.center.y);
        lastHitSize = new Vector2(width, slashBounds.size.y);

        Collider2D[] hits = Physics2D.OverlapBoxAll(lastHitCenter, lastHitSize, 0f);
        HashSet<EnemyHealth> alreadyHit = new HashSet<EnemyHealth>();

        foreach (Collider2D hit in hits)
        {
            if (!hit.CompareTag("Enemy"))
            {
                continue;
            }

            EnemyHealth enemy = hit.GetComponent<EnemyHealth>();
            if (enemy == null || enemy.IsDying)
            {
                continue;
            }

            // Faded-out Ghosts can't be slashed.
            GhostMove ghost = hit.GetComponent<GhostMove>();
            if (ghost != null && ghost.IsFadedOut)
            {
                continue;
            }

            if (alreadyHit.Add(enemy))
            {
                HitEnemy(enemy);
            }
        }
    }

    // On the host (or with no network game) hit right away. On a client, ask the host.
    private void HitEnemy(EnemyHealth enemy)
    {
        if (NetRole.IsClientOnly)
        {
            Unity.Netcode.NetworkObject enemyObject = enemy.GetComponent<Unity.Netcode.NetworkObject>();
            if (playerNetwork != null && enemyObject != null)
            {
                playerNetwork.RequestSlashHit(enemyObject, transform.position);
            }
            return;
        }

        ApplyHit(enemy, transform.position);
    }

    // Runs on the host: deal the slash's damage and knockback.
    public void ApplyHit(EnemyHealth enemy, Vector2 attackerPosition)
    {
        if (enemy == null || enemy.IsDying)
        {
            return;
        }

        // Faded-out Ghosts can't be slashed (checked again here because the host decides).
        GhostMove ghost = enemy.GetComponent<GhostMove>();
        if (ghost != null && ghost.IsFadedOut)
        {
            return;
        }

        enemy.TakeDamage(damage, attackerPosition, knockbackDistance, knockbackDuration);
    }

    private void OnDrawGizmos()
    {
        if (lastHitSize != Vector2.zero)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(lastHitCenter, lastHitSize);
        }
    }
}
