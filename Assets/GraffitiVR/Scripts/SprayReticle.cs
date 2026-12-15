using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRGrabInteractable))]
public sealed class SprayReticle : MonoBehaviour
{
  GameObject reticle;
  Image dot;
  public Material Overlay { private get; set; }

  public void Show(Vector3 point, bool inRange, bool pressed)
  {
    var view = Camera.main;
    if (view == null)
    {
      Hide();
      return;
    }
    if (reticle == null) CreateReticle(view);

    var head = view.transform;
    reticle.transform.SetPositionAndRotation(point, head.rotation);
    float distance = Vector3.Distance(head.position, point);
    reticle.transform.localScale = Vector3.one * (distance * 0.001f);
    dot.color = !inRange ? new Color32(255, 164, 32, 255) :
        pressed ? Color.white : new Color32(65, 255, 142, 255);
    reticle.SetActive(true);
  }

  void CreateReticle(Camera view)
  {
    reticle = new GameObject("Spray Reticle", typeof(RectTransform), typeof(Canvas));
    var canvas = reticle.GetComponent<Canvas>();
    canvas.renderMode = RenderMode.WorldSpace;
    canvas.worldCamera = view;
    canvas.sortingOrder = 90;
    ((RectTransform)reticle.transform).sizeDelta = new Vector2(16f, 16f);
    Marker("Border", 14f).color = Color.black;
    dot = Marker("Dot", 10f);
  }

  Image Marker(string name, float size)
  {
    var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
    image.rectTransform.SetParent(reticle.transform, false);
    image.rectTransform.sizeDelta = new Vector2(size, size);
    image.material = Overlay;
    image.raycastTarget = false;
    return image;
  }

  public void Hide()
  {
    if (reticle != null) reticle.SetActive(false);
  }

  void OnDisable() => Hide();

  void OnDestroy()
  {
    if (reticle != null)
      Destroy(reticle);
  }
}