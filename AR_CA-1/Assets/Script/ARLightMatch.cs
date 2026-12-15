using UnityEngine;
using UnityEngine.XR.ARFoundation;

public class ARLightMatch : MonoBehaviour
{
    [SerializeField] private ARCameraManager cam;
    [SerializeField] private Light sun;
    private void OnEnable() { cam.frameReceived += OnFrame; }
    private void OnDisable() { cam.frameReceived -= OnFrame; }
    private void OnFrame(ARCameraFrameEventArgs a)
    {
        var l = a.lightEstimation;
        if (l.averageBrightness.HasValue) sun.intensity = l.averageBrightness.Value * 1.5f;
        if (l.colorCorrection.HasValue) sun.color = l.colorCorrection.Value;
        if (l.mainLightDirection.HasValue) sun.transform.rotation =
            Quaternion.LookRotation(l.mainLightDirection.Value);
    }
}