using UnityEngine;
using UnityEngine.UI;

// Lives in the scene (on GameManager) and holds everything that belongs to "the
// player at this screen": the hearts, the low health vignette, the camera and the
// shop. It hooks them up to the local player when the game starts.
//
// With multiplayer, every player is spawned from the same prefab, and a prefab
// can't point at objects in the scene. So the player no longer gets these from
// the Inspector; this script hands them over instead. Other players' copies are
// never bound, so they don't touch your hearts or camera.
public class PlayerHud : MonoBehaviour
{
    public Image[] hearts;
    public Image lowHealthVignette;
    public CameraFollow cameraFollow;
    public GameObject shop;

    public GameObject BoundPlayer { get; private set; }

    private void Start()
    {
        // Single player for now: the local player is the only one there is.
        // In multiplayer (Stage 1) the player you own calls BindLocalPlayer itself.
        if (BoundPlayer == null && PlayerRegistry.Players.Count > 0)
        {
            BindLocalPlayer(PlayerRegistry.Players[0].gameObject);
        }
    }

    public void BindLocalPlayer(GameObject player)
    {
        BoundPlayer = player;

        PlayerHealth playerHealth = player.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.BindHud(hearts, lowHealthVignette, cameraFollow);
        }

        PlayerTagUpdater tagUpdater = player.GetComponent<PlayerTagUpdater>();
        if (tagUpdater != null)
        {
            tagUpdater.cameraFollow = cameraFollow;
        }

        PlayerAttackManager attackManager = player.GetComponent<PlayerAttackManager>();
        if (attackManager != null)
        {
            attackManager.shop = shop;
        }

        if (cameraFollow != null)
        {
            cameraFollow.SetTarget(player.transform);
        }
    }
}
