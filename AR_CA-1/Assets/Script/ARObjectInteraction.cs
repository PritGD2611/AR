using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

public class ARObjectInteraction : MonoBehaviour
{
    [SerializeField] private ARRaycastManager raycastManager;
    [SerializeField] private float minScale = 0.4f;
    [SerializeField] private float maxScale = 2.5f;

    public static Interactable Selected { get; private set; }

    private readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();
    private bool dragging = false;
    private bool startedOnUI = false;

    private void OnEnable()
    {
        EnhancedTouchSupport.Enable();
    }

    private void OnDisable()
    {
        EnhancedTouchSupport.Disable();
    }

    private void Update()
    {
        var touches = Touch.activeTouches;

        if (touches.Count == 0)
        {
            dragging = false;
            return;
        }

        if (touches.Count == 1)
        {
            OneFinger(touches[0]);
        }
        else if (Selected != null)
        {
            dragging = false;
            TwoFingers(touches[0], touches[1]);
        }
    }

    private void OneFinger(Touch t)
    {
        if (t.phase == TouchPhase.Began)
        {
            startedOnUI = EventSystem.current != null &&
                          EventSystem.current.IsPointerOverGameObject(t.touchId);
            if (startedOnUI) return;

            Interactable hit = RayPick(t.screenPosition);
            if (hit != null)
            {
                Select(hit);
                dragging = true;
            }
            else
            {
                dragging = false;
                Select(null); // tapped empty space: deselect
            }
        }
        else if (t.phase == TouchPhase.Moved && dragging && Selected != null && !startedOnUI)
        {
            if (raycastManager != null &&
                raycastManager.Raycast(t.screenPosition, hits, TrackableType.PlaneWithinPolygon))
            {
                Vector3 target = hits[0].pose.position;
                Selected.transform.position =
                    Vector3.Lerp(Selected.transform.position, target, 0.5f);
            }
        }
    }

    private void TwoFingers(Touch a, Touch b)
    {
        Vector2 prevA = a.screenPosition - a.delta;
        Vector2 prevB = b.screenPosition - b.delta;
        Vector2 curA = a.screenPosition;
        Vector2 curB = b.screenPosition;

        // Pinch = scale
        float prevDist = Vector2.Distance(prevA, prevB);
        float curDist = Vector2.Distance(curA, curB);
        if (prevDist > 10f)
        {
            float factor = curDist / prevDist;
            float baseS = Selected.BaseScale.x;
            float newS = Mathf.Clamp(
                Selected.transform.localScale.x * factor,
                baseS * minScale,
                baseS * maxScale);
            Selected.transform.localScale = Vector3.one * newS;
        }

        // Twist = rotate around the vertical axis
        float prevAng = Mathf.Atan2(prevB.y - prevA.y, prevB.x - prevA.x) * Mathf.Rad2Deg;
        float curAng = Mathf.Atan2(curB.y - curA.y, curB.x - curA.x) * Mathf.Rad2Deg;
        Selected.transform.Rotate(0f, -Mathf.DeltaAngle(prevAng, curAng), 0f, Space.World);
    }

    private Interactable RayPick(Vector2 screenPos)
    {
        if (Camera.main == null) return null;
        Ray ray = Camera.main.ScreenPointToRay(screenPos);
        RaycastHit[] all = Physics.RaycastAll(ray, 10f);
        foreach (RaycastHit h in all)
        {
            Interactable i = h.collider.GetComponentInParent<Interactable>();
            if (i != null) return i;
        }
        return null;
    }

    public static void Select(Interactable i)
    {
        if (Selected != null) Selected.SetSelected(false);
        Selected = i;
        if (Selected != null) Selected.SetSelected(true);
    }
}