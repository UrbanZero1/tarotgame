using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ShopCardUI : MonoBehaviour
{
    private ItemType itemType;
    private int price;
    private bool sold;

    private TMP_Text priceText;
    private TMP_Text nameText;
    private Button buyButton;
    private Image cardImage;
    private ChipManager subscribedChips;

    public void Setup(ItemType item)
    {
        itemType = item;
        price = item.GetPrice();
        sold = false;

        priceText = FindChild<TMP_Text>("PriceText");
        buyButton = FindChild<Button>("BuyButton");
        cardImage = FindChild<Image>("CardImage");
        nameText = FindChild<TMP_Text>("NameText");

        if (nameText == null)
            nameText = RuntimeUI.CreateText(transform, "NameText", item.GetName(), 28f, new Vector2(0f, -112f), new Vector2(240f, 50f));
        else
            nameText.text = item.GetName();

        if (priceText != null)
            priceText.text = price + " Chips";

        Sprite icon = item.GetIcon();

        if (cardImage != null && icon != null)
        {
            cardImage.sprite = icon;
            cardImage.preserveAspect = true;
        }
        else if (icon == null)
        {
            Debug.LogWarning("Icon not found for " + item.GetName());
        }

        SetupTooltip(item);

        if (buyButton != null)
        {
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(BuyItem);
        }
        else
        {
            Debug.LogWarning("BuyButton not found!");
        }

        if (subscribedChips == null && ChipManager.Instance != null)
        {
            subscribedChips = ChipManager.Instance;
            subscribedChips.ChipsUpdate += OnChipsChanged;
        }

        Refresh();
    }

    private void SetupTooltip(ItemType item)
    {
        TooltipTrigger trigger = FindChild<TooltipTrigger>("CardImage");
        if (trigger == null)
        {
            Debug.LogWarning("TooltipTrigger not found on CardImage!");
            return;
        }

        UITooltip tooltip = FindFirstObjectByType<UITooltip>(FindObjectsInactive.Include);
        if (tooltip == null)
        {
            Debug.LogWarning("UITooltip not found in the scene!");
            return;
        }

        trigger.SetTooltip(tooltip);
        trigger.SetText(item.GetDescription());
    }

    private void OnDestroy()
    {
        if (subscribedChips != null)
            subscribedChips.ChipsUpdate -= OnChipsChanged;
    }

    private void OnChipsChanged(int amount)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (buyButton == null)
            return;

        int chips = ChipManager.Instance != null ? ChipManager.Instance.CurrentChips : 0;
        buyButton.interactable = !sold && chips >= price;

        TMP_Text label = RuntimeUI.GetButtonLabel(buyButton);
        if (label != null)
            label.text = sold ? "SOLD" : "BUY";
    }

    private T FindChild<T>(string objectName)
        where T : Component
    {
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name == objectName)
                return child.GetComponent<T>();
        }

        return null;
    }

    private void BuyItem()
    {
        if (sold)
            return;

        if (ItemsManager.Instance == null)
        {
            Debug.LogWarning("ItemsManager not found!");
            return;
        }

        if (ItemsManager.Instance.BuyItem(itemType))
        {
            sold = true;

            if (SoundFXManager.instance != null &&
         ItemsManager.Instance.ItemPurchaseSFX != null)
            {
                SoundFXManager.instance.PlaySound(
                    ItemsManager.Instance.ItemPurchaseSFX,
                    transform);
            }
            Debug.Log("Purchased: " + itemType.GetName());
        }
        else
        {
            Debug.LogWarning("Purchase failed: " + itemType.GetName());
        }

        Refresh();
    }
}
