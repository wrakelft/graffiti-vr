using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[RequireComponent(typeof(NearFarInteractor))]
public sealed class PreviewWristRoll : MonoBehaviour
{
  [SerializeField] Transform handRoot;
  [SerializeField] XRGrabInteractable can;
  [SerializeField] float holdAngle = 90f;
  [SerializeField, Min(0.01f)] float turnSeconds = 0.2f;

  [SerializeField] bool useSimulatedHands = true;

  readonly List<XRHandSubsystem> subsystems = new();

  NearFarInteractor interactor;
  XRHandSubsystem simulator;
  Vector3 restPosition;
  Quaternion restRotation;
  float blend;

  void Awake() => interactor = GetComponent<NearFarInteractor>();

  void OnEnable()
  {
    if (handRoot == null)
      return;

    restPosition = handRoot.localPosition;
    restRotation = handRoot.localRotation;
  }

  void Update()
  {
    if (handRoot == null)
      return;

    if (simulator == null || !simulator.running)
    {
      Unsubscribe();
      SubsystemManager.GetSubsystems(subsystems);
      simulator = subsystems.Find(s => s.running &&
          (s.subsystemDescriptor.id == "XRI Device Simulator Hands Provider")
             == useSimulatedHands);
      if (simulator == null)
        return;

      simulator.updatedHands += ApplyRoll;
    }

    bool holding = can != null && interactor.IsSelecting(can);
    blend = Mathf.MoveTowards(blend, holding ? 1f : 0f, Time.deltaTime / turnSeconds);
  }

  void ApplyRoll(XRHandSubsystem subsystem, XRHandSubsystem.UpdateSuccessFlags flags,
      XRHandSubsystem.UpdateType updateType)
  {
    var hand = subsystem.rightHand;
    if (!hand.isTracked || blend == 0f)
    {
      handRoot.SetLocalPositionAndRotation(restPosition, restRotation);
      return;
    }

    Pose wrist = hand.rootPose;
    float angle = Mathf.SmoothStep(0f, holdAngle, blend);
    Quaternion roll = Quaternion.AngleAxis(angle, Vector3.forward);
    Quaternion rotation = restRotation * wrist.rotation * roll
        * Quaternion.Inverse(wrist.rotation);

    Vector3 position = restPosition
        + restRotation * wrist.position
        - rotation * wrist.position;

    handRoot.SetLocalPositionAndRotation(position, rotation);
  }

  void OnDisable()
  {
    Unsubscribe();
    blend = 0f;

    if (handRoot != null)
      handRoot.SetLocalPositionAndRotation(restPosition, restRotation);
  }

  void Unsubscribe()
  {
    if (simulator != null)
      simulator.updatedHands -= ApplyRoll;

    simulator = null;
  }
}