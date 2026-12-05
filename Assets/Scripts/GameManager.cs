using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

public partial class GameManager : MonoBehaviour
{
    private const string MENU_SCENE = "MainMenu";
    private const string SHOP_SCENE = "Shop";
    private const int HIGH_PRIESTESS_CARDS = 2;
    private const int STAR_CARDS = 3;
    private int handRevealCount; // How many hand cards the active High Priestess / Star reveals.
    public const int REGULARCARDS = 52;
    public const int TAROT_CARD_OFFSET = REGULARCARDS;
    public const int MAX_TOTAL_CARDS = REGULARCARDS + STARTING_TAROT_CARDS;
    private const int MAX_CARDS_PER_ZONE = REGULARCARDS;
    public const int INVALID_CARD_ID = -1;
    public const int STARTING_TAROT_CARDS = 3;
    
   
    
    [SerializeField] private float holdDuration = 0.5f; // Duration in seconds to trigger a hold event
    [SerializeField] private int startingHands = 3;
    [SerializeField] private int startingActions = 3;
    [SerializeField] private float cardDrawAnimationDuration = 0.35f;
    [SerializeField] private float cardDrawAnimationStagger = 0.08f;
    [SerializeField] private float cardFlipAnimationDuration = 0.3f;
    [SerializeField] private float cardFlipAnimationStagger = 0.08f;

    [Header("Audio")]
    [SerializeField] private AudioClip singleCardDealClip;
    [SerializeField] private AudioClip cardFlipClip;


    [Header("Zone Views")]
    [SerializeField] private ZoneView[] zoneViews;

    [SerializeField] private GameObject cardPrefab;
    [SerializeField] private GameObject tarotCardPrefab;


    [Header("Scoring Visuals")]
    [SerializeField] private Transform totalScorePosition;
    [SerializeField] private GameObject scorePopupPrefab;
    [SerializeField] private Vector3 scorePopupOffset =
    new Vector3(0f, 1f, 0f);
    private bool scorePopupsShown = false;

    [Header("UI Object")] 
    [SerializeField] GameObject uiObject;


    private AbstractCardVisual[] cardVisuals = new AbstractCardVisual[MAX_TOTAL_CARDS];
    private GameStateData state;
    public UIData uiData;

    private int hoveredCardId = INVALID_CARD_ID;
    private int glowCardId = INVALID_CARD_ID;
    private bool started = false;
    private bool cardAnimationInProgress;
    // adding chip rewards prerequisites
    private bool chipsRewarded = false;
    private int chipsEarned = 0;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        state.cards = new CardData[MAX_TOTAL_CARDS];
        state.cardInteractions = new CardInteractionData[MAX_TOTAL_CARDS];
        InitZones();
        CreateDefaultDeck(ref state.cards);
        PopulateDeckZone();
        ShuffleZone(CardZone.DECK);
        uiData.UI = uiObject.GetComponent<GameUI>();
        uiData.UI.Clicked += OnButtonClicked;
        GameStart();
    }
    
    void Restart() {
        state.cards = new CardData[MAX_TOTAL_CARDS];
        state.cardInteractions = new CardInteractionData[MAX_TOTAL_CARDS];
        CreateDefaultDeck(ref state.cards);
        ResetZones();
        DestroyCards();
        PopulateDeckZone();
        ShuffleZone(CardZone.DECK);
        GameStart();
    }
    
    void DestroyCards() {
        hoveredCardId = INVALID_CARD_ID;
        glowCardId = INVALID_CARD_ID;
        for (int i = 0; i < cardVisuals.Length; i++) {
            if (cardVisuals[i] != null) {
                Destroy(cardVisuals[i].gameObject);
                cardVisuals[i] = null;
            }
        }
    }

    void ResetZones() {
        for (int i = 0; i < state.zones.Length; i++) {
            state.zones[i].count = 0;
            state.zones[i].dirty = true;
            for (int j = 0; j < state.zones[i].cardIds.Length; j++) {
                state.zones[i].cardIds[j] = INVALID_CARD_ID;
            }
        }
    }

    private void GameStart() {
        //chip reward stuff

        chipsRewarded = false;
        chipsEarned = 0;
        chipBreakdownText = "";
        CreateStartingTarotCards();
        state.game.state = GameState.START;
        state.game.currentPoints = 0;
        state.game.pointsGoal = TransitionData.currentGoal;
        state.game.cardsSelected = new List<int>();
        state.game.actionsRemaining = GetStartingActions();
        state.game.handsRemaining = GetStartingHands();
        state.handStart = new HandStartData{};
        InitHandStartData(ref state.handStart);
        UpdateDirtyZones();
        DrawCards(CardZone.PLAYER, 5);
        uiData.dirty = true;
        started = true;
    }

    // Tarot cards with a working effect, besides the Wheel of Fortune (always the first card).
    // Starting cards 2 and 3 are picked from this list; add new cards here as they are built.
    private static readonly TarotCardType[] ImplementedTarotCards = {
        TarotCardType.WheelOfFortune,
        TarotCardType.TheMagician,
        TarotCardType.TheHangedMan,
        TarotCardType.TheHighPriestess,
        TarotCardType.TheStar,
    };

    // Reward chips method here is the function that works together with ChipManager and
    // CasinoManager scripsts
    private void ChipAward()
    {
        // to prevent duplication
        if (chipsRewarded)
            return;

        if (ChipManager.Instance == null)
        {
            Debug.LogError("Chip manager is missing, you cant get Chips Michael Effed up");
            return;
        }
        int reward = CalculateChipReward(out chipBreakdownText);

        ChipManager.Instance.RewardChips(reward);



        chipsEarned = reward;
        chipsRewarded = true;

        Debug.Log(
            $"I won {TransitionData.currentDifficulty}" + $"Earned {chipsEarned} Chips" +
            $"Total chip bank: {ChipManager.Instance.CurrentChips}");
    }
    private void CreateStartingTarotCards() {
        //Old method to generate starting tarot cards from the ImplementedTarotCards array, now replaced with ItemsManager to get owned cards.
        //List<TarotCardType> remainingCards = new List<TarotCardType>(ImplementedTarotCards); 

        List<TarotCardType> remainingCards;
        if (ItemsManager.Instance == null)
        {
            remainingCards = new List<TarotCardType>(ImplementedTarotCards);
        }
        else {
            remainingCards = new List<TarotCardType>(ItemsManager.Instance.GetOwnedCards());
        }


        if (ItemsManager.Instance == null)
        {
            Debug.LogWarning("No ItemsManager found!");
            return;
        }

        for (int i = 0; i < STARTING_TAROT_CARDS; i++) {
            if (remainingCards.Count == 0) break;

            int randomIndex = UnityEngine.Random.Range(0, remainingCards.Count);
            TarotCardType selectedType = remainingCards[randomIndex];
            remainingCards.RemoveAt(randomIndex);

            int cardId = TAROT_CARD_OFFSET + i;
            CardData tarotCard = new CardData {
                id = cardId,
                kind = CardKind.Tarot,
                tarotType = selectedType,
                zone = CardZone.TAROT,
                visualDirty = true,
            };
            
            state.cards[cardId] = tarotCard;
            SpawnTarotCard(tarotCard);
            AddCardToZone(cardId, CardZone.TAROT);
        }
    }
    
    private void SpawnTarotCard(CardData tarotCard) {
        ZoneView zoneView = zoneViews[(int)CardZone.TAROT];
        
        GameObject newCard = Instantiate(tarotCardPrefab);
        TarotCardVisual visual = newCard.GetComponent<TarotCardVisual>();
        
        visual.Initialize(state, tarotCard.id);
        
        visual.PointerEntered += OnCardPointerEntered;
        visual.PointerExited += OnCardPointerExited;
        visual.PointerPressed += OnCardPointerPressed;
        visual.PointerReleased += OnCardPointerReleased;
        
        cardVisuals[tarotCard.id] = visual;
        
        if (zoneView.anchor == null) {
            Debug.LogError($"Tarot ZoneView has no anchor assigned.");
            return;
        }

        visual.transform.SetParent(zoneView.anchor, false);
        
        MarkZoneDirty(CardZone.TAROT);
    }

    private void InitHandStartData(ref HandStartData handStartData) {
        handStartData.playerSelectedCount = 0;
        handStartData.playerSelectedCards = new int[2];
        handStartData.state = HandStartState.WAITING_FOR_PLAYER_SELECTION;
    }

    private void InitZones() {
        state.zones = new CardZoneData[(int)CardZone.COUNT];
        for (int i = 0; i < (int)CardZone.COUNT; i++) {

            int[] cardIds = new int[MAX_CARDS_PER_ZONE];
            for (int j = 0; j < cardIds.Length; j++)
            {
                cardIds[j] = INVALID_CARD_ID;
            }

            state.zones[i] = new CardZoneData {
                zone = (CardZone)i,
                cardIds = cardIds,
                count = 0, 
                dirty = true,
            };
        }

    }

    private void SpawnCard(int cardId) {
        GameObject newCard = Instantiate(cardPrefab);
        CardVisual visual = newCard.GetComponent<CardVisual>();
        
        visual.Initialize(state, cardId);
        
        visual.PointerEntered += OnCardPointerEntered;
        visual.PointerExited += OnCardPointerExited;
        visual.PointerPressed += OnCardPointerPressed;
        visual.PointerReleased += OnCardPointerReleased;
        
        cardVisuals[cardId] = visual;

        CardZone zone = state.cards[cardId].zone;
        Debug.Log($"Spawned {state.cards[cardId]} in {zone}");
        
        MarkZoneDirty(zone);
    }

    private void MarkZoneDirty(CardZone zone) {
        state.zones[(int)zone].dirty = true;
    }

    // ReSharper disable Unity.PerformanceAnalysis
    public bool IsValidCardId(int cardId) {
        if (cardId < 0 || cardId >= state.cards.Length) {
            Debug.LogError($"Invalid card ID: {cardId}");
            return false;
        }

        return true;
    }

    private void OnCardPointerEntered(AbstractCardVisual visual, PointerEventData eventData) {
        // if (visualType == typeof(TarotCardVisual)) {;
        //     Debug.Log($"Tarot card hovered: {state.cards[cardId].tarotType}");
        // }
        // else if (visualType == typeof(CardVisual)) {
        //     Debug.Log($"Card hovered: {state.cards[cardId]}");
        // }
        // else {
        //     Debug.LogError($"Unknown visual type: {visualType}");
        // }
        int cardId = visual.cardId;
        hoveredCardId = cardId;
        if (visual is TarotCardVisual) {
            Debug.Log("Hovered over Tarot card: " + state.cards[cardId].tarotType);
            ShowToolTip(visual);
            return;
        }

        CardInteractionData interaction = state.cardInteractions[cardId];
        interaction.hovered = true;
        state.cardInteractions[cardId] = interaction;
    }

    // The tooltip follows the cursor by itself; it only needs to be shown and hidden.
    private void ShowToolTip(AbstractCardVisual visual) {
        uiData.UI.tooltip.Show(state.cards[visual.cardId].tarotType.GetDescription());
    }

    private void HideToolTip() {
        uiData.UI.tooltip.Hide();
    }

    private void OnCardPointerExited(AbstractCardVisual visual, PointerEventData eventData) {
        int cardId = visual.cardId;
        if (hoveredCardId == cardId)
            hoveredCardId = INVALID_CARD_ID;
        if (visual is TarotCardVisual) {
            Debug.Log("Stopped hovering over Tarot card: " + state.cards[cardId].tarotType);
            HideToolTip();
            return;
        }
        
        if (!IsValidCardId(cardId)) return;
        
        CardInteractionData interaction = state.cardInteractions[cardId];
        interaction.hovered = false;
        state.cardInteractions[cardId] = interaction;
    }

    private void OnCardPointerPressed(AbstractCardVisual visual, PointerEventData eventData) {
        if (cardAnimationInProgress) return;

        int cardId = visual.cardId;
        if (!IsValidCardId(cardId)) return;
        
        CardInteractionData interaction = state.cardInteractions[cardId];
        interaction.pressed = true;
        interaction.holdTriggered = false;
        interaction.pressedTime = Time.time;
        state.cardInteractions[cardId] = interaction;
    }

    private void OnCardPointerReleased(AbstractCardVisual visual, PointerEventData eventData) {
        if (cardAnimationInProgress) return;

        int cardId = visual.cardId;
        if (!IsValidCardId(cardId)) return;

        CardInteractionData interaction = state.cardInteractions[cardId];
        if (!interaction.pressed) return;

        interaction.pressed = false;
        state.cardInteractions[cardId] = interaction;

        if (!interaction.holdTriggered) {
            OnCardClicked(cardId);
        }
    }
    
    private void OnCardClicked(int cardId) {
        if (cardAnimationInProgress) return;

        CardData card = state.cards[cardId];
        Debug.Log($"Card clicked: {card}");

        switch (state.game.state) {
            case GameState.START:
                switch (state.handStart.state) {
                    case HandStartState.WAITING_FOR_PLAYER_SELECTION:
                        if (!state.cards[cardId].facedown
                            || state.cards[cardId].zone != CardZone.PLAYER) {
                            break;
                        }

                        int selectedIndex = FindSelectedCardIndex(cardId);
                        if (selectedIndex >= 0) {
                            RemoveSelectedCard(selectedIndex);
                        }
                        else if (state.handStart.playerSelectedCount
                            < state.handStart.playerSelectedCards.Length) {
                            state.handStart.playerSelectedCards[state.handStart.playerSelectedCount++] = cardId;
                            cardVisuals[cardId]?.SetSelected(true);
                        }
                        uiData.dirty = true;
                        break;
                }

                break;
            case GameState.PLAY:
                switch (state.game.turnState) {
                    case TurnStates.PLAY_TAROT:
                        if (IsTarotCardSelected(cardId)) {
                            if (state.game.cardsSelected.Count < 1) {
                                state.game.cardsSelected.Add(cardId);
                            }
                            state.game.cardsSelected[0] = cardId;
                        }
                        break;
                    case TurnStates.HAND_REVEAL_SELECT:
                        if (state.cards[cardId].zone != CardZone.PLAYER
                            || !state.cards[cardId].facedown) {
                            break;
                        }

                        if (state.game.cardsSelected.Remove(cardId)) {
                            cardVisuals[cardId]?.SetSelected(false);
                        }
                        else if (state.game.cardsSelected.Count < GetHandRevealTarget()) {
                            state.game.cardsSelected.Add(cardId);
                            cardVisuals[cardId]?.SetSelected(true);
                        }
                        uiData.dirty = true;
                        break;
                    case TurnStates.REPLACE:
                    case TurnStates.HANGED_MAN_SELECT:
                        if (state.cards[cardId].zone == CardZone.PLAYER) {
                            if (state.game.cardsSelected.Count < 1) {
                                state.game.cardsSelected.Add(cardId);
                            }
                            state.game.cardsSelected[0] = cardId;
                        }
                        break;
                }
                break;
        }
    }

    private int GetHandRevealTarget() {
        return Mathf.Min(handRevealCount, CountFaceDownCardsInZone(CardZone.PLAYER));
    }

    private bool IsStartSelectionComplete() {
        return state.handStart.playerSelectedCount >= state.handStart.playerSelectedCards.Length;
    }

    private bool IsHandRevealSelectionComplete() {
        return state.game.cardsSelected.Count >= GetHandRevealTarget();
    }

    private void ContinueRun() {
        if (!RunData.IsActive) {
            SceneManager.LoadScene(MENU_SCENE);
            return;
        }

        RunData.AdvanceTable();
        SceneManager.LoadScene(SHOP_SCENE);
    }

    private void ConfirmSelection() {
        if (state.game.state == GameState.START
            && state.handStart.state == HandStartState.WAITING_FOR_PLAYER_SELECTION
            && IsStartSelectionComplete()) {
            state.handStart.state = HandStartState.PLAYER_SELECTION_DONE;
            uiData.dirty = true;
            return;
        }

        if (state.game.state == GameState.PLAY
            && state.game.turnState == TurnStates.HAND_REVEAL_SELECT
            && IsHandRevealSelectionComplete()) {
            int[] chosenIds = state.game.cardsSelected.ToArray();
            state.game.cardsSelected.Clear();
            state.game.turnState = TurnStates.TAROT_EFFECT;
            uiData.dirty = true;
            StartCoroutine(PlayHandRevealRoutine(chosenIds));
        }
    }

    private bool IsCardSelectable(int cardId) {
        if (cardAnimationInProgress || cardId < 0 || cardId >= state.cards.Length) return false;

        CardData card = state.cards[cardId];

        switch (state.game.state) {
            case GameState.START:
                if (state.handStart.state != HandStartState.WAITING_FOR_PLAYER_SELECTION) return false;
                return card.zone == CardZone.PLAYER
                    && card.facedown
                    && (FindSelectedCardIndex(cardId) >= 0
                        || state.handStart.playerSelectedCount < state.handStart.playerSelectedCards.Length);
            case GameState.PLAY:
                switch (state.game.turnState) {
                    case TurnStates.PLAY_TAROT:
                        return card.kind == CardKind.Tarot;
                    case TurnStates.REPLACE:
                    case TurnStates.HANGED_MAN_SELECT:
                        return card.zone == CardZone.PLAYER;
                    case TurnStates.HAND_REVEAL_SELECT:
                        return card.zone == CardZone.PLAYER
                            && card.facedown
                            && (state.game.cardsSelected.Contains(cardId)
                                || state.game.cardsSelected.Count < GetHandRevealTarget());
                }
                return false;
        }

        return false;
    }

    private void UpdateHoverGlow() {
        int desired = hoveredCardId != INVALID_CARD_ID && IsCardSelectable(hoveredCardId)
            ? hoveredCardId
            : INVALID_CARD_ID;
        if (desired == glowCardId) return;

        if (glowCardId != INVALID_CARD_ID)
            cardVisuals[glowCardId]?.SetHovered(false);

        glowCardId = desired;

        if (glowCardId != INVALID_CARD_ID)
            cardVisuals[glowCardId]?.SetHovered(true);
    }

    private int FindSelectedCardIndex(int cardId)
    {
        for (int i = 0; i < state.handStart.playerSelectedCount; i++) {
            if (state.handStart.playerSelectedCards[i] == cardId)
                return i;
        }

        return -1;
    }

    private void RemoveSelectedCard(int selectedIndex)
    {
        int cardId = state.handStart.playerSelectedCards[selectedIndex];
        cardVisuals[cardId]?.SetSelected(false);

        for (int i = selectedIndex; i < state.handStart.playerSelectedCount - 1; i++) {
            state.handStart.playerSelectedCards[i] =
                state.handStart.playerSelectedCards[i + 1];
        }

        state.handStart.playerSelectedCount--;
        state.handStart.playerSelectedCards[state.handStart.playerSelectedCount] =
            INVALID_CARD_ID;
    }
    
    private void OnButtonClicked(ButtonCommands command) {
        if (cardAnimationInProgress && command != ButtonCommands.MAIN_MENU) return;

        switch (command) {
            case ButtonCommands.DRAW:
                DrawCards(CardZone.PLAYER_DRAW, 1, false);
                state.game.actionsRemaining--;
                state.game.turnState = TurnStates.DRAW;
                uiData.dirty = true;
                break;
            case ButtonCommands.PLAY_TAROT:
                if (state.zones[(int)CardZone.TAROT].count == 0)
                    break;

                state.game.actionsRemaining--;
                state.game.turnState = TurnStates.PLAY_TAROT;
                state.game.cardsSelected.Clear();
                uiData.dirty = true;
                break;
            //used to soft block players if they dont own any tarot cards,
            //but now we just hide the button in that case 
            //case ButtonCommands.PLAY_TAROT:
            //    state.game.actionsRemaining--;
            //    state.game.turnState = TurnStates.PLAY_TAROT;
            //    state.game.cardsSelected.Clear();
            //    uiData.dirty = true;
            //    break;

            case ButtonCommands.DISCARD:
                state.game.turnState = TurnStates.DISCARD;
                uiData.dirty = true;
                break;
            case ButtonCommands.PASS:
                state.game.hasPassed = true;
                state.game.turnState = TurnStates.END;
                break;
            case ButtonCommands.REPLACE:
                state.game.cardsSelected.Clear();
                state.game.turnState = TurnStates.REPLACE;
                uiData.dirty = true;
                break;
            case ButtonCommands.SUIT_HEARTS:
                DeclareMagicianSuit(CardSuit.Hearts);
                break;
            case ButtonCommands.SUIT_DIAMONDS:
                DeclareMagicianSuit(CardSuit.Diamonds);
                break;
            case ButtonCommands.SUIT_CLUBS:
                DeclareMagicianSuit(CardSuit.Clubs);
                break;
            case ButtonCommands.SUIT_SPADES:
                DeclareMagicianSuit(CardSuit.Spades);
                break;
            case ButtonCommands.CONFIRM:
                ConfirmSelection();
                break;
            case ButtonCommands.CONTINUE:
                ContinueRun();
                break;
            case ButtonCommands.MAIN_MENU:
                RunData.EndRun();
                SceneManager.LoadScene(MENU_SCENE);
                break;
            case ButtonCommands.EXIT:
                #if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
                #else
                Application.Quit();
                #endif
                break;
        }
    }

    private void ResetCardInteraction(int cardId) {
        state.cardInteractions[cardId] = default;
    }

    // ReSharper disable Unity.PerformanceAnalysis
    private void OnCardHeld(int cardId) {
        CardData card = state.cards[cardId];
        Debug.Log($"Card held: {card}");
    }

    private void MoveCard(int cardId, CardZone dest) {
        CardData card = state.cards[cardId];
        CardZone source = card.zone;

        RemoveCardFromZone(cardId, source);
        AddCardToZone(cardId, dest);

        state.cards[cardId].zone = dest;
        // Implement if we care where a card is in a specific zone
        // card.zoneIndex = state.zones[(int)dest].count - 1;
        
        ResetCardInteraction(cardId);
        
        MarkZoneDirty(source);
        MarkZoneDirty(dest);
    }

    private void MoveCardsWithAnimation(int[] cardIds, CardZone destination) {
        if (cardIds == null || cardIds.Length == 0)
            return;

        List<CardMoveAnimation> moves = new List<CardMoveAnimation>();
        for (int i = 0; i < cardIds.Length; i++) {
            int cardId = cardIds[i];
            if (!IsValidCardId(cardId))
                continue;

            AbstractCardVisual visual = cardVisuals[cardId];
            moves.Add(new CardMoveAnimation {
                visual = visual,
                startPosition = visual != null ? visual.transform.position : Vector3.zero,
                targetPosition = Vector3.zero
            });
            MoveCard(cardId, destination);
        }

        UpdateDirtyZones();

        for (int i = 0; i < moves.Count; i++) {
            CardMoveAnimation move = moves[i];
            if (move.visual != null)
                move.targetPosition = move.visual.transform.position;
            moves[i] = move;
        }

        StartCoroutine(AnimateCardMoves(moves));
    }

    private void AddCardToZone(int cardId, CardZone zone) {
        CardZoneData zoneData = state.zones[(int)zone];

        zoneData.cardIds[zoneData.count] = cardId;
        zoneData.count++;

        state.zones[(int)zone] = zoneData;
    }

    private void RemoveCardFromZone(int cardId, CardZone zone) {
        CardZoneData zoneData = state.zones[(int)zone];

        int removeIndex = -1;

        for (int i = 0; i < zoneData.count; i++) {
            if (zoneData.cardIds[i] == cardId) {
                removeIndex = i;
                break;
            }
        }

        if (removeIndex < 0) return;

        for (int i = removeIndex; i < zoneData.count - 1; i++) {
            zoneData.cardIds[i] = zoneData.cardIds[i + 1];
        }
        
        zoneData.count--;
        state.zones[(int)zone] = zoneData;
    }

    private void PopulateDeckZone() {
        for (int cardId = 0; cardId < REGULARCARDS; cardId++) {
            AddCardToZone(cardId, CardZone.DECK);
            SpawnCard(cardId);
        }
    }

    private bool CreateDefaultDeck(ref CardData[] deck){
        if (deck == null || deck.Length < REGULARCARDS) return false;

        int cardId = 0;

        foreach (CardSuit suit in Enum.GetValues(typeof(CardSuit))) {
            for (int value = 1; value <= 13; value++) {
                deck[cardId] = new CardData{
                    id = cardId,
                    kind = CardKind.Standard,
                    value = value,
                    suit = suit,
                    zone = CardZone.DECK,
                    facedown = true,
                    visualDirty = true
                };
                cardId++;
            }
        }
        
        return true;
    }
    private void DrawCards(CardZone destination, int amount, bool facedown = true) {
        List<CardMoveAnimation> moves = new List<CardMoveAnimation>();

        for (int i = 0; i < amount; i++){
            int cardId = GetTopCardInZone(CardZone.DECK);

            if (cardId < 0) break;

            AbstractCardVisual visual = cardVisuals[cardId];
            Vector3 startPosition = visual != null ? visual.transform.position : Vector3.zero;
            
            MoveCard(cardId, destination);

            CardData card = state.cards[cardId];
            
            card.facedown = facedown;
            card.visualDirty = true;

            state.cards[cardId] = card;

            moves.Add(new CardMoveAnimation {
                visual = visual,
                startPosition = startPosition,
                targetPosition = startPosition,
            });

            StartCoroutine(PlayCardDealSound(cardDrawAnimationStagger * i));
        }

        UpdateDirtyZones();

        for (int i = 0; i < moves.Count; i++) {
            CardMoveAnimation move = moves[i];
            if (move.visual != null)
                move.targetPosition = move.visual.transform.position;
            moves[i] = move;
        }

        if (moves.Count > 0)
            StartCoroutine(AnimateCardMoves(moves));
    }

    private IEnumerator PlayCardDealSound(float delay) {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        if (SoundFXManager.instance == null) yield break;

        FindZoneView(CardZone.DECK, out ZoneView deckView);
        SoundFXManager.instance.PlaySound(
            singleCardDealClip,
            deckView.anchor != null ? deckView.anchor : transform);
    }

    private IEnumerator PlaySelectionReveal() {
        int selectedCount = state.handStart.playerSelectedCount;
        int[] selectedCards = new int[selectedCount];
        Array.Copy(state.handStart.playerSelectedCards, selectedCards, selectedCount);

        for (int i = 0; i < selectedCards.Length; i++)
            cardVisuals[selectedCards[i]]?.SetSelected(false);

        yield return StartCoroutine(PlayFlipBatch(selectedCards, false));
        yield return new WaitForSeconds(2f);
        yield return StartCoroutine(PlayFlipBatch(selectedCards, true));

        state.game.state = GameState.PLAY;
        state.game.turnState = TurnStates.BEGIN;
        uiData.dirty = true;
    }

    private void DeclareMagicianSuit(CardSuit suit) {
        if (state.game.turnState != TurnStates.MAGICIAN_DECLARE) return;

        state.game.turnState = TurnStates.TAROT_EFFECT;
        uiData.UI.EnableSuitButtons(false);
        StartCoroutine(PlayMagicianRoutine(suit));
    }

    private IEnumerator PlayWheelOfFortuneRoutine() {
        cardAnimationInProgress = true;

        // Show a new random number every frame for 2 seconds.
        float endTime = Time.time + 2f;
        while (Time.time < endTime) {
            uiData.UI.UpdateMiddleText(UnityEngine.Random.Range(1, 14).ToString());
            yield return null;
        }

        int chosen = UnityEngine.Random.Range(1, 14);
        uiData.UI.UpdateMiddleText($"Wheel of Fortune: {chosen}");
        TarotCardTypeExtensions.ApplyWheelOfFortuneValue(ref state, chosen);

        int[] handIds = GetZoneCardIds(CardZone.PLAYER);

        // PlayFlipBatch clears cardAnimationInProgress when it finishes, so re-assert it.
        yield return StartCoroutine(PlayFlipBatch(handIds, false));
        cardAnimationInProgress = true;
        yield return new WaitForSeconds(1f);
        yield return StartCoroutine(PlayFlipBatch(handIds, true));

        cardAnimationInProgress = false;
        state.game.turnState = TurnStates.END;
        uiData.dirty = true;
    }

    private IEnumerator PlayMagicianRoutine(CardSuit declared) {
        cardAnimationInProgress = true;

        int topId = GetTopCardInZone(CardZone.DECK);
        if (topId < 0) {
            uiData.UI.UpdateMiddleText("The deck is empty");
            yield return new WaitForSeconds(1.5f);
            cardAnimationInProgress = false;
            state.game.turnState = TurnStates.END;
            uiData.dirty = true;
            yield break;
        }

        uiData.UI.UpdateMiddleText($"Declared {declared}");
        yield return StartCoroutine(PlayFlipBatch(new[] { topId }, false));
        cardAnimationInProgress = true;

        CardData top = state.cards[topId];
        bool match = top.suit == declared;
        int delta = match ? top.value : -top.value;
        state.game.currentPoints += delta;

        uiData.UI.UpdatePlayerPointsText($"{state.game.currentPoints}");
        uiData.UI.UpdateMiddleText(
            $"{GetRankLabel(top.value)} of {top.suit}: {(match ? "Match" : "No match")} ({(delta >= 0 ? "+" : "")}{delta})");
        yield return new WaitForSeconds(1.5f);

        // AnimateCardMoves sets cardAnimationInProgress synchronously and clears it when done.
        MoveCardsWithAnimation(new[] { topId }, CardZone.DISCARD);
        while (cardAnimationInProgress)
            yield return null;

        state.game.turnState = TurnStates.END;
        uiData.dirty = true;
    }

    private int[] GetZoneCardIds(CardZone zone) {
        CardZoneData zoneData = state.zones[(int)zone];
        int[] cardIds = new int[zoneData.count];
        Array.Copy(zoneData.cardIds, cardIds, zoneData.count);
        return cardIds;
    }

    private IEnumerator PlayHangedManLookRoutine() {
        cardAnimationInProgress = true;
        uiData.UI.UpdateMiddleText("Look at your hand");

        // PlayFlipBatch clears cardAnimationInProgress when it finishes, so clicks work afterwards.
        yield return StartCoroutine(PlayFlipBatch(GetZoneCardIds(CardZone.PLAYER), false));

        cardAnimationInProgress = false;
        state.game.turnState = TurnStates.HANGED_MAN_SELECT;
        uiData.dirty = true;
    }

    private IEnumerator PlayHangedManReplaceRoutine(int discardId) {
        cardAnimationInProgress = true;

        int drawId = GetTopCardInZone(CardZone.DECK);
        if (drawId < 0) {
            uiData.UI.UpdateMiddleText("The deck is empty");
            yield return new WaitForSeconds(1f);
            yield return StartCoroutine(PlayFlipBatch(GetZoneCardIds(CardZone.PLAYER), true));
            cardAnimationInProgress = false;
            state.game.turnState = TurnStates.END;
            uiData.dirty = true;
            yield break;
        }

        // Draw the new card face-up into the draw slot and let the player see it.
        // AnimateCardMoves sets cardAnimationInProgress synchronously and clears it when done.
        DrawCards(CardZone.PLAYER_DRAW, 1, false);
        while (cardAnimationInProgress)
            yield return null;
        cardAnimationInProgress = true;

        CardData drawn = state.cards[drawId];
        uiData.UI.UpdateMiddleText($"Drew {GetRankLabel(drawn.value)} of {drawn.suit}");
        yield return new WaitForSeconds(1f);

        // Discard the chosen (already face-up) card; the new card takes its slot.
        ReplaceCardFromDraw(drawId, discardId);
        while (cardAnimationInProgress)
            yield return null;

        yield return StartCoroutine(PlayFlipBatch(GetZoneCardIds(CardZone.PLAYER), true));

        cardAnimationInProgress = false;
        state.game.turnState = TurnStates.END;
        uiData.dirty = true;
    }

    private int CountFaceDownCardsInZone(CardZone zone) {
        CardZoneData zoneData = state.zones[(int)zone];
        int count = 0;
        for (int i = 0; i < zoneData.count; i++) {
            if (state.cards[zoneData.cardIds[i]].facedown)
                count++;
        }

        return count;
    }

    // Shared by The High Priestess and The Star: briefly reveal the chosen hand cards.
    private IEnumerator PlayHandRevealRoutine(int[] cardIds) {
        cardAnimationInProgress = true;

        for (int i = 0; i < cardIds.Length; i++)
            cardVisuals[cardIds[i]]?.SetSelected(false);

        uiData.UI.UpdateMiddleText("Memorise these cards");

        // PlayFlipBatch clears cardAnimationInProgress when it finishes, so re-assert it.
        yield return StartCoroutine(PlayFlipBatch(cardIds, false));
        cardAnimationInProgress = true;
        yield return new WaitForSeconds(2f);
        yield return StartCoroutine(PlayFlipBatch(cardIds, true));

        cardAnimationInProgress = false;
        state.game.turnState = TurnStates.END;
        uiData.dirty = true;
    }

    private static string GetRankLabel(int value) {
        switch (value) {
            case 1: return "Ace";
            case 11: return "Jack";
            case 12: return "Queen";
            case 13: return "King";
            default: return value.ToString();
        }
    }

    private IEnumerator PlayFlipBatch(int[] cardIds, bool facedown) {
        if (cardIds == null || cardIds.Length == 0)
            yield break;

        cardAnimationInProgress = true;
        int completedCount = 0;

        for (int i = 0; i < cardIds.Length; i++) {
            int cardId = cardIds[i];
            if (!IsValidCardId(cardId)) {
                completedCount++;
                continue;
            }

            state.cards[cardId].facedown = facedown;
            state.cards[cardId].visualDirty = false;
            StartCoroutine(StartFlipAfterDelay(
                cardId,
                facedown,
                cardFlipAnimationStagger * i,
                () => completedCount++));
        }

        while (completedCount < cardIds.Length)
            yield return null;

        cardAnimationInProgress = false;
    }

    private IEnumerator StartFlipAfterDelay(
        int cardId,
        bool facedown,
        float delay,
        Action onComplete) {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        AbstractCardVisual visual = cardVisuals[cardId];
        if (visual == null) {
            onComplete?.Invoke();
            yield break;
        }

        if (SoundFXManager.instance != null)
            SoundFXManager.instance.PlaySound(cardFlipClip, visual.transform);

        visual.PlayFlip(facedown, cardFlipAnimationDuration, onComplete);
    }

    private IEnumerator AnimateCardMoves(List<CardMoveAnimation> moves) {
        cardAnimationInProgress = true;

        float totalDuration = cardDrawAnimationStagger * Mathf.Max(0, moves.Count - 1)
            + Mathf.Max(0.01f, cardDrawAnimationDuration);
        float duration = Mathf.Max(0.01f, cardDrawAnimationDuration);
        float elapsed = 0f;

        for (int i = 0; i < moves.Count; i++) {
            if (moves[i].visual != null)
                moves[i].visual.transform.position = moves[i].startPosition;
        }

        while (elapsed < totalDuration) {
            elapsed += Time.deltaTime;

            for (int i = 0; i < moves.Count; i++) {
                CardMoveAnimation move = moves[i];
                if (move.visual == null) continue;

                float moveElapsed = elapsed - cardDrawAnimationStagger * i;
                if (moveElapsed <= 0f) {
                    move.visual.transform.position = move.startPosition;
                    continue;
                }

                float progress = Mathf.Clamp01(moveElapsed / duration);
                move.visual.transform.position = Vector3.Lerp(
                    move.startPosition,
                    move.targetPosition,
                    Mathf.SmoothStep(0f, 1f, progress));
            }

            yield return null;
        }

        for (int i = 0; i < moves.Count; i++) {
            if (moves[i].visual != null)
                moves[i].visual.transform.position = moves[i].targetPosition;
        }

        cardAnimationInProgress = false;
        uiData.dirty = true;
    }

    private int GetFirstCardInZone(CardZone zone) {
        CardZoneData zoneData = state.zones[(int)zone];

        if (zoneData.count == 0) {
            Debug.Log("No cards in zone " + zone + " to draw.");
            return -1;
        }

        return zoneData.cardIds[0];
    }

    // StackCardLayout puts the last card in a zone visually on top, so draw from the end.
    private int GetTopCardInZone(CardZone zone) {
        CardZoneData zoneData = state.zones[(int)zone];

        if (zoneData.count == 0) {
            Debug.Log("No cards in zone " + zone + " to draw.");
            return -1;
        }

        return zoneData.cardIds[zoneData.count - 1];
    }

    private void ShuffleZone(CardZone zone) {
        CardZoneData zoneData = state.zones[(int)zone];

        System.Random rand = new System.Random();


        for (int i = 0; i < zoneData.count; i++)
        {
            int randIdx = rand.Next(i + 1);   

            int temp = zoneData.cardIds[i];
            zoneData.cardIds[i] = zoneData.cardIds[randIdx];
            zoneData.cardIds[randIdx] = temp;
        }

        zoneData.dirty = true;
        state.zones[(int)zone] = zoneData;
    }


    private void UpdateDirtyZones() {
        for (int i = 0; i < state.zones.Length; i++) {
            if (!state.zones[i].dirty)
                continue;

            LayoutZone((CardZone)i);
            state.zones[i].dirty = false;
        }
    }

    // ReSharper disable Unity.PerformanceAnalysis
    private void LayoutZone(CardZone zone) {
        FindZoneView(zone, out ZoneView view);
        CardZoneData zoneData = state.zones[(int)zone];
        view.layout.Layout(
            zoneData.cardIds,
            zoneData.count,
            cardVisuals,
            view.anchor);
    }

    private bool FindZoneView(CardZone zone, out ZoneView result) {
        for (int i = 0; i < zoneViews.Length; i++) {
            if (zoneViews[i].zone == zone) {
                result = zoneViews[i];
                return true;
            }
        }

        result = default;
        return false;
    }

    private void UpdateCardVisuals() {
        for (int i = 0; i < state.cards.Length; i++) {
            if (!state.cards[i].visualDirty)
                continue;


            AbstractCardVisual visual = cardVisuals[i];
            if (visual) {
                visual.UpdateVisuals();
            }

            state.cards[i].visualDirty = false;
        }
    }

    private void UpdateCardInteractions() {
        if (cardAnimationInProgress) return;

        float currentTime = Time.time;
        
        for (int cardId = 0; cardId < state.cardInteractions.Length; cardId++) {
            CardInteractionData interaction = state.cardInteractions[cardId];
            
            if (!interaction.pressed) continue; 
            if (interaction.holdTriggered) continue;
            
            float heldDuration = currentTime - interaction.pressedTime;
            
            if (heldDuration < holdDuration) continue;
            
            interaction.holdTriggered = true;
            state.cardInteractions[cardId] = interaction;
            
            OnCardHeld(cardId);
        }
    }
    
    private int CalculateZonePoints(CardZone zone) {
        int points = 0;
        CardZoneData zoneData = state.zones[(int)zone];

        for (int i = 0; i < zoneData.count; i++) {
            int cardId = zoneData.cardIds[i];
            points += state.cards[cardId].value;
        }

        return points;
    }

    private void UpdateUI() {
        if (!uiData.dirty) return;
        uiData.dirty = false;
        switch (state.game.state) {
            case GameState.START:
                switch (state.handStart.state) {
                    case HandStartState.WAITING_FOR_PLAYER_SELECTION:
                        uiData.UI.DisableAllButtons();
                        uiData.UI.UpdateHandsRemainingText($"{state.game.handsRemaining}");
                        uiData.UI.UpdateActionsRemainingText($"{state.game.actionsRemaining}");
                        uiData.UI.UpdatePointsGoalText($"Goal: {state.game.pointsGoal}");
                        uiData.UI.UpdatePlayerPointsText($"{state.game.currentPoints}");
                        uiData.UI.UpdateMiddleText(IsStartSelectionComplete()
                            ? "Confirm your selection"
                            : "Select 2 cards to reveal");
                        uiData.UI.EnableConfirmButton(IsStartSelectionComplete());
                        break;
                    case HandStartState.PLAYER_SELECTION_DONE:
                    case HandStartState.WAITING_TO_HIDE_PLAYER_SELECTION:
                        uiData.UI.DisableAllButtons();
                        break;
                }
                break;
            case GameState.PLAY:
                switch (state.game.turnState) {
                    case TurnStates.BEGIN:
                        uiData.UI.UpdatePlayerPointsText($"{state.game.currentPoints}");
                        uiData.UI.UpdateMiddleText("Select an action");
                        uiData.UI.EnableDrawButton(true);
                        uiData.UI.EnablePassButton(true);
                        //uiData.UI.EnablePlayTarotButton(true);
                        uiData.UI.EnablePlayTarotButton(
                            state.zones[(int)CardZone.TAROT].count > 0);
                        break;
                    case TurnStates.PLAY_TAROT:
                        uiData.UI.DisableAllButtons();
                        uiData.UI.UpdateActionsRemainingText($"{state.game.actionsRemaining}");
                        uiData.UI.UpdateMiddleText("Select a Tarot card to play");
                        break;
                    case TurnStates.MAGICIAN_DECLARE:
                        uiData.UI.DisableAllButtons();
                        uiData.UI.EnableSuitButtons(true);
                        uiData.UI.UpdateActionsRemainingText($"{state.game.actionsRemaining}");
                        uiData.UI.UpdateMiddleText("Declare a suit");
                        break;
                    case TurnStates.HANGED_MAN_SELECT:
                        uiData.UI.DisableAllButtons();
                        uiData.UI.UpdateActionsRemainingText($"{state.game.actionsRemaining}");
                        uiData.UI.UpdateMiddleText("Choose a card to discard");
                        break;
                    case TurnStates.HAND_REVEAL_SELECT:
                        uiData.UI.DisableAllButtons();
                        uiData.UI.UpdateActionsRemainingText($"{state.game.actionsRemaining}");
                        uiData.UI.UpdateMiddleText(IsHandRevealSelectionComplete()
                            ? "Confirm your selection"
                            : $"Choose {GetHandRevealTarget()} cards to reveal");
                        uiData.UI.EnableConfirmButton(IsHandRevealSelectionComplete());
                        break;
                    case TurnStates.TAROT_EFFECT:
                        // The running routine owns the middle text.
                        uiData.UI.DisableAllButtons();
                        break;
                    case TurnStates.DRAW:
                        uiData.UI.DisableAllButtons();
                        uiData.UI.UpdateActionsRemainingText($"{state.game.actionsRemaining}");
                        uiData.UI.UpdateMiddleText("Discard or Replace");
                        uiData.UI.EnableDiscardButton(true);
                        uiData.UI.EnableReplaceButton(true);
                        break;
                    case TurnStates.REPLACE:
                        uiData.UI.DisableAllButtons();
                        uiData.UI.UpdateActionsRemainingText($"{state.game.actionsRemaining}");
                        uiData.UI.UpdateMiddleText("Replace a card");
                        break;
                    case TurnStates.DISCARD:
                        uiData.UI.DisableAllButtons();
                        break;
                    case TurnStates.CALCULATE_HAND:
                        uiData.UI.DisableAllButtons();
                        uiData.UI.UpdateHandsRemainingText($"{state.game.handsRemaining}");
                        CalculateHandScore(out string resultText, showPopups: true);
                        SetAllCardsInZoneFaceDown(CardZone.PLAYER, false);
                        uiData.UI.UpdateMiddleText(resultText);
                        break;
                    case TurnStates.END:
                        uiData.UI.DisableAllButtons();
                        break;
                        
                }
                break;
            //Resturcture for rewards
            case GameState.END:
                 uiData.UI.UpdateHandsRemainingText($"{state.game.handsRemaining}");
                 uiData.UI.UpdatePlayerPointsText($"{state.game.currentPoints}");
                //    uiData.UI.UpdateMiddleText(state.game.currentPoints >= state.game.pointsGoal
                //       ? $"You Win! Final Score: {state.game.currentPoints}"
                //      : $"Game Over! Final Score: {state.game.currentPoints}");
                //  uiData.UI.EnableMainMenuButton(true);
                // uiData.UI.EnableExitButton(true);
                //    break;
        
                bool playerWon = state.game.currentPoints >= state.game.pointsGoal;
                bool continueRun = playerWon && RunData.IsActive && !RunData.IsLastTable;
                bool runComplete = playerWon && RunData.IsActive && RunData.IsLastTable;
                string tableLine = RunData.IsActive
                    ? RunData.GetTable(RunData.CurrentTable).name
                    : $"Difficulty: {TransitionData.currentDifficulty}";

                if (playerWon)
                {
                    uiData.UI.UpdateMiddleText(
                        $"{(runComplete ? "RUN COMPLETE!" : "YOU WIN!")}\n" +
                        $"Final Score: {state.game.currentPoints}\n" +
                        $"{tableLine}\n" +
                        $"+{chipsEarned} Chips Earned!{chipBreakdownText}"
                    );
                }
                else
                {
                    uiData.UI.UpdateMiddleText(
                        $"GAME OVER!\n" +
                        $"Final Score: {state.game.currentPoints}\n" +
                        $"Chips Earned: 0"
                    );
                }

                uiData.UI.EnableContinueButton(continueRun);
                uiData.UI.EnableMainMenuButton(!continueRun);
                uiData.UI.EnableExitButton(!continueRun && !runComplete);

                break;
        }
    }
    
    private void SetAllCardsInZoneFaceDown(CardZone zone, bool facedown) {
        CardZoneData zoneData = state.zones[(int)zone];
        int[] cardIds = new int[zoneData.count];

        for (int i = 0; i < zoneData.count; i++) {
            cardIds[i] = zoneData.cardIds[i];
        }

        StartCoroutine(PlayFlipBatch(cardIds, facedown));
    }
    
    private void SetCardFaceDown(int cardId, bool facedown) {
        if (!IsValidCardId(cardId)) return;
        
        StartCoroutine(PlayFlipBatch(new[] { cardId }, facedown));
    }
    
    private void ReplaceCardFromDraw(int drawCardId, int replaceCardId) {
        CardZoneData zoneData = state.zones[(int)CardZone.PLAYER];
        AbstractCardVisual drawVisual = IsValidCardId(drawCardId)
            ? cardVisuals[drawCardId]
            : null;
        AbstractCardVisual replacedVisual = IsValidCardId(replaceCardId)
            ? cardVisuals[replaceCardId]
            : null;
        Vector3 drawStart = drawVisual != null ? drawVisual.transform.position : Vector3.zero;
        Vector3 replacedStart = replacedVisual != null
            ? replacedVisual.transform.position
            : Vector3.zero;

        for (int i = 0; i < zoneData.count; i++) {
            if (zoneData.cardIds[i] == replaceCardId) {
                zoneData.cardIds[i] = drawCardId;
                RemoveCardFromZone(drawCardId, CardZone.PLAYER_DRAW);
                AddCardToZone(replaceCardId, CardZone.DISCARD);       
                state.cards[drawCardId].zone = CardZone.PLAYER;
                state.cards[replaceCardId].zone = CardZone.DISCARD;
                if (state.cards[replaceCardId].facedown)
                    SetCardFaceDown(replaceCardId, false);
                MarkZoneDirty(CardZone.PLAYER_DRAW);
                MarkZoneDirty(CardZone.PLAYER);
                MarkZoneDirty(CardZone.DISCARD);
                UpdateDirtyZones();

                List<CardMoveAnimation> moves = new List<CardMoveAnimation> {
                    new CardMoveAnimation {
                        visual = drawVisual,
                        startPosition = drawStart,
                        targetPosition = drawVisual != null
                            ? drawVisual.transform.position
                            : Vector3.zero
                    },
                    new CardMoveAnimation {
                        visual = replacedVisual,
                        startPosition = replacedStart,
                        targetPosition = replacedVisual != null
                            ? replacedVisual.transform.position
                            : Vector3.zero
                    }
                };
                StartCoroutine(AnimateCardMoves(moves));
                break;
            }
        }

    }
    
    private bool IsTarotCardSelected(int cardId) {
        if (!IsValidCardId(cardId)) return false;
        return state.cards[cardId].kind == CardKind.Tarot;
    }
    
    private void RemoveTarotCard(int cardId) {
        if (!IsValidCardId(cardId)) return;
        if (state.cards[cardId].kind != CardKind.Tarot) return;

        TarotCardType cardType = state.cards[cardId].tarotType;

        if (ItemsManager.Instance != null)
        {
            ItemsManager.Instance.RemoveCard(cardType);
        }
        RemoveCardFromZone(cardId, CardZone.TAROT);
        state.cards[cardId] = default;
        Destroy(cardVisuals[cardId].gameObject);
        cardVisuals[cardId] = null;
        ResetCardInteraction(cardId);
        if (hoveredCardId == cardId)
            hoveredCardId = INVALID_CARD_ID;
        if (glowCardId == cardId)
            glowCardId = INVALID_CARD_ID;
        HideToolTip();
    }
    
    private void DiscardAllCardsInZone(CardZone zone) {
        CardZoneData zoneData = state.zones[(int)zone];
        Debug.Log($"Discarding all cards in zone {zone} ({zoneData.count} cards)");

        int[] cardIds = new int[zoneData.count];
        for (int i = 0; i < zoneData.count; i++) {
            cardIds[i] = zoneData.cardIds[i];
        }
        
        MoveCardsWithAnimation(cardIds, CardZone.DISCARD);
    }

    // Update is called once per frame
    void Update()
    {
        if (!started) return;
        
        switch (state.game.state) {
            // Player selects 2 cards and reveals them.
            case GameState.START:
                switch (state.handStart.state) {
                    case HandStartState.WAITING_FOR_PLAYER_SELECTION:
                        break;
                    case HandStartState.PLAYER_SELECTION_DONE:
                        state.handStart.state = HandStartState.WAITING_TO_HIDE_PLAYER_SELECTION;
                        StartCoroutine(PlaySelectionReveal());
                        break;
                    
                    case HandStartState.WAITING_TO_HIDE_PLAYER_SELECTION:
                        break;
                }
                break;
            case GameState.PLAY:
                switch (state.game.turnState) {
                    case TurnStates.REVEAL:
                        break;
                    case TurnStates.BEGIN:
                        break;
                    case TurnStates.DRAW:
                        break;
                    case TurnStates.PLAY_TAROT:
                        if (state.game.cardsSelected.Count > 0) {
                            int cardId = state.game.cardsSelected[0];
                            if (IsTarotCardSelected(cardId)) {
                                TarotCardType tarotType = state.cards[cardId].tarotType;
                                RemoveTarotCard(cardId);
                                state.game.cardsSelected.Clear();
                                switch (tarotType) {
                                    case TarotCardType.WheelOfFortune:
                                        state.game.turnState = TurnStates.TAROT_EFFECT;
                                        StartCoroutine(PlayWheelOfFortuneRoutine());
                                        break;
                                    case TarotCardType.TheMagician:
                                        state.game.turnState = TurnStates.MAGICIAN_DECLARE;
                                        uiData.dirty = true;
                                        break;
                                    case TarotCardType.TheHangedMan:
                                        state.game.turnState = TurnStates.TAROT_EFFECT;
                                        StartCoroutine(PlayHangedManLookRoutine());
                                        break;
                                    case TarotCardType.TheHighPriestess:
                                    case TarotCardType.TheStar:
                                        handRevealCount = tarotType == TarotCardType.TheStar
                                            ? STAR_CARDS
                                            : HIGH_PRIESTESS_CARDS;
                                        state.game.turnState = CountFaceDownCardsInZone(CardZone.PLAYER) > 0
                                            ? TurnStates.HAND_REVEAL_SELECT
                                            : TurnStates.END;
                                        uiData.dirty = true;
                                        break;
                                    default:
                                        tarotType.PlayCardEffect(ref state);
                                        state.game.turnState = TurnStates.END;
                                        break;
                                }
                            }
                        }
                        break;
                    // Handled by the Wheel/Magician coroutines, which move on to END themselves.
                    case TurnStates.TAROT_EFFECT:
                    case TurnStates.MAGICIAN_DECLARE:
                    case TurnStates.HAND_REVEAL_SELECT:
                        break;
                    case TurnStates.HANGED_MAN_SELECT:
                        if (state.game.cardsSelected.Count > 0) {
                            int discardId = state.game.cardsSelected[0];
                            state.game.cardsSelected.Clear();
                            state.game.turnState = TurnStates.TAROT_EFFECT;
                            StartCoroutine(PlayHangedManReplaceRoutine(discardId));
                        }
                        break;
                    case TurnStates.REPLACE:
                        if (state.game.cardsSelected.Count > 0) {
                            int drawCardId = GetFirstCardInZone(CardZone.PLAYER_DRAW);
                            int removeCardId = state.game.cardsSelected[0];
                            ReplaceCardFromDraw(drawCardId, removeCardId);
                            SetCardFaceDown(drawCardId, true);
                            state.game.cardsSelected.Clear();
                            state.game.turnState = TurnStates.END;
                            uiData.dirty = true;
                        }
                        break;
                    case TurnStates.DISCARD: {
                        int cardId = GetFirstCardInZone(CardZone.PLAYER_DRAW);
                        MoveCardsWithAnimation(new[] { cardId }, CardZone.DISCARD);
                        state.game.turnState = TurnStates.END;
                    }
                        break;
                    case TurnStates.END:
                        uiData.dirty = true;
                        if (state.game.actionsRemaining < 1 || state.game.hasPassed) {
                            scorePopupsShown = false;
                            state.game.turnState = TurnStates.CALCULATE_HAND;
                            state.game.waitUntil = Time.time + 2f;
                            state.game.hasPassed = false;
                            break;
                        }
                        
                        state.game.turnState = TurnStates.BEGIN;
                        break;
                    case TurnStates.CALCULATE_HAND:
                        if (Time.time >= state.game.waitUntil) {
                            state.game.handsRemaining--;
                            state.game.currentPoints += CalculateHandScore(out _);
                            uiData.dirty = true;
                            if (state.game.currentPoints >= state.game.pointsGoal) {
                                // calls the chip reward function
                                ChipAward();

                                state.game.state = GameState.END;
                            }
                            else {
                                if (state.game.handsRemaining > 0) {
                                    DiscardAllCardsInZone(CardZone.PLAYER);
                                    DrawCards(CardZone.PLAYER, 5);
                                    state.game.state = GameState.START;
                                    state.game.actionsRemaining = GetStartingActions();
                                    InitHandStartData(ref state.handStart);
                                    uiData.dirty = true;
                                }
                                else {
                                    state.game.state = GameState.END;
                                }
                            }
                        }
                        break;
                }
                break;
            case GameState.END:
                break;
        }
        
        UpdateDirtyZones();
        UpdateCardVisuals();
        UpdateUI();
        UpdateCardInteractions();
        UpdateHoverGlow();
    }

}

public struct UIData {
    public bool dirty;
    public GameUI UI;
}

public struct GameData {
    public GameState state;
    public TurnStates turnState;
    public float waitUntil;
    public int handsRemaining, actionsRemaining;
    public int currentPoints, pointsGoal;
    public bool hasPassed;
    public List<int> cardsSelected;
}

// public enum PlayerNames {
//     PLAYER,
//     ENEMY
// }

public enum TurnStates {
    BEGIN,
    REVEAL,
    CHOOSE_ACTION,
    DRAW,
    REPLACE,
    DISCARD,
    END,
    CALCULATE_HAND,
    PLAY_TAROT,
    TAROT_EFFECT,
    MAGICIAN_DECLARE,
    HANGED_MAN_SELECT,
    HAND_REVEAL_SELECT
}

public struct CardData {
    public int id;
    public CardKind kind;
    public int value;
    public CardSuit suit;
    public TarotCardType tarotType;
    public CardZone zone;
    public bool facedown;
    public bool visualDirty;

    public readonly override string ToString() {
        //if (facedown) return "Facedown";
        return $"{suit}: {value}";
    }
}

public struct CardZoneData {
    public CardZone zone;
    public int[] cardIds;
    public int count;
    public bool dirty;
}

public struct CardMoveAnimation {
    public AbstractCardVisual visual;
    public Vector3 startPosition;
    public Vector3 targetPosition;
}

[Serializable]
public struct ZoneView {
    public CardZone zone;
    public Transform anchor;
    public CardLayout layout;
}

public enum CardSuit {
    Hearts,
    Diamonds,
    Clubs,
    Spades,
}

public enum CardZone {
    PLAYER,
    DECK,
    PLAYER_DRAW,
    DISCARD,
    TAROT,
    COUNT
}

public struct HandStartData {
    public HandStartState state;
    
    public int playerSelectedCount;
    public int[] playerSelectedCards;
}

public enum HandStartState {
    WAITING_FOR_PLAYER_SELECTION,
    PLAYER_SELECTION_DONE,
    WAITING_TO_HIDE_PLAYER_SELECTION,
    READY_TO_START
}


public enum GameState {
    START,
    PLAY,
    END
}