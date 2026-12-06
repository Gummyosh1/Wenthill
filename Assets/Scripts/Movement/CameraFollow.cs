using System;
using System.Collections;
using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Camera camera;
    public Transform cameraTarget;


    private Vector3 cameraOffset = new Vector3(0f, 2f, -10f);
    private float smoothTime = 0.25f;           // Horizontal follow.
    private float xVelocity;
    [Range(0f, 0.5f)] private float bottomMargin = 0.15f;

    private Vector3 groundOffset = new Vector3(0f, 2f, -10f);
    private Vector3 platformOffset = new Vector3(0f, 0f, -10f);

    //VERTICAL FOLLOW
    private PlayerMove playerMove;
    private float anchorY;                      // The height the player last stood at. The camera follows this, not every jump.
    private float maxAboveAnchor = 3.5f;        // If the player gets this far above the anchor, the camera starts following up.
    private float settleSmoothTime = 0.3f;      // Easing to a new resting height after landing.
    private float fallSmoothTime = 0.1f;        // Following a fall once the player nears the bottom of the screen.
    private float fallFollowPadding = 0.5f;     // Start following a fall this far before the bottom margin.
    private float yVelocity;

    //GROUND / PLATFORM OFFSET
    private float targetOffsetY;
    private float pendingOffsetY;               // Set when the player touches ground/platform, applied only once they've landed.

    /// <summary>
    /// floorToPlatform is updated by PlayerTagUpdater attatched to the player object with a collision enter function.
    /// When more platform Tag types are added that aren't OneWayPlatform, they must be added in PlayerTagUpdater for the camera to work.
    /// </summary>
    public bool floorToPlatform = false;
    public bool platformToFloor = false;


    //LOW HEALTH CAMERA SHAKE
    private const float ShakeDuration = 0.2f;
    private float shakeEndsAt;
    private Vector3 shakeOffset;


    public void Start()
    {
        targetOffsetY = cameraOffset.y;
        pendingOffsetY = cameraOffset.y;
        if (cameraTarget != null)
        {
            SetTarget(cameraTarget);
        }
    }

    // Follow this player. PlayerHud calls this with the player at this screen.
    public void SetTarget(Transform target)
    {
        cameraTarget = target;
        playerMove = target.GetComponentInParent<PlayerMove>();
        anchorY = target.position.y;
    }

    public void LateUpdate()
    {
        // Nothing to follow yet (in multiplayer, before your player has spawned).
        if (cameraTarget == null)
        {
            return;
        }

        // Remember which offset to use (ground vs. platform). It isn't applied until the player lands,
        // so passing up through a platform doesn't move the camera.
        if (floorToPlatform)
        {
            floorToPlatform = false;
            pendingOffsetY = platformOffset.y;
        }
        if (platformToFloor)
        {
            platformToFloor = false;
            pendingOffsetY = groundOffset.y;
        }

        UpdateAnchor();

        Vector3 current = transform.position - shakeOffset;

        // Horizontal: same smooth follow as before.
        float nextX = Mathf.SmoothDamp(current.x, cameraTarget.position.x + cameraOffset.x, ref xVelocity, smoothTime);

        // Vertical: one target = resting height + ground/platform offset, so the camera eases there in one move.
        float targetY = anchorY + targetOffsetY;

        // During a fall, hold still until the player nears the bottom of the screen, then follow them down.
        float maxCameraY = cameraTarget.position.y
            + camera.orthographicSize * (1f - 2f * bottomMargin);
        float fallFollowY = maxCameraY - fallFollowPadding;
        bool followingFall = targetY > fallFollowY;
        if (followingFall)
        {
            targetY = fallFollowY;
        }

        float verticalSmooth = followingFall ? fallSmoothTime : settleSmoothTime;
        float nextY = Mathf.SmoothDamp(current.y, targetY, ref yVelocity, verticalSmooth);

        // Safety net: never let the player go below the bottom margin of the screen.
        if (nextY > maxCameraY)
        {
            nextY = maxCameraY;
            yVelocity = 0f;
        }

        Vector3 nextPosition = new Vector3(nextX, nextY, cameraTarget.position.z + cameraOffset.z);

        float remaining = Mathf.Max(0f, shakeEndsAt - Time.time);
        float fade = remaining / ShakeDuration;
        float elapsed = ShakeDuration - remaining;
        shakeOffset = Vector3.right * (Mathf.Sin(elapsed * 80f) * 0.08f * fade);


        transform.position = nextPosition + shakeOffset;
    }

    private void UpdateAnchor()
    {
        float playerY = cameraTarget.position.y;

        // Landed (and not still rising through a one-way platform): this is the new resting height.
        bool landed = playerMove == null
            || (playerMove.IsGrounded() && playerMove.rb.linearVelocity.y <= 0.01f);

        if (landed)
        {
            // New height and the ground/platform offset change together, as one smooth move.
            anchorY = playerY;
            targetOffsetY = pendingOffsetY;
        }
        else if (playerY > anchorY + maxAboveAnchor)
        {
            // Way above the last ground (big launch): follow up so they stay on screen.
            anchorY = playerY - maxAboveAnchor;
        }
    }

    public void PlayLowHealthShake()
    {
        shakeEndsAt = Time.time + ShakeDuration;
    }
}
