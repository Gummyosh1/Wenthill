using TMPro;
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

    // Grey "Respawning in 5" screen, built the first time it's needed.
    private GameObject respawnOverlay;
    private TextMeshProUGUI respawnText;

    public void ShowRespawnCountdown(int secondsLeft)
    {
        if (respawnOverlay == null)
        {
            BuildRespawnOverlay();
        }
        if (respawnOverlay == null)
        {
            return;
        }

        respawnOverlay.SetActive(true);
        respawnOverlay.transform.SetAsLastSibling();
        respawnText.text = $"Respawning in {secondsLeft}";
    }

    public void HideRespawnCountdown()
    {
        if (respawnOverlay != null)
        {
            respawnOverlay.SetActive(false);
        }
    }

    private void BuildRespawnOverlay()
    {
        // Put it on the same canvas as the hearts.
        Canvas canvas = null;
        if (hearts != null && hearts.Length > 0 && hearts[0] != null)
        {
            canvas = hearts[0].canvas.rootCanvas;
        }
        else if (lowHealthVignette != null)
        {
            canvas = lowHealthVignette.canvas.rootCanvas;
        }
        if (canvas == null)
        {
            return;
        }

        respawnOverlay = new GameObject("RespawnOverlay", typeof(RectTransform), typeof(Image));
        respawnOverlay.transform.SetParent(canvas.transform, false);
        RectTransform overlayRect = respawnOverlay.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;
        Image grey = respawnOverlay.GetComponent<Image>();
        grey.color = new Color(0.15f, 0.15f, 0.15f, 0.65f);
        grey.raycastTarget = false;

        GameObject textObject = new GameObject("Countdown", typeof(RectTransform));
        textObject.transform.SetParent(respawnOverlay.transform, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        respawnText = textObject.AddComponent<TextMeshProUGUI>();
        respawnText.alignment = TextAlignmentOptions.Center;
        respawnText.fontSize = 80;
        respawnText.color = Color.white;
        respawnText.raycastTarget = false;

        respawnOverlay.SetActive(false);
    }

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
            playerHealth.BindHud(this, hearts, lowHealthVignette, cameraFollow);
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
