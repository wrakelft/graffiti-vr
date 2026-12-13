using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
public sealed class SprayCan : MonoBehaviour
{
    [SerializeField] Transform nozzle;
    [SerializeField] Transform aim;
    [SerializeField] Color paintColor = new(0.98f, 0.27f, 0.10f);
    [SerializeField, Min(0.1f)] float sprayRange = 1.6f;
    [SerializeField, Min(0f)] float returnDelay = 0.35f;

    readonly RaycastHit[] hits = new RaycastHit[16];
    XRGrabInteractable grab;
    Rigidbody body;
    Vector3 homePosition;
    Quaternion homeRotation;
    PaintSurface lastSurface;
    Vector2 lastUv;
    bool spraying;
    InputAction freeHandPinch;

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
        StopHandInput();
        spraying = false;
        lastSurface = null;
    }

    void PickUp(SelectEnterEventArgs args)
    {
        CancelInvoke(nameof(ReturnHome));
        for (Transform current = args.interactorObject.transform; current != null; current = current.parent)
        {
            if (current.name is not ("Left Hand" or "Right Hand"))
                continue;
            string freeHand = current.name == "Left Hand" ? "RightHand" : "LeftHand";
            freeHandPinch = new InputAction(binding: "<MetaAimHand>{" + freeHand + "}/indexPressed");
            freeHandPinch.Enable();
            break;
        }
    }

    void Release(SelectExitEventArgs _)
    {
        StopSpray(null);
        StopHandInput();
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
        bool previewSpray = Application.isEditor
            && Keyboard.current != null
            && Keyboard.current.fKey.isPressed;

        if (!grab.isSelected || (!previewSpray && !spraying
            && (freeHandPinch == null || !freeHandPinch.IsPressed())))
        {
            lastSurface = null;
            return;
        }

        var direction = (aim.position - nozzle.position).normalized;

        if (Camera.main is Camera previewCamera)
        {
            Ray viewRay = previewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            float viewRange = sprayRange + Vector3.Distance(viewRay.origin, nozzle.position);

            if (Physics.Raycast(viewRay, out RaycastHit target, viewRange,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                direction = (target.point - nozzle.position).normalized;
            }
        }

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
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        body.position = homePosition;
        body.rotation = homeRotation;
        body.Sleep();
    }

    void StopHandInput()
    {
        freeHandPinch?.Dispose();
        freeHandPinch = null;
    }
}
