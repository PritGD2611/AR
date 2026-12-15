using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

public class ARAnchorPlacer : MonoBehaviour
{
    [Header("AR References")]
    [SerializeField] private ARRaycastManager raycastManager;
    [SerializeField] private ARAnchorManager anchorManager;

    [Header("Prefabs")]
    [SerializeField] private GameObject objectPrefab;

    private readonly List<ARRaycastHit> hits =
        new List<ARRaycastHit>();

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
        if (Touch.activeTouches.Count == 0)
            return;

        Touch touch = Touch.activeTouches[0];

        if (touch.phase != UnityEngine.InputSystem.TouchPhase.Began)
            return;

        if (raycastManager == null ||
            anchorManager == null ||
            objectPrefab == null)
        {
            Debug.LogError(
                "Assign Raycast Manager, Anchor Manager, and Object Prefab."
            );
            return;
        }

        if (!raycastManager.Raycast(
            touch.screenPosition,
            hits,
            TrackableType.PlaneWithinPolygon))
        {
            Debug.Log("No detected plane at this position.");
            return;
        }

        PlaceObjectAtAnchor(hits[0].pose);
    }

    private async void PlaceObjectAtAnchor(Pose pose)
    {
        var result = await anchorManager.TryAddAnchorAsync(pose);

        if (!result.status.IsSuccess())
        {
            Debug.LogWarning("Failed to create AR anchor.");
            return;
        }

        ARAnchor anchor = result.value;

        if (anchor == null)
        {
            Debug.LogWarning("Anchor was not created.");
            return;
        }

        // Spawn the object at the anchor's position
        // and make it a child of the anchor.
        GameObject spawnedObject = Instantiate(
            objectPrefab,
            anchor.transform.position,
            anchor.transform.rotation,
            anchor.transform
        );

        spawnedObject.name = objectPrefab.name;

        Debug.Log(
            "Object spawned under anchor: " +
            spawnedObject.name
        );
    }
}