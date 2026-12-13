using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public sealed class ControllerGripRoll : MonoBehaviour
{
  [SerializeField] NearFarInteractor interactor;
  [SerializeField] XRGrabInteractable can;
  [SerializeField] float holdAngle = -90f;

  Quaternion restRotation;
  float blend;

  public float GripBlend => Mathf.SmoothStep(0f, 1f, blend);

  void Awake() => restRotation = transform.localRotation;

  void Update()
  {
    bool holding = interactor != null && can != null && interactor.IsSelecting(can);
    blend = Mathf.MoveTowards(blend, holding ? 1f : 0f, Time.deltaTime / 0.2f);
    float angle = Mathf.SmoothStep(0f, holdAngle, blend);
    transform.localRotation = restRotation * Quaternion.AngleAxis(angle, Vector3.forward);
  }
}