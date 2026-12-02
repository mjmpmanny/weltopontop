using UnityEngine;

public class PlaceableObject : MonoBehaviour
{
    private float GridSize => GlobalParameters.GridSize;
    private Vector3 offset => GlobalParameters.GridOffset;

    public Material incorrectMat;
    public bool followGrid = true;

    [Header("Placement Validation")]
    [SerializeField] private BoxCollider placementBounds;

    [Tooltip("Small tolerance so touching surfaces are allowed.")]
    [Min(0f)]
    [SerializeField] private float overlapTolerance = 0.01f;

    // Retained for existing prefabs that remove a temporary root collider.
    public bool DeleteBoxColliderOnPlace;

    public bool IsPlaced { get; private set; }
    public bool IsBeingPlaced => placementStarted && !IsPlaced;

    private bool placementStarted;
    private float ybound;

    private Renderer[] visualRenderers;
    private Material[][] originalMaterials;
    private bool showingInvalid;

    private void CacheMaterials()
    {
        if (visualRenderers != null)
            return;

        visualRenderers = GetComponentsInChildren<Renderer>(true);
        originalMaterials = new Material[visualRenderers.Length][];

        for (int i = 0; i < visualRenderers.Length; i++)
            originalMaterials[i] = visualRenderers[i].sharedMaterials;
    }

    public void BeginPlacement()
    {
        if (placementStarted)
            return;

        placementStarted = true;
        CacheMaterials();

        foreach (Transform child in GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = 3;

        if (placementBounds == null)
        {
            Debug.LogError(
                $"{name}: Assign Placement Bounds on PlaceableObject.",
                this);

            SetInvalidVisual(true);
            return;
        }

        placementBounds.isTrigger = true;
        placementBounds.enabled = true;

        UpdateBottomOffset();
        RefreshValidation();
    }

    private void UpdateBottomOffset()
    {
        Transform boundsTransform = placementBounds.transform;
        Vector3 halfSize = placementBounds.size * 0.5f;

        Vector3 worldCenter =
            boundsTransform.TransformPoint(placementBounds.center);

        float verticalHalfExtent =
            Mathf.Abs(boundsTransform.TransformVector(
                Vector3.right * halfSize.x).y) +
            Mathf.Abs(boundsTransform.TransformVector(
                Vector3.up * halfSize.y).y) +
            Mathf.Abs(boundsTransform.TransformVector(
                Vector3.forward * halfSize.z).y);

        ybound = worldCenter.y - transform.position.y
            - verticalHalfExtent;
    }

    private bool HasOverlap()
    {
        if (placementBounds == null)
            return true;

        // Include objects moved or placed earlier this frame.
        Physics.SyncTransforms();

        Transform boundsTransform = placementBounds.transform;
        Vector3 scale = boundsTransform.lossyScale;

        Vector3 halfExtents = Vector3.Scale(
            placementBounds.size * 0.5f,
            new Vector3(
                Mathf.Abs(scale.x),
                Mathf.Abs(scale.y),
                Mathf.Abs(scale.z)));

        // Never shrink thin bounds to zero or negative dimensions.
        for (int axis = 0; axis < 3; axis++)
        {
            float inset = Mathf.Min(
                overlapTolerance,
                halfExtents[axis] * 0.1f);

            halfExtents[axis] =
                Mathf.Max(0.0001f, halfExtents[axis] - inset);
        }

        Vector3 center =
            boundsTransform.TransformPoint(placementBounds.center);

        // Default geometry plus reserved placement volumes.
        int blockingLayers = (1 << 0) | (1 << 2);

        Collider[] overlaps = Physics.OverlapBox(
            center,
            halfExtents,
            boundsTransform.rotation,
            blockingLayers,
            QueryTriggerInteraction.Collide);

        foreach (Collider other in overlaps)
        {
            if (other.transform.IsChildOf(transform))
                continue;

            PlaceableObject otherPlaceable =
                other.GetComponentInParent<PlaceableObject>();

            // A placed object's reserved bounds block placement,
            // even when its gameplay effect is only a trigger.
            if (otherPlaceable != null &&
                otherPlaceable.IsPlaced &&
                other == otherPlaceable.placementBounds)
            {
                return true;
            }

            // Ignore gameplay triggers such as hill and effect zones.
            if (other.isTrigger)
                continue;

            // Ignore other players' unplaced previews.
            if (otherPlaceable != null &&
                otherPlaceable.IsBeingPlaced)
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private void SetInvalidVisual(bool invalid)
    {
        CacheMaterials();

        if (showingInvalid == invalid)
            return;

        showingInvalid = invalid;

        for (int i = 0; i < visualRenderers.Length; i++)
        {
            Renderer visual = visualRenderers[i];

            if (visual == null)
                continue;

            if (!invalid)
            {
                visual.sharedMaterials = originalMaterials[i];
                continue;
            }

            if (incorrectMat == null)
                continue;

            Material[] materials =
                new Material[originalMaterials[i].Length];

            for (int slot = 0; slot < materials.Length; slot++)
                materials[slot] = incorrectMat;

            visual.sharedMaterials = materials;
        }
    }

    private void RefreshValidation()
    {
        if (IsBeingPlaced)
            SetInvalidVisual(HasOverlap());
    }

    private void LateUpdate()
    {
        RefreshValidation();
    }

    public bool Place()
    {
        if (!IsBeingPlaced)
            return false;

        bool invalid = HasOverlap();
        SetInvalidVisual(invalid);

        if (invalid)
        {
            Audio audio = FindFirstObjectByType<Audio>();
            audio.PlayBuildSoundEffect(Audio.PlaceableSoundEffect.Invalid);
            return false;
        }

        SetInvalidVisual(false);

        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            Collider[] colliders = child.GetComponents<Collider>();
            bool onlyTriggers = colliders.Length > 0;

            foreach (Collider col in colliders)
            {
                if (!col.isTrigger)
                    onlyTriggers = false;
            }

            child.gameObject.layer =
                onlyTriggers && child.gameObject != gameObject ? 1 : 0;
        }

        // Keep a non-solid volume that future placement checks detect.
        placementBounds.gameObject.layer = 2;
        placementBounds.isTrigger = true;
        placementBounds.enabled = true;

        IsPlaced = true;

        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null)
            Destroy(body);

        if (DeleteBoxColliderOnPlace)
        {
            BoxCollider temporaryRootCollider =
                GetComponent<BoxCollider>();

            if (temporaryRootCollider != null &&
                temporaryRootCollider != placementBounds)
            {
                Destroy(temporaryRootCollider);
            }
        }

        Physics.SyncTransforms();
        return true;
    }

    public void EndOfRoundPlace()
    {
        if (!Place())
            Destroy(gameObject);
    }

    public void MoveTo(Vector3 pos)
    {
        if (followGrid)
        {
            transform.position = new Vector3(
                GridSize * Mathf.Round(pos.x / GridSize),
                GridSize * Mathf.Round(pos.y / GridSize)
                    - ybound - GridSize,
                GridSize * Mathf.Round(pos.z / GridSize)) + offset;
        }
        else
        {
            transform.position = pos;
        }

        RefreshValidation();
    }

    public void Rotate()
    {
        transform.Rotate(0f, 90f, 0f);

        if (placementBounds != null)
            UpdateBottomOffset();

        RefreshValidation();
    }
}