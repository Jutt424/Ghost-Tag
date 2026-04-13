using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class AbilityButtonUI : MonoBehaviour
{
    [SerializeField] private PlayerController playerController;
    [SerializeField] private Image cooldownOverlay;
    [SerializeField] private TextMeshProUGUI cooldownText;
    [SerializeField] private Image abilityIcon;

    [Header("Role Icons")]
    [SerializeField] private Sprite thiefIcon;
    [SerializeField] private Sprite magicianIcon;
    [SerializeField] private Sprite doctorIcon;
    [SerializeField] private Sprite fighterIcon;
    [SerializeField] private Sprite guardBoyIcon;
    [SerializeField] private Sprite ghostIcon;   // punch.png assign karo Inspector mein

    private Ability ability;
    private Button button;
    private bool iconSet = false;
    private FusionLauncher fusionLauncher;

    void Awake()
    {
        button = GetComponent<Button>();
        fusionLauncher = FindFirstObjectByType<FusionLauncher>();
        RefreshLocalPlayerController();

        if (cooldownText != null)
            cooldownText.text = "";

        if (abilityIcon != null && abilityIcon.sprite == null)
            abilityIcon.color = new Color(1f, 1f, 1f, 0f);
    }

    void Start()
    {
        if (button != null)
            button.onClick.AddListener(OnButtonPressed);

        if (cooldownOverlay != null)
        {
            cooldownOverlay.fillAmount = 0f;
            cooldownOverlay.gameObject.SetActive(false);
        }
    }

    void Update()
    {
        RefreshLocalPlayerController();

        if (playerController == null) return;

        // Ghost role — koi cooldown nahi, bas icon set karo
        if (playerController.GetRole() == PlayerRole.Ghost)
        {
            if (!iconSet)
            {
                SetIcon();
                iconSet = true;
            }

            if (cooldownOverlay != null)
                cooldownOverlay.gameObject.SetActive(false);

            if (cooldownText != null)
                cooldownText.text = "";

            return;
        }

        // Baaki roles — ability system
        if (ability == null)
        {
            ability = playerController.GetAbility();
            return;
        }

        if (!iconSet)
        {
            SetIcon();
            iconSet = true;
        }

        float progress = ability.GetCooldownProgress();

        if (cooldownOverlay != null)
            cooldownOverlay.gameObject.SetActive(progress > 0f);

        if (progress > 0f)
        {
            if (cooldownOverlay != null)
                cooldownOverlay.fillAmount = progress;

            if (cooldownText != null)
                cooldownText.text = Mathf.Ceil(ability.GetRemainingCooldown()).ToString();
        }
        else
        {
            if (cooldownText != null)
                cooldownText.text = "";
        }
    }

    void SetIcon()
    {
        if (abilityIcon == null) return;

        Sprite icon = null;

        if (playerController.GetRole() == PlayerRole.Ghost)
            icon = ghostIcon;
        else if (ability is ThiefAbility)     icon = thiefIcon;
        else if (ability is MagicianAbility)  icon = magicianIcon;
        else if (ability is DoctorAbility)    icon = doctorIcon;
        else if (ability is FighterAbility)   icon = fighterIcon;
        else if (ability is GuardBoyAbility)  icon = guardBoyIcon;

        if (icon != null)
        {
            abilityIcon.sprite = icon;
            abilityIcon.color = Color.white;
        }
    }

    void OnButtonPressed()
    {
        // Network mode
        if (fusionLauncher != null)
        {
            fusionLauncher.RequestMobileAbility();
            return;
        }

        // Single player fallback — seedha call karo
        if (playerController != null)
            playerController.UseAbility();
    }

    void RefreshLocalPlayerController()
    {
        // Network mode mein — NetworkPlayer.Local se lo
        PlayerController localController = NetworkPlayer.Local != null
            ? NetworkPlayer.Local.GetPlayerController()
            : null;

        // Single player fallback — scene mein dhundo
        if (localController == null)
            localController = FindFirstObjectByType<PlayerController>();

        if (localController != null && localController != playerController)
        {
            playerController = localController;
            ability = null;
            iconSet = false;
        }
    }
}
