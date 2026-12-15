using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
public sealed class SprayCan : MonoBehaviour
{
    [SerializeField] Transform nozzle;
    [SerializeField] Transform aim;
    [SerializeField] Color paintColor = new(0.98f, 0.27f, 0.10f);
    [SerializeField, Min(0.1f)] float sprayRange = 1.6f;
    [SerializeField, Min(0f)] float returnDelay = 0.35f;

    readonly RaycastHit[] hits = new RaycastHit[16];
    readonly InputAction rightTrigger = new(binding: "<XRController>{RightHand}/trigger");
    SprayReticle reticle;
    XRGrabInteractable grab;
    Rigidbody body;
    Vector3 homePosition;
    Quaternion homeRotation;
    PaintSurface lastSurface;
    Vector2 lastUv;
    bool spraying;
    InputAction freeHandPinch;

    public bool TriggerHeld => rightTrigger.IsPressed();
    public bool Pinching => freeHandPinch != null && freeHandPinch.IsPressed();
    public Color PaintColor => paintColor;
    public bool Thin { get; private set; }
    bool paintingAllowed = true;
    AudioSource hiss;

    public void SetTool(Color color, bool thin)
    {
        paintColor = color;
        Thin = thin;
        lastSurface = null;
    }

    public void AllowPainting(bool allowed)
    {
        paintingAllowed = allowed;
        if (!allowed)
            StopSpray(null);
    }

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        reticle = GetComponent<SprayReticle>();
        body = GetComponent<Rigidbody>();
        hiss = nozzle.gameObject.AddComponent<AudioSource>();
        hiss.playOnAwake = false;
        hiss.loop = true;
        hiss.spatialBlend = 1f;
        hiss.volume = 0.25f;
        hiss.clip = AudioClip.Create("Spray", 44100, 1, 44100, false);
        var noise = new float[44100];
        var random = new System.Random(17);
        float previous = 0;
        for (int i = 0; i < noise.Length; i++)
        {
            float sample = (float)random.NextDouble() - 0.5f;
            noise[i] = sample - previous * 0.8f;
            previous = sample;
        }
        hiss.clip.SetData(noise, 0);
        homePosition = body.position;
        homeRotation = body.rotation;
    }

    void OnEnable()
    {
        rightTrigger.Enable();
        grab.selectEntered.AddListener(PickUp);
        grab.selectExited.AddListener(Release);
        grab.activated.AddListener(StartSpray);
        grab.deactivated.AddListener(StopSpray);
    }

    void OnDisable()
    {
        rightTrigger.Disable();
        if (reticle != null) reticle.Hide();
        grab.selectEntered.RemoveListener(PickUp);
        grab.selectExited.RemoveListener(Release);
        grab.activated.RemoveListener(StartSpray);
        grab.deactivated.RemoveListener(StopSpray);
        CancelInvoke(nameof(ReturnHome));
        StopHandInput();
        StopSpray(null);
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
        if (reticle != null) reticle.Hide();
        StopSpray(null);
        StopHandInput();
        Invoke(nameof(ReturnHome), returnDelay);
    }

    void StartSpray(ActivateEventArgs _) => spraying = paintingAllowed && grab.isSelected;

    void StopSpray(DeactivateEventArgs _)
    {
        if (hiss != null && hiss.isPlaying) hiss.Stop();
        spraying = false;
        lastSurface = null;
    }

    void LateUpdate()
    {
        if (!paintingAllowed || !grab.isSelected) return;

        bool previewSpray = Application.isEditor && Keyboard.current != null && Keyboard.current.fKey.isPressed;
        bool controllerSpray = grab.firstInteractorSelecting?.handedness == InteractorHandedness.Right && TriggerHeld;
        bool pressed = spraying || controllerSpray || previewSpray || Pinching;
        if (pressed && !hiss.isPlaying) hiss.Play();
        if (!pressed && hiss.isPlaying) hiss.Stop();

        var sprayRay = new Ray(nozzle.position, aim.position - nozzle.position);
        bool hasHit = FirstHit(sprayRay, out var closest);
        PaintSurface surface = null;
        if (hasHit) closest.collider.TryGetComponent(out surface);

        if (reticle != null && reticle.isActiveAndEnabled)
        {
            Vector3 point = hasHit ? closest.point : sprayRay.GetPoint(sprayRange);
            reticle.Show(point, surface != null, pressed);
        }

        if (!pressed || surface == null)
        {
            lastSurface = null;
            return;
        }

        float distance = closest.distance;
        Vector2 uv = closest.textureCoord;
        float radius = Mathf.Lerp(0.025f, 0.15f, distance / sprayRange);
        bool continuous = lastSurface == surface && (uv - lastUv).sqrMagnitude < 0.0225f;
        surface.Paint(continuous ? lastUv : uv, uv, Thin ? radius * 0.5f : radius, paintColor, continuous, Thin);
        lastSurface = surface;
        lastUv = uv;
    }

    bool FirstHit(Ray ray, out RaycastHit closest)
    {
        int count = Physics.RaycastNonAlloc(ray, hits, sprayRange,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        closest = default;
        float distance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit.collider.attachedRigidbody == body || hit.distance >= distance) continue;
            closest = hit;
            distance = hit.distance;
        }
        return closest.collider != null;
    }

    void OnDestroy()
    {
        rightTrigger.Dispose();
        if (hiss != null) Destroy(hiss.clip);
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
