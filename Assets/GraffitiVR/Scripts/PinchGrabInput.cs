using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

[RequireComponent(typeof(NearFarInteractor))]
public class PinchGrabInput : MonoBehaviour
{
    readonly List<XRHandSubsystem> subsystems = new();
    XRHandSubsystem hands;
    XRInputButtonReader selectInput;
    bool pinching;

    void Awake()
    {
        selectInput = GetComponent<NearFarInteractor>().selectInput;
        selectInput.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;
    }

    void Update()
    {
        if (hands == null || !hands.running)
        {
            SubsystemManager.GetSubsystems(subsystems);
            hands = subsystems.Find(candidate => candidate.running);
        }

        float threshold = pinching ? 0.93f : 0.88f;
        var hand = hands != null && hands.running ? hands.rightHand : default;

        pinching = hand.isTracked
            && IsCurled(hand, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate,
                XRHandJointID.MiddleDistal, XRHandJointID.MiddleTip, threshold)
            && IsCurled(hand, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate,
                XRHandJointID.RingDistal, XRHandJointID.RingTip, threshold)
            && IsCurled(hand, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate,
                XRHandJointID.LittleDistal, XRHandJointID.LittleTip, threshold);

        selectInput.QueueManualState(pinching, pinching ? 1f : 0f);
    }

    static bool IsCurled(XRHand hand, XRHandJointID proximal, XRHandJointID intermediate,
        XRHandJointID distal, XRHandJointID tip, float threshold)
    {
        if (!hand.GetJoint(proximal).TryGetPose(out var a)
            || !hand.GetJoint(intermediate).TryGetPose(out var b)
            || !hand.GetJoint(distal).TryGetPose(out var c)
            || !hand.GetJoint(tip).TryGetPose(out var d))
            return false;

        float fingerLength = Vector3.Distance(a.position, b.position)
            + Vector3.Distance(b.position, c.position)
            + Vector3.Distance(c.position, d.position);

        return Vector3.Distance(a.position, d.position) < fingerLength * threshold;
    }

    void OnDisable()
    {
        pinching = false;
        selectInput?.QueueManualState(false, 0f);
    }
}