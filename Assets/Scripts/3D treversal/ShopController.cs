using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ShopController : MonoBehaviour
{
    private const string TABLE_SELECT_SCENE = "TableSelect";

    private SlotMachineReel reel;
    private Button spinButton;
    private Button nextTableButton;
    private TMP_Text resultText;
    private TMP_Text chipText;

  
    private Sprite purpleButtonSprite;

    private void Start()
    {
        RuntimeUI.EnsureEventSystem();

        purpleButtonSprite = Resources.Load<Sprite>("BtnPurple_variant");

        Canvas canvas = RuntimeUI.CreateCanvas("ShopCanvas", 100);
        canvas.transform.SetParent(transform, false);

        chipText = RuntimeUI.CreateText(canvas.transform, "ChipCounter", "", 44f, new Vector2(40f, 30f), new Vector2(520f, 70f), TextAlignmentOptions.BottomLeft);
        chipText.rectTransform.anchorMin = Vector2.zero;
        chipText.rectTransform.anchorMax = Vector2.zero;
        chipText.rectTransform.pivot = Vector2.zero;
        chipText.rectTransform.anchoredPosition = new Vector2(40f, 30f);

        nextTableButton = RuntimeUI.CreateButton(canvas.transform, "NextTable", "Next Table", new Vector2(700f, -470f), new Vector2(420f, 90f), new Color(0.2f, 0.45f, 0.75f, 1f), 38f);
        nextTableButton.onClick.AddListener(() => SceneManager.LoadScene(TABLE_SELECT_SCENE));

      
        ApplyButtonStyle(nextTableButton);

        GameObject screenPlane = GameObject.Find("ScreenPlane");
        if (screenPlane != null && ItemsManager.Instance != null)
        {
            reel = screenPlane.AddComponent<SlotMachineReel>();
            reel.Build(ItemsManager.Instance.CardArt);

            if (reel.IsBuilt)
                BuildSpinControls(canvas, screenPlane.transform.parent);
        }

        if (ChipManager.Instance != null)
            ChipManager.Instance.ChipsUpdate += OnChipsChanged;

        Refresh();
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

    private void BuildSpinControls(Canvas canvas, Transform machine)
    {
        Vector2 position = new Vector2(0f, -330f);

        Camera camera = Camera.main;
        if (camera != null && TryGetMachineBottom(machine, out Vector3 bottom))
        {
            Vector3 screenPoint = camera.WorldToScreenPoint(bottom);
            if (screenPoint.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform, (Vector2)screenPoint, null, out Vector2 local))
                position = local + new Vector2(0f, -80f);
        }

        spinButton = RuntimeUI.CreateButton(canvas.transform, "Spin", $"Spin ({ItemsManager.SLOT_MACHINE_COST} chips)", position, new Vector2(360f, 90f), new Color(0.75f, 0.2f, 0.2f, 1f), 36f);
        spinButton.onClick.AddListener(Spin);


        ApplyButtonStyle(spinButton);

        resultText = RuntimeUI.CreateText(canvas.transform, "SpinResult", "", 34f, position + new Vector2(0f, -85f), new Vector2(700f, 50f));
    }

    private static bool TryGetMachineBottom(Transform machine, out Vector3 bottom)
    {
        bottom = Vector3.zero;
        if (machine == null) return false;

        Renderer[] renderers = machine.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return false;

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        bottom = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        return true;
    }

    private void Spin()
    {
        if (reel == null || reel.IsSpinning || ItemsManager.Instance == null) return;
        if (!ItemsManager.Instance.TrySpendForSlotMachine()) return;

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

   
    private void ApplyButtonStyle(Button button)
    {
        if (button == null || purpleButtonSprite == null)
            return;

        button.image.sprite = purpleButtonSprite;
        button.image.color = Color.white;
        button.image.type = Image.Type.Simple;
    }
}