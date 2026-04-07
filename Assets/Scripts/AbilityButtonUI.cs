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

    private Ability ability;
    private Button button;
    private bool iconSet = false;

    void Awake()
    {
        button = GetComponent<Button>();

        if (playerController == null)
            playerController = FindFirstObjectByType<PlayerController>();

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
        if (playerController == null) return;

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

        if (ability is ThiefAbility) icon = thiefIcon;
        else if (ability is MagicianAbility) icon = magicianIcon;
        else if (ability is DoctorAbility) icon = doctorIcon;
        else if (ability is FighterAbility) icon = fighterIcon;
        else if (ability is GuardBoyAbility) icon = guardBoyIcon;

        if (icon != null)
        {
            abilityIcon.sprite = icon;
            abilityIcon.color = Color.white;
        }
    }

    void OnButtonPressed()
    {
        if (playerController != null)
            playerController.UseAbility();
    }
}
