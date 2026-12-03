
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SlotMachineReel : MonoBehaviour
{
    private const float WINDOW_PIXEL_WIDTH = 400f;

    // NEW: Winning sound duration
    private const float WINNING_SFX_DURATION = 3.5f;

    private static readonly TarotCardType[] cardTypes =
    {
        TarotCardType.WheelOfFortune,
        TarotCardType.TheMagician,
        TarotCardType.TheHangedMan,
        TarotCardType.TheHighPriestess,
        TarotCardType.TheStar
    };

    [SerializeField] private float scrollSpeed = 0.5f;
    [SerializeField] private float surfaceOffset = 0.005f;
    [SerializeField, Range(0f, 1f)] private float cardSpacing = 0.15f;
    [SerializeField] private float spinDuration = 4f;
    [SerializeField] private int spinMinTurns = 3;

    private readonly List<RectTransform> cells = new List<RectTransform>();
    private readonly List<TarotCardType> shownCards = new List<TarotCardType>();
    private GameObject canvasObject;
    private float cardPitch;
    private float position;
    private bool idleScroll = true;

    public bool IsBuilt => cells.Count > 0;
    public bool IsSpinning { get; private set; }
    public IReadOnlyList<TarotCardType> Cards => shownCards;

    public void Build(CardArtTable artTable)
    {
        Renderer plane = GetComponent<Renderer>();
        if (plane == null) return;

        List<Sprite> sprites = new List<Sprite>();

        foreach (TarotCardType type in cardTypes)
        {
            Sprite sprite = artTable != null
                ? artTable.GetCardArt(type.GetName())
                : null;

            if (sprite == null) continue;

            sprites.Add(sprite);
            shownCards.Add(type);
        }

        if (sprites.Count == 0)
        {
            Debug.LogWarning("SlotMachineReel found no tarot card art to show.");
            return;
        }

        Bounds bounds = plane.bounds;
        Vector3 outward = transform.up;
        Quaternion rotation = Quaternion.LookRotation(-outward, Vector3.up);

        float worldWidth = ProjectedSize(rotation * Vector3.right, bounds.size);
        float worldHeight = ProjectedSize(rotation * Vector3.up, bounds.size);

        if (worldWidth <= 0f || worldHeight <= 0f) return;

        float windowWidth = WINDOW_PIXEL_WIDTH;
        float windowHeight = windowWidth * worldHeight / worldWidth;

        canvasObject = new GameObject("SlotMachineReelCanvas", typeof(Canvas));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

        canvasObject.GetComponent<RectTransform>().sizeDelta =
            new Vector2(windowWidth, windowHeight);

        canvasObject.transform.SetPositionAndRotation(
            bounds.center + outward * surfaceOffset, rotation);

        canvasObject.transform.localScale =
            Vector3.one * (worldWidth / windowWidth);

        RectTransform window = RuntimeUI.CreateRect(
            canvasObject.transform,
            "Window",
            Vector2.zero,
            new Vector2(windowWidth, windowHeight));

        Image background = window.gameObject.AddComponent<Image>();
        background.color = new Color(0.02f, 0.02f, 0.04f, 1f);
        background.raycastTarget = false;

        window.gameObject.AddComponent<RectMask2D>();

        cardPitch = windowHeight * (1f + cardSpacing);

        for (int i = 0; i < sprites.Count; i++)
        {
            RectTransform cell = RuntimeUI.CreateRect(
                window,
                "Card " + (i + 1),
                Vector2.zero,
                new Vector2(windowWidth, windowHeight));

            Image image = cell.gameObject.AddComponent<Image>();
            image.sprite = sprites[i];
            image.preserveAspect = true;
            image.raycastTarget = false;

            cells.Add(cell);
        }

        ApplyPosition();
    }

    public void Spin(TarotCardType result, Action onLanded)
    {
        int index = shownCards.IndexOf(result);

        if (index < 0 || IsSpinning) return;

        StartCoroutine(SpinRoutine(index, onLanded));
    }

    private IEnumerator SpinRoutine(int index, Action onLanded)
    {
        IsSpinning = true;
        idleScroll = false;

        // Start spinning SFX
        AudioSource spinningAudio = null;

        if (SoundFXManager.instance != null &&
            ItemsManager.Instance != null)
        {
            spinningAudio = SoundFXManager.instance.PlaySound(
                ItemsManager.Instance.SlotMachineSFX,
                transform);
        }

        int count = cells.Count;
        float start = position;
        float target = index - (count - 1) * 0.5f;

        float distance = spinMinTurns * count +
            Mathf.Repeat(target - start, count);

        float elapsed = 0f;

        while (elapsed < spinDuration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(elapsed / spinDuration);

            position = start + distance *
                (1f - Mathf.Pow(1f - progress, 3f));

            ApplyPosition();

            yield return null;
        }

        position = start + distance;
        ApplyPosition();

        // Stop spinning SFX
        if (spinningAudio != null)
        {
            spinningAudio.Stop();
            Destroy(spinningAudio.gameObject);
        }

        // NEW: Play winning SFX with a time limit
        if (SoundFXManager.instance != null &&
            ItemsManager.Instance != null)
        {
            AudioSource winningAudio =
                SoundFXManager.instance.PlaySound(
                    ItemsManager.Instance.WinningCardSFX,
                    transform);

            if (winningAudio != null)
            {
                Destroy(
                    winningAudio.gameObject,
                    WINNING_SFX_DURATION);
            }
        }

        IsSpinning = false;
        onLanded?.Invoke();
    }

    private void ApplyPosition()
    {
        int count = cells.Count;
        float half = count * 0.5f;

        for (int i = 0; i < count; i++)
        {
            float slot = i - (count - 1) * 0.5f - position;

            slot = Mathf.Repeat(slot + half, count) - half;

            cells[i].anchoredPosition =
                new Vector2(0f, slot * cardPitch);
        }
    }

    private static float ProjectedSize(Vector3 axis, Vector3 size)
    {
        return Mathf.Abs(axis.x) * size.x +
               Mathf.Abs(axis.y) * size.y +
               Mathf.Abs(axis.z) * size.z;
    }

    private void Update()
    {
        if (cells.Count == 0 || IsSpinning || !idleScroll) return;

        position += scrollSpeed * Time.deltaTime;

        ApplyPosition();
    }

    private void OnDestroy()
    {
        if (canvasObject != null)
            Destroy(canvasObject);
    }
}
