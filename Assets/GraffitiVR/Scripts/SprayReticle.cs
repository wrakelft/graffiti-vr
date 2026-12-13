using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRGrabInteractable))]
public sealed class SprayReticle : MonoBehaviour
{
  XRGrabInteractable grab;
  GameObject reticle;

  void Awake() => grab = GetComponent<XRGrabInteractable>();

  void LateUpdate()
  {
    Camera view = Camera.main;
    if (!grab.isSelected || view == null)
    {
      if (reticle != null)
        reticle.SetActive(false);

      return;
    }

    if (reticle == null)
      CreateReticle();

    Ray ray = view.ViewportPointToRay(new Vector3(0.5f, 0.5f));
    float distance = 1.2f;
    if (Physics.Raycast(ray, out RaycastHit hit, distance,
        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
    {
      distance = Mathf.Max(0.02f, hit.distance - 0.02f);
    }

    reticle.transform.SetPositionAndRotation(ray.GetPoint(distance), view.transform.rotation);
    reticle.transform.localScale = Vector3.one * Mathf.Max(0.2f, distance) * 0.0004f;
    reticle.SetActive(true);
  }

  void CreateReticle()
  {
    reticle = new GameObject("Spray Reticle", typeof(RectTransform), typeof(Canvas));
    reticle.layer = gameObject.layer;
    reticle.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
    ((RectTransform)reticle.transform).sizeDelta = new Vector2(12f, 12f);

    var dot = new GameObject("Dot", typeof(RectTransform), typeof(Image));
    dot.layer = reticle.layer;
    dot.transform.SetParent(reticle.transform, false);

    var rect = (RectTransform)dot.transform;
    rect.anchorMin = Vector2.zero;
    rect.anchorMax = Vector2.one;
    rect.offsetMin = Vector2.zero;
    rect.offsetMax = Vector2.zero;

    var image = dot.GetComponent<Image>();
    image.color = Color.white;
    image.raycastTarget = false;
  }

  void OnDisable()
  {
    if (reticle != null)
      reticle.SetActive(false);
  }

  void OnDestroy()
  {
    if (reticle != null)
      Destroy(reticle);
  }
}