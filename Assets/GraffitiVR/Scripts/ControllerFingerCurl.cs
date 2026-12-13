using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

public sealed class ControllerFingerCurl : MonoBehaviour
{
  [SerializeField] ControllerGripRoll gripRoll;
  [SerializeField] bool invertCurl;

  readonly List<(Transform bone, Quaternion rest, Vector3 axis, float angle)> curls
      = new();

  void Awake()
  {
    var skeleton = GetComponent<XRHandSkeletonDriver>();
    if (skeleton == null)
      return;

    Transform Joint(XRHandJointID id) =>
        skeleton.jointTransformReferences.Find(j => j.xrHandJointID == id)
            .jointTransform;

    var index = Joint(XRHandJointID.IndexProximal);
    var middle = Joint(XRHandJointID.MiddleProximal);
    var little = Joint(XRHandJointID.LittleProximal);
    var wrist = skeleton.rootTransform;
    if (index == null || middle == null || little == null || wrist == null)
      return;

    Vector3 inward = Vector3.Cross(
        little.position - index.position, middle.position - wrist.position).normalized;

    AddFinger(XRHandJointID.IndexProximal, 18f);
    AddFinger(XRHandJointID.MiddleProximal, 52f);
    AddFinger(XRHandJointID.RingProximal, 56f);
    AddFinger(XRHandJointID.LittleProximal, 60f);

    void AddFinger(XRHandJointID firstJoint, float angle)
    {
      for (int i = 0; i < 3; i++)
      {
        var bone = Joint((XRHandJointID)((int)firstJoint + i));
        var next = Joint((XRHandJointID)((int)firstJoint + i + 1));
        if (bone == null || next == null)
          continue;

        Vector3 axis = Vector3.Cross(next.position - bone.position, inward).normalized;
        curls.Add((bone, bone.localRotation, bone.InverseTransformDirection(axis),
            angle * (i == 1 ? 1f : 0.7f)));
      }
    }
  }

  void LateUpdate()
  {
    float blend = gripRoll != null ? gripRoll.GripBlend : 0f;
    float direction = invertCurl ? -1f : 1f;

    foreach (var curl in curls)
      curl.bone.localRotation = curl.rest
          * Quaternion.AngleAxis(curl.angle * blend * direction, curl.axis);
  }
}