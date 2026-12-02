using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using UnityEngine.ProBuilder;

public class ObjectSelectionCursors : MonoBehaviour
{
    [SerializeField] private Image cursorTemplate;
    [SerializeField] private float cursorSpeed = 450f;
    
    [SerializeField] private TMP_Text selectionTitle;
    
    [SerializeField] private ObjectDefinition[] slotDefinitions;
    
    [Header("Object Descriptions")]
    [SerializeField] private ObjectDescriptionCard descriptionCardTemplate;

    private readonly Dictionary<int, ObjectDescriptionCard>
        descriptionCards = new();
    
    private readonly Dictionary<int, RectTransform> hoverFrames = new();
    
    [Header("Object Offers")]
    [Tooltip("The maximum offer count is the joined-player count plus this number.")]
    [SerializeField, Min(0)] private int extraOfferLimit = 2;

    [Tooltip("Maximum copies of the same definition in one selection round.")]
    [SerializeField, Min(1)] private int maximumCopiesPerObject = 2;
    
    private ObjectDefinition[] offeredDefinitions = System.Array.Empty<ObjectDefinition>();

    [SerializeField] private Transform previewStage;

    private RectTransform[] previewClaimAreas = System.Array.Empty<RectTransform>();
    private Transform[] previewAnchors = System.Array.Empty<Transform>();
    
    private readonly List<Mesh> generatedPreviewMeshes = new();
    
    [SerializeField] private float previewFitSize = 1.25f;
    
    [Header("Preview Glow")]
    [SerializeField] private Sprite previewGlowSprite;

    [SerializeField, Range(0f, 1f)]
    private float previewGlowOpacity = 0.18f;

    [SerializeField, Range(0.1f, 1.5f)]
    private float previewGlowSize = 0.85f;
    
    [SerializeField] private Camera previewCamera;
    [SerializeField] private RectTransform previewImageRect;

    private readonly Dictionary<int, int> claimedSlotByPlayer = new();
    
    public bool AllPlayersHaveClaimed => cursors.Count > 0 && claimedSlotByPlayer.Count == cursors.Count;

    private readonly List<(PlayerInput player, InputAction move, Mouse mouse, Gamepad gamepad, Image cursor)> cursors = new();

    private static readonly Color[] CursorColors =
    {
        Color.cyan, Color.yellow, Color.magenta, Color.green
    };
    
    private void GenerateOffers()
    {
        var eligible = new List<ObjectDefinition>();

        foreach (ObjectDefinition definition in slotDefinitions)
        {
            if (definition == null ||
                definition.Prefab == null ||
                definition.PreviewPrefab == null ||
                definition.SelectionWeight <= 0f ||
                float.IsNaN(definition.SelectionWeight) ||
                float.IsInfinity(definition.SelectionWeight) ||
                eligible.Contains(definition))
                continue;

            eligible.Add(definition);
        }

        if (eligible.Count == 0)
        {
            offeredDefinitions = System.Array.Empty<ObjectDefinition>();
            Debug.LogError(
                "Object Selection needs at least one eligible definition.", this);
            return;
        }

        int playerCount = Mathf.Max(1, PlayerInput.all.Count);
        int copyLimit = Mathf.Max(1, maximumCopiesPerObject);
        int capacity = eligible.Count * copyLimit;

        int minimumCount = Mathf.Min(playerCount, capacity);
        int maximumCount = Mathf.Min(
            playerCount + Mathf.Max(0, extraOfferLimit), capacity);

        int offerCount = Random.Range(minimumCount, maximumCount + 1);

        var candidates = new List<ObjectDefinition>(eligible);
        var copyCounts = new Dictionary<ObjectDefinition, int>();
        var offers = new List<ObjectDefinition>();

        while (offers.Count < offerCount)
        {
            ObjectDefinition chosen = PickWeightedDefinition(candidates);
            offers.Add(chosen);

            copyCounts.TryGetValue(chosen, out int copies);
            copies++;
            copyCounts[chosen] = copies;

            if (copies >= copyLimit)
                candidates.Remove(chosen);
        }

        if (capacity < playerCount)
        {
            Debug.LogWarning(
                $"Object Selection can offer only {capacity} slots for " +
                $"{playerCount} players. Enable more definitions or raise " +
                "Maximum Copies Per Object.", this);
        }

        offeredDefinitions = offers.ToArray();
    }

    private ObjectDefinition PickWeightedDefinition(List<ObjectDefinition> candidates)
    {
        double totalWeight = 0d;

        foreach (ObjectDefinition definition in candidates)
            totalWeight += definition.SelectionWeight;

        double roll = Random.value * totalWeight;

        foreach (ObjectDefinition definition in candidates)
        {
            roll -= definition.SelectionWeight;

            if (roll < 0d)
                return definition;
        }

        return candidates[candidates.Count - 1];
    }

    private void OnEnable()
    {
        if (descriptionCardTemplate != null)
            descriptionCardTemplate.gameObject.SetActive(false);

        Canvas.ForceUpdateCanvases();
        
        claimedSlotByPlayer.Clear();
        selectionTitle.text = "Object Selection";
        GenerateOffers();
        CreatePreviewSlots();
        RefreshPreviews();
        
        foreach (PlayerInput player in PlayerInput.all)
        {
            int slot = cursors.Count;
            Image cursor = Instantiate(cursorTemplate, transform);
            cursor.name = $"Player {player.playerIndex + 1} Selection Cursor";
            cursor.color = CursorColors[player.playerIndex % CursorColors.Length];
            TMP_Text cursorLabel = cursor.GetComponentInChildren<TMP_Text>(true);
            cursorLabel.text = $"P{player.playerIndex + 1}";
            Rect panel = ((RectTransform)transform).rect;
            Vector2 cursorHalfSize = cursor.rectTransform.rect.size * 0.5f;
            const float cornerMargin = 40f;

            float left = panel.xMin + cursorHalfSize.x + cornerMargin;
            float right = panel.xMax - cursorHalfSize.x - cornerMargin;
            float top = panel.yMax - cursorHalfSize.y - cornerMargin;
            float bottom = panel.yMin + cursorHalfSize.y + cornerMargin;

            cursor.rectTransform.anchoredPosition = player.playerIndex switch
            {
                0 => new Vector2(left, top),
                1 => new Vector2(right, top),
                2 => new Vector2(left, bottom),
                _ => new Vector2(right, bottom)
            };
            
            cursor.gameObject.SetActive(true);

            Mouse pairedMouse = null;
            Gamepad pairedGamepad = null;

            foreach (InputDevice device in player.devices)
            {
                if (device is Mouse mouse)
                    pairedMouse = mouse;

                if (device is Gamepad gamepad)
                    pairedGamepad = gamepad;
            }
            
            cursors.Add((
                player,
                player.actions["Move"],
                pairedMouse,
                pairedGamepad,
                cursor));
        }
        
        CreateDescriptionCards();
        CreateHoverFrames();
    }
    
    private void RefreshPreviews()
    {
        for (int slotIndex = 0; slotIndex < offeredDefinitions.Length; slotIndex++)
        {
            GameObject prefab = offeredDefinitions[slotIndex].PreviewPrefab;
            Transform anchor = previewAnchors[slotIndex];

            GameObject frame = new GameObject("Generated Preview");
            frame.transform.SetParent(anchor, false);

            Transform model = CopyPreviewVisuals(prefab.transform, frame.transform);
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;

            MeshRenderer[] renderers = frame.GetComponentsInChildren<MeshRenderer>();
            if (renderers.Length == 0)
                continue;

            Bounds bounds = renderers[0].bounds;
            foreach (MeshRenderer renderer in renderers)
                bounds.Encapsulate(renderer.bounds);

            float diameter = bounds.size.magnitude;
            if (diameter <= 0f)
                continue;

            model.position += frame.transform.position - bounds.center;

            float slotFraction = previewClaimAreas[slotIndex].rect.height /
                                 previewImageRect.rect.height;

            float cameraHeight = Vector3.Distance(
                previewCamera.ViewportToWorldPoint(new Vector3(0.5f, 0f, 4f)),
                previewCamera.ViewportToWorldPoint(new Vector3(0.5f, 1f, 4f)));

            float targetSize = cameraHeight * slotFraction * 0.8f;
            frame.transform.localScale = Vector3.one * (targetSize / diameter);
            CreatePreviewGlow(slotIndex);
        }
    }
    
    private Transform CopyPreviewVisuals(Transform source, Transform parent)
    {
        Transform copy = new GameObject(source.name).transform;
        copy.SetParent(parent, false);
        copy.localPosition = source.localPosition;
        copy.localRotation = source.localRotation;
        copy.localScale = source.localScale;

        if (source.TryGetComponent(out MeshRenderer sourceRenderer) &&
            sourceRenderer.enabled)
        {
            if (source.TryGetComponent(out MeshFilter sourceMesh) &&
                sourceMesh.sharedMesh != null)
            {
                copy.gameObject.AddComponent<MeshFilter>().sharedMesh = sourceMesh.sharedMesh;
                copy.gameObject.AddComponent<MeshRenderer>().sharedMaterials =
                    sourceRenderer.sharedMaterials;
            }
            else if (source.TryGetComponent(out ProBuilderMesh sourceProBuilder))
            {
                ProBuilderMesh previewMesh = copy.gameObject.AddComponent<ProBuilderMesh>();
                previewMesh.Clear();

                var faces = new List<Face>();
                foreach (Face sourceFace in sourceProBuilder.faces)
                {
                    var previewFace = new Face(sourceFace);
                    previewFace.manualUV = false;
                    faces.Add(previewFace);
                }

                previewMesh.positions = sourceProBuilder.positions;
                previewMesh.faces = faces;
                copy.GetComponent<MeshRenderer>().sharedMaterials = sourceRenderer.sharedMaterials;

                previewMesh.ToMesh();
                previewMesh.Refresh();

                generatedPreviewMeshes.Add(copy.GetComponent<MeshFilter>().sharedMesh);
            }
        }

        foreach (Transform child in source)
        {
            if (child.gameObject.activeSelf)
                CopyPreviewVisuals(child, copy);
        }

        return copy;
    }

    private void Update()
    {
        if (Time.timeScale == 0f)
            return;

        RectTransform panelTransform = (RectTransform)transform;
        Rect panel = panelTransform.rect;

        foreach (var (player, move, mouse, gamepad, cursor) in cursors)
        {
            RectTransform cursorRect = cursor.rectTransform;
            Vector2 position = cursorRect.anchoredPosition;

            if (mouse != null)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    panelTransform, mouse.position.ReadValue(), null, out position);
            }
            else
            {
                position += move.ReadValue<Vector2>() * (cursorSpeed * Time.deltaTime);
            }

            Vector2 limit = (panel.size - cursorRect.rect.size) * 0.5f;
            position.x = Mathf.Clamp(position.x, -limit.x, limit.x);
            position.y = Mathf.Clamp(position.y, -limit.y, limit.y);
            cursorRect.anchoredPosition = position;
            
            bool pressedClaim = (mouse != null && mouse.leftButton.wasPressedThisFrame)
                                || (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);

            if (!pressedClaim || claimedSlotByPlayer.ContainsKey(player.playerIndex))
                continue;

            Vector2 cursorScreenPoint = RectTransformUtility.WorldToScreenPoint(
                null, cursorRect.position);

            for (int slotIndex = 0; slotIndex < previewClaimAreas.Length; slotIndex++)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(
                        previewClaimAreas[slotIndex], cursorScreenPoint, null))
                    continue;

                if (claimedSlotByPlayer.ContainsValue(slotIndex))
                    break;

                claimedSlotByPlayer.Add(player.playerIndex, slotIndex);
                Audio audio = FindFirstObjectByType<Audio>();
                audio.PlayBuildSoundEffect(Audio.PlaceableSoundEffect.Select);
                ShowClaimMarker(slotIndex, player.playerIndex);
                selectionTitle.text =
                    $"Player {player.playerIndex + 1} claimed object {slotIndex + 1}" +
                    $"\n{claimedSlotByPlayer.Count}/{cursors.Count} players ready";
                break;
            }
        }
        
        UpdateDescriptionCards();
        UpdateHoverFrames();
    }
    
    private void ShowClaimMarker(int slotIndex, int playerIndex)
    {
        GameObject marker = new GameObject("Claim Marker", typeof(RectTransform));
        RectTransform markerRect = (RectTransform)marker.transform;
        markerRect.SetParent(previewClaimAreas[slotIndex], false);

        markerRect.anchorMin = new Vector2(0f, 0f);
        markerRect.anchorMax = new Vector2(1f, 0f);
        markerRect.pivot = new Vector2(0.5f, 0f);
        markerRect.anchoredPosition = new Vector2(0f, 28f);
        markerRect.sizeDelta = new Vector2(-56f, 32f);

        TextMeshProUGUI label = marker.AddComponent<TextMeshProUGUI>();
        label.font = selectionTitle.font;
        label.text = $"P{playerIndex + 1} CLAIMED";
        label.fontSize = 22f;
        label.enableAutoSizing = true;
        label.fontSizeMin = 16f;
        label.fontSizeMax = 22f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = CursorColors[playerIndex % CursorColors.Length];
        label.raycastTarget = false;
    }
    
    public void AssignUnclaimedPlayers()
    {
        var availableSlots = new List<int>();

        for (int slotIndex = 0; slotIndex < previewClaimAreas.Length; slotIndex++)
        {
            if (!claimedSlotByPlayer.ContainsValue(slotIndex))
                availableSlots.Add(slotIndex);
        }

        foreach (var (player, _, _, _, _) in cursors)
        {
            if (claimedSlotByPlayer.ContainsKey(player.playerIndex))
                continue;

            if (availableSlots.Count == 0)
                break;

            int randomIndex = Random.Range(0, availableSlots.Count);
            claimedSlotByPlayer.Add(player.playerIndex, availableSlots[randomIndex]);
            availableSlots.RemoveAt(randomIndex);
        }
    }

    public GameObject GetClaimedPrefab(int playerIndex)
    {
        if (!claimedSlotByPlayer.TryGetValue(playerIndex, out int slotIndex) ||
            slotIndex < 0 ||
            slotIndex >= offeredDefinitions.Length ||
            offeredDefinitions[slotIndex] == null)
            return null;

        return offeredDefinitions[slotIndex].Prefab;
    }
    
    private void CreatePreviewSlots()
    {
        int count = offeredDefinitions.Length;
        previewClaimAreas = new RectTransform[count];
        previewAnchors = new Transform[count];

        if (count == 0)
            return;

        Rect image = previewImageRect.rect;
        
        Rect safeArea = Rect.MinMaxRect(
            image.xMin + 120f, image.yMin + 250f,
            image.xMax - 120f, image.yMax - 200f);

        int columns = Mathf.Min(count, 2);
        int rows = Mathf.CeilToInt((float)count / columns);
        float cellWidth = safeArea.width / columns;
        float cellHeight = safeArea.height / rows;
        float hitSize = Mathf.Min(360f, Mathf.Min(cellWidth, cellHeight) - 16f);

        var availableCells = new List<int>();
        for (int i = 0; i < count; i++)
            availableCells.Add(i);

        for (int slotIndex = 0; slotIndex < count; slotIndex++)
        {
            int randomIndex = Random.Range(0, availableCells.Count);
            int cellIndex = availableCells[randomIndex];
            availableCells.RemoveAt(randomIndex);

            int column = cellIndex % columns;
            int row = cellIndex / columns;
            float wiggleX = (cellWidth - hitSize) * 0.5f - 8f;
            float wiggleY = (cellHeight - hitSize) * 0.5f - 8f;

            Vector2 center = new Vector2(
                safeArea.xMin + (column + 0.5f) * cellWidth +
                    Random.Range(-wiggleX, wiggleX),
                safeArea.yMin + (row + 0.5f) * cellHeight +
                    Random.Range(-wiggleY, wiggleY));

            GameObject claimArea = new GameObject(
                $"Claim Area {slotIndex + 1}", typeof(RectTransform));
            RectTransform claimRect = (RectTransform)claimArea.transform;
            claimRect.SetParent(previewImageRect, false);
            claimRect.anchorMin = claimRect.anchorMax = new Vector2(0.5f, 0.5f);
            claimRect.sizeDelta = Vector2.one * hitSize;
            claimRect.anchoredPosition = center;
            previewClaimAreas[slotIndex] = claimRect;

            Transform anchor = new GameObject($"Preview Anchor {slotIndex + 1}").transform;
            anchor.SetParent(previewStage, false);
            anchor.position = previewCamera.ViewportToWorldPoint(new Vector3(
                Mathf.InverseLerp(image.xMin, image.xMax, center.x),
                Mathf.InverseLerp(image.yMin, image.yMax, center.y),
                4f));
            anchor.rotation = previewCamera.transform.rotation *
                Quaternion.Euler(20f, 35f, 0f);
            previewAnchors[slotIndex] = anchor;
        }
    }

    private void OnDisable()
    {
        foreach (RectTransform frame in hoverFrames.Values)
        {
            if (frame != null)
                Destroy(frame.gameObject);
        }

        hoverFrames.Clear();
        
        foreach (ObjectDescriptionCard card in descriptionCards.Values)
        {
            if (card != null)
                Destroy(card.gameObject);
        }

        descriptionCards.Clear();
        
        foreach (var (_, _, _, _, cursor) in cursors)
        {
            if (cursor != null)
                Destroy(cursor.gameObject);
        }

        cursors.Clear();

        foreach (Transform anchor in previewAnchors)
        {
            if (anchor != null)
                Destroy(anchor.gameObject);
        }

        foreach (RectTransform claimArea in previewClaimAreas)
        {
            if (claimArea != null)
                Destroy(claimArea.gameObject);
        }

        foreach (Mesh mesh in generatedPreviewMeshes)
        {
            if (mesh != null)
                Destroy(mesh);
        }

        generatedPreviewMeshes.Clear();
    }
    
    private void CreateDescriptionCards()
{
    if (descriptionCardTemplate == null)
    {
        Debug.LogError("Assign the Description Card Template.", this);
        return;
    }

    int count = cursors.Count;
    if (count == 0)
        return;

    RectTransform panel = (RectTransform)transform;

    const float margin = 24f;
    const float gap = 12f;

    float availableWidth =
        panel.rect.width - margin * 2f - gap * (count - 1);

    float cardWidth = Mathf.Min(420f, availableWidth / count);
    float totalWidth = cardWidth * count + gap * (count - 1);
    float startX = (panel.rect.width - totalWidth) * 0.5f;

    for (int i = 0; i < count; i++)
    {
        PlayerInput player = cursors[i].player;

        ObjectDescriptionCard card =
            Instantiate(descriptionCardTemplate, transform);

        card.name = $"P{player.playerIndex + 1} Description";

        RectTransform rect = (RectTransform)card.transform;
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.sizeDelta = new Vector2(cardWidth, 190f);
        rect.anchoredPosition = new Vector2(
            startX + i * (cardWidth + gap),
            margin);

        card.Configure(
            player.playerIndex,
            CursorColors[player.playerIndex % CursorColors.Length]);

        card.gameObject.SetActive(true);
        descriptionCards.Add(player.playerIndex, card);
    }

    // Keep cursors visible above the cards.
    foreach (var entry in cursors)
        entry.cursor.transform.SetAsLastSibling();
}

    private int GetHoveredSlot(RectTransform cursorRect)
    {
        Vector2 screenPoint =
            RectTransformUtility.WorldToScreenPoint(null, cursorRect.position);

        for (int i = 0; i < previewClaimAreas.Length; i++)
        {
            if (RectTransformUtility.RectangleContainsScreenPoint(
                previewClaimAreas[i], screenPoint, null))
            {
                return i;
            }
        }

        return -1;
    }

    private void UpdateDescriptionCards()
    {
        foreach (var entry in cursors)
        {
            int playerIndex = entry.player.playerIndex;

            if (!descriptionCards.TryGetValue(playerIndex, out var card))
                continue;

            int hoveredSlot = GetHoveredSlot(entry.cursor.rectTransform);

            if (hoveredSlot < 0)
            {
                card.Clear();
                continue;
            }

            string statusText = "Available";

            foreach (var claim in claimedSlotByPlayer)
            {
                if (claim.Value != hoveredSlot)
                    continue;

                statusText = claim.Key == playerIndex
                    ? "Your selection"
                    : $"Claimed by P{claim.Key + 1}";

                break;
            }

            card.Show(offeredDefinitions[hoveredSlot], statusText);
        }
    }
    
    private void CreateHoverFrames()
    {
        foreach (var entry in cursors)
        {
            int playerIndex = entry.player.playerIndex;
            Color color = CursorColors[playerIndex % CursorColors.Length];

            GameObject frameObject = new GameObject(
                $"P{playerIndex + 1} Hover Frame",
                typeof(RectTransform));

            RectTransform frame = (RectTransform)frameObject.transform;
            frame.SetParent(transform, false);

            CreateFrameEdge(
                frame, color,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 3f));

            CreateFrameEdge(
                frame, color,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, 3f));

            CreateFrameEdge(
                frame, color,
                new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(0f, 0.5f), new Vector2(3f, 0f));

            CreateFrameEdge(
                frame, color,
                new Vector2(1f, 0f), new Vector2(1f, 1f),
                new Vector2(1f, 0.5f), new Vector2(3f, 0f));

            frameObject.SetActive(false);
            hoverFrames.Add(playerIndex, frame);
        }
    }

    private void CreateFrameEdge(
        RectTransform parent,
        Color color,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 size)
    {
        GameObject edgeObject = new GameObject(
            "Border",
            typeof(RectTransform),
            typeof(Image));

        RectTransform edge = (RectTransform)edgeObject.transform;
        edge.SetParent(parent, false);
        edge.anchorMin = anchorMin;
        edge.anchorMax = anchorMax;
        edge.pivot = pivot;
        edge.sizeDelta = size;
        edge.anchoredPosition = Vector2.zero;

        Image image = edgeObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private void UpdateHoverFrames()
    {
        foreach (var entry in cursors)
        {
            int playerIndex = entry.player.playerIndex;

            if (!hoverFrames.TryGetValue(playerIndex, out RectTransform frame))
                continue;

            int hoveredSlot = GetHoveredSlot(entry.cursor.rectTransform);

            if (hoveredSlot < 0)
            {
                frame.gameObject.SetActive(false);
                continue;
            }

            RectTransform claimArea = previewClaimAreas[hoveredSlot];

            if (frame.parent != claimArea)
                frame.SetParent(claimArea, false);

            float inset = 4f + (playerIndex % CursorColors.Length) * 5f;

            frame.anchorMin = Vector2.zero;
            frame.anchorMax = Vector2.one;
            frame.offsetMin = new Vector2(inset, inset);
            frame.offsetMax = new Vector2(-inset, -inset);
            frame.gameObject.SetActive(true);
        }
    }
    
    private void CreatePreviewGlow(int slotIndex)
    {
        if (previewGlowSprite == null)
            return;

        Transform anchor = previewAnchors[slotIndex];

        GameObject glowObject = new GameObject("Preview Glow");
        glowObject.transform.SetParent(anchor, false);

        // Position farther from the camera than the preview model.
        Vector3 viewportPosition =
            previewCamera.WorldToViewportPoint(anchor.position);

        viewportPosition.z += 1f;

        glowObject.transform.position =
            previewCamera.ViewportToWorldPoint(viewportPosition);

        glowObject.transform.rotation = previewCamera.transform.rotation;

        SpriteRenderer glow = glowObject.AddComponent<SpriteRenderer>();
        glow.sprite = previewGlowSprite;
        glow.color = new Color(1f, 1f, 1f, previewGlowOpacity);

        float depth = Vector3.Dot(
            glowObject.transform.position - previewCamera.transform.position,
            previewCamera.transform.forward);

        float cameraHeight = Vector3.Distance(
            previewCamera.ViewportToWorldPoint(
                new Vector3(0.5f, 0f, depth)),
            previewCamera.ViewportToWorldPoint(
                new Vector3(0.5f, 1f, depth)));

        float slotFraction =
            previewClaimAreas[slotIndex].rect.height /
            previewImageRect.rect.height;

        float worldSize = cameraHeight * slotFraction * previewGlowSize;

        Vector3 spriteSize = previewGlowSprite.bounds.size;
        float spriteDiameter = Mathf.Max(spriteSize.x, spriteSize.y);

        if (spriteDiameter > 0f)
        {
            glowObject.transform.localScale =
                Vector3.one * (worldSize / spriteDiameter);
        }
    }
}