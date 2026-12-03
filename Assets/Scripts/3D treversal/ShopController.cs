using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ShopController : MonoBehaviour
{
    private const string TABLE_SELECT_SCENE = "TableSelect";
    private const string NEXT_TABLE_BUTTON_NAME = "NextTableButton";
    private const string SPIN_BUTTON_NAME = "SpinButton";

    private SlotMachineReel reel;
    private Button spinButton;
    private Button nextTableButton;
    private TMP_Text resultText;
    private TMP_Text chipText;

    private void Start()
    {
        RuntimeUI.EnsureEventSystem();

        Canvas canvas = RuntimeUI.CreateCanvas("ShopCanvas", 100);
        canvas.transform.SetParent(transform, false);

        chipText = RuntimeUI.CreateText(canvas.transform, "ChipCounter", "", 44f, new Vector2(40f, 30f), new Vector2(520f, 70f), TextAlignmentOptions.BottomLeft);
        chipText.rectTransform.anchorMin = Vector2.zero;
        chipText.rectTransform.anchorMax = Vector2.zero;
        chipText.rectTransform.pivot = Vector2.zero;
        chipText.rectTransform.anchoredPosition = new Vector2(40f, 30f);

        nextTableButton = FindSceneButton(NEXT_TABLE_BUTTON_NAME);
        if (nextTableButton != null)
            nextTableButton.onClick.AddListener(NextTable);

        spinButton = FindSceneButton(SPIN_BUTTON_NAME);

        GameObject screenPlane = GameObject.Find("ScreenPlane");
        if (screenPlane != null && ItemsManager.Instance != null)
        {
            reel = screenPlane.AddComponent<SlotMachineReel>();
            reel.Build(ItemsManager.Instance.CardArt);
        }

        if (spinButton != null)
        {
            if (reel != null && reel.IsBuilt)
            {
                spinButton.onClick.AddListener(Spin);
                resultText = RuntimeUI.CreateText(spinButton.transform, "SpinResult", "", 34f, new Vector2(0f, -85f), new Vector2(700f, 50f));
            }
            else
            {
                spinButton.gameObject.SetActive(false);
            }
        }

        if (ChipManager.Instance != null)
            ChipManager.Instance.ChipsUpdate += OnChipsChanged;

        Refresh();
    }
    private void NextTable()
    {
        if (SoundFXManager.instance != null &&
            ItemsManager.Instance != null)
        {
            SoundFXManager.instance.PlaySound(
                ItemsManager.Instance.TabSwitchingSFX,
                transform);
        }

        SceneManager.LoadScene(TABLE_SELECT_SCENE);
    }
    private void OnDestroy()
    {
        if (ChipManager.Instance != null)
            ChipManager.Instance.ChipsUpdate -= OnChipsChanged;
    }

    private void OnChipsChanged(int amount)
    {
        Refresh();
    }

    private static Button FindSceneButton(string objectName)
    {
        foreach (Button button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (button.gameObject.name == objectName)
                return button;
        }

        Debug.LogWarning($"ShopController could not find a button named {objectName} in the scene.");
        return null;
    }

    private void Spin()
    {
        if (reel == null || reel.IsSpinning || ItemsManager.Instance == null) return;
        if (!ItemsManager.Instance.TrySpendForSlotMachine()) return;
        
        if (SoundFXManager.instance != null)
        {
            SoundFXManager.instance.PlaySound
                (ItemsManager.Instance.CoinSFX,
                transform);
        }

        TarotCardType result = reel.Cards[Random.Range(0, reel.Cards.Count)];

        resultText.text = "";
        reel.Spin(result, () => OnLanded(result));
        Refresh();
    }

    private void OnLanded(TarotCardType result)
    {
        ItemsManager.Instance.AddCard(result);

      
        ItemsManager.Instance.GenerateInventoryCards();

        resultText.text = $"You won {result.GetName()}!";
        Refresh();
    }

    private void Refresh()
    {
        bool spinning = reel != null && reel.IsSpinning;
        int chips = ChipManager.Instance != null ? ChipManager.Instance.CurrentChips : 0;

        if (chipText != null)
            chipText.text = $"Chips: {chips}";

        if (spinButton != null)
            spinButton.interactable = !spinning && chips >= ItemsManager.SLOT_MACHINE_COST;

        if (nextTableButton != null)
            nextTableButton.interactable = !spinning;
    }
}