using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
public sealed class SprayCan : MonoBehaviour
{
    [SerializeField] Transform nozzle;
    [SerializeField] Transform aim;
    [SerializeField] Color paintColor = new(0.98f, 0.27f, 0.10f);
    [SerializeField, Min(0.1f)] float sprayRange = 1.6f;
    [SerializeField, Min(0f)] float returnDelay = 4f;

    readonly RaycastHit[] hits = new RaycastHit[16];
    XRGrabInteractable grab;
    Rigidbody body;
    Vector3 homePosition;
    Quaternion homeRotation;
    PaintSurface lastSurface;
    Vector2 lastUv;
    bool spraying;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        body = GetComponent<Rigidbody>();
        homePosition = body.position;
        homeRotation = body.rotation;
    }

    void OnEnable()
    {
        grab.selectEntered.AddListener(PickUp);
        grab.selectExited.AddListener(Release);
        grab.activated.AddListener(StartSpray);
        grab.deactivated.AddListener(StopSpray);
    }

    void OnDisable()
    {
        grab.selectEntered.RemoveListener(PickUp);
        grab.selectExited.RemoveListener(Release);
        grab.activated.RemoveListener(StartSpray);
        grab.deactivated.RemoveListener(StopSpray);
        CancelInvoke(nameof(ReturnHome));
        spraying = false;
        lastSurface = null;
    }

    void PickUp(SelectEnterEventArgs _) => CancelInvoke(nameof(ReturnHome));

    void Release(SelectExitEventArgs _)
    {
        StopSpray(null);
        Invoke(nameof(ReturnHome), returnDelay);
    }

    void StartSpray(ActivateEventArgs _) => spraying = grab.isSelected;

    void StopSpray(DeactivateEventArgs _)
    {
        spraying = false;
        lastSurface = null;
    }

    void LateUpdate()
    {
        if (!spraying)
            return;

        var direction = (aim.position - nozzle.position).normalized;
        int hitCount = Physics.RaycastNonAlloc(nozzle.position, direction, hits,
            sprayRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        RaycastHit closest = default;
        float distance = float.PositiveInfinity;
        for (int index = 0; index < hitCount; index++)
        {
            var candidate = hits[index];
            if (candidate.collider.attachedRigidbody == body || candidate.distance >= distance)
                continue;
            closest = candidate;
            distance = candidate.distance;
        }

        if (closest.collider == null || !closest.collider.TryGetComponent(out PaintSurface surface))
        {
            lastSurface = null;
            return;
        }

        Vector2 uv = closest.textureCoord;
        float radius = Mathf.Lerp(0.025f, 0.15f, distance / sprayRange);
        bool continuous = lastSurface == surface && (uv - lastUv).sqrMagnitude < 0.0225f;
        surface.Paint(continuous ? lastUv : uv, uv, radius, paintColor, continuous);
        lastSurface = surface;
        lastUv = uv;
    }

    void ReturnHome()
    {
        if (grab.isSelected)
            return;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.position = homePosition;
        body.rotation = homeRotation;
        body.Sleep();
    }
}
