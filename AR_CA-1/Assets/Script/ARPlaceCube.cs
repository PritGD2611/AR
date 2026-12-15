using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using TMPro;

public class ARPlaceCube : MonoBehaviour
{
    [Header("AR References")]
    [SerializeField] private ARRaycastManager raycastManager;

    [Header("Object Settings")]
    [SerializeField] private GameObject[] objectPrefabs;

    [Header("Game Settings")]
    [SerializeField] private int targetObjectCount = 5;
    [SerializeField] private float timeLimit = 60f;

    [Header("UI References")]
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private TMP_Text objectCountText;
    [SerializeField] private TMP_Text statusText; // optional hint text, can be left empty

    private readonly List<GameObject> placed = new List<GameObject>();
    private readonly List<ARRaycastHit> rayHits = new List<ARRaycastHit>();

    private bool isPlacing = false;
    private bool gameStarted = false;
    private bool gameFinished = false; // all objects placed OR time is up
    private bool timeUp = false;

    private int objectsPlaced = 0;
    private float remainingTime;

    private void Start()
    {
        remainingTime = timeLimit;
        UpdateTimerUI();
        UpdateObjectCountUI();
        SetStatus("Move your phone slowly, then tap a surface to place an object");
    }

    private void Update()
    {
        // Countdown starts after the first object is placed and stops when finished.
        if (gameStarted && !gameFinished)
        {
            remainingTime -= Time.deltaTime;

            if (remainingTime <= 0f)
            {
                remainingTime = 0f;
                gameFinished = true;
                timeUp = true;
                Debug.Log("Time's Up!");
                SetStatus("Time's up! Tap an object, then drag / pinch / twist it");
            }

            UpdateTimerUI();
        }

        HandleTouch();
    }

    private void HandleTouch()
    {
        if (raycastManager == null) return;
        if (Touchscreen.current == null) return;
        if (!Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return;
        if (isPlacing) return;
        if (timeUp) return;
        if (objectsPlaced >= targetObjectCount) return;

        // Ignore taps on UI buttons
        if (EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject(
                Touchscreen.current.primaryTouch.touchId.ReadValue()))
            return;

        Vector2 touchPosition = Touchscreen.current.primaryTouch.position.ReadValue();

        // Ignore taps on an already placed object (that is for selecting)
        if (TappedInteractable(touchPosition)) return;

        PlaceObject(touchPosition);
    }

    // Only counts our spawned objects, NOT the AR plane's collider.
    private bool TappedInteractable(Vector2 screenPos)
    {
        if (Camera.main == null) return false;
        Ray ray = Camera.main.ScreenPointToRay(screenPos);
        RaycastHit[] hits = Physics.RaycastAll(ray, 10f);
        foreach (RaycastHit h in hits)
        {
            if (h.collider.GetComponentInParent<Interactable>() != null)
                return true;
        }
        return false;
    }

    private void PlaceObject(Vector2 touchPosition)
    {
        rayHits.Clear();

        bool didHitPlane = raycastManager.Raycast(
            touchPosition, rayHits, TrackableType.PlaneWithinPolygon);

        if (!didHitPlane)
        {
            Debug.Log("No AR plane detected at tap position.");
            SetStatus("No surface found here. Keep scanning the floor or table");
            return;
        }

        if (objectPrefabs == null || objectPrefabs.Length == 0 ||
            objectPrefabs[objectsPlaced % objectPrefabs.Length] == null)
        {
            Debug.LogError("Object Prefabs array is empty or has a missing entry!");
            return;
        }

        isPlacing = true;

        Pose hitPose = rayHits[0].pose;
        Quaternion spawnRotation = GetCameraFacingRotation(hitPose);

        GameObject prefab = objectPrefabs[objectsPlaced % objectPrefabs.Length];
        GameObject go = Instantiate(prefab, hitPose.position, spawnRotation);

        if (go.GetComponent<Interactable>() == null)
            go.AddComponent<Interactable>();

        placed.Add(go);

        if (!gameStarted) gameStarted = true;

        objectsPlaced++;
        UpdateObjectCountUI();

        Debug.Log("Object placed: " + objectsPlaced + " / " + targetObjectCount);

        if (objectsPlaced >= targetObjectCount)
        {
            gameFinished = true;
            Debug.Log("Challenge Complete!");
            SetStatus("Challenge complete! Tap an object, then drag / pinch / twist it");
        }
        else
        {
            SetStatus("Tap an object to select it. Drag to move, pinch to resize, twist to rotate");
        }

        StartCoroutine(SetIsPlacingToFalseWithDelay());
    }

    private Quaternion GetCameraFacingRotation(Pose hitPose)
    {
        Camera arCamera = Camera.main;
        if (arCamera == null) return hitPose.rotation;

        Vector3 directionToCamera = arCamera.transform.position - hitPose.position;
        directionToCamera = Vector3.ProjectOnPlane(directionToCamera, hitPose.up);

        if (directionToCamera.sqrMagnitude < 0.001f) return hitPose.rotation;

        return Quaternion.LookRotation(directionToCamera.normalized, hitPose.up);
    }

    private void UpdateTimerUI()
    {
        if (timerText == null) return;

        int seconds = Mathf.CeilToInt(remainingTime);
        timerText.text = "Time: " + seconds;

        // Visual feedback: red when low on time
        timerText.color = (seconds <= 10 && !gameFinished) ? Color.red : Color.white;
    }

    private void UpdateObjectCountUI()
    {
        if (objectCountText == null) return;

        objectCountText.text = "Objects: " + objectsPlaced + " / " + targetObjectCount;

        // Visual feedback: green when target reached
        objectCountText.color = (objectsPlaced >= targetObjectCount)
            ? new Color(0.4f, 1f, 0.5f) : Color.white;
    }

    private void SetStatus(string message)
    {
        if (statusText != null) statusText.text = message;
    }

    private IEnumerator SetIsPlacingToFalseWithDelay()
    {
        yield return new WaitForSeconds(0.25f);
        isPlacing = false;
    }

    // ---------- Called by UI buttons ----------

    public void UndoLast()
    {
        if (placed.Count == 0) return;

        GameObject last = placed[placed.Count - 1];
        placed.RemoveAt(placed.Count - 1);
        if (ARObjectInteraction.Selected != null &&
            ARObjectInteraction.Selected.gameObject == last)
            ARObjectInteraction.Select(null);
        Destroy(last);

        objectsPlaced--;
        if (!timeUp && objectsPlaced < targetObjectCount) gameFinished = false;
        UpdateObjectCountUI();
    }

    public void DeleteSelected()
    {
        Interactable s = ARObjectInteraction.Selected;
        if (s == null)
        {
            SetStatus("Tap an object first to select it");
            return;
        }

        placed.Remove(s.gameObject);
        ARObjectInteraction.Select(null);
        Destroy(s.gameObject);

        objectsPlaced--;
        if (!timeUp && objectsPlaced < targetObjectCount) gameFinished = false;
        UpdateObjectCountUI();
    }

    public void ResetAll()
    {
        foreach (GameObject g in placed)
            if (g != null) Destroy(g);
        placed.Clear();

        ARObjectInteraction.Select(null);

        objectsPlaced = 0;
        remainingTime = timeLimit;
        gameStarted = false;
        gameFinished = false;
        timeUp = false;

        UpdateObjectCountUI();
        UpdateTimerUI();
        SetStatus("Tap a surface to place an object");
    }
}