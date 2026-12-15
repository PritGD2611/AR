using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using TMPro;

using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

public class ARMeasurement : MonoBehaviour
{
    [Header("AR References")]
    [SerializeField] private ARRaycastManager raycastManager;

    [Header("Measurement Settings")]
    [SerializeField] private float markerSize = 0.001f;
    [SerializeField] private float lineWidth = 0.008f;
    [SerializeField] private float labelOffset = 0.05f;

    [Header("Label Settings")]
    [SerializeField] private float labelFontSize = 0.15f;

    private readonly List<ARRaycastHit> hits =
        new List<ARRaycastHit>();

    private Vector3 pointA;
    private Vector3 pointB;

    private bool firstPointSelected = false;

    private GameObject markerA;
    private GameObject markerB;
    private GameObject measurementLine;
    private GameObject distanceLabel;

    private LineRenderer lineRenderer;
    private TextMeshPro distanceText;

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
        // Keep the distance label facing the camera.
        if (distanceLabel != null)
        {
            UpdateLabelPosition();
            FaceLabelToCamera();
        }

        if (Touch.activeTouches.Count == 0)
            return;

        Touch touch = Touch.activeTouches[0];

        if (touch.phase !=
            UnityEngine.InputSystem.TouchPhase.Began)
            return;

        MeasurePoint(touch.screenPosition);
    }

    private void MeasurePoint(Vector2 screenPosition)
    {
        if (raycastManager == null)
        {
            Debug.LogError(
                "Assign the AR Raycast Manager in the Inspector."
            );
            return;
        }

        if (!raycastManager.Raycast(
            screenPosition,
            hits,
            TrackableType.PlaneWithinPolygon))
        {
            Debug.Log("No detected surface at this position.");
            return;
        }

        ARPlane plane = hits[0].trackable as ARPlane;

        // Accept only upward-facing horizontal surfaces.
        if (plane == null ||
            plane.alignment != PlaneAlignment.HorizontalUp)
        {
            Debug.Log("Tap on a detected floor or tabletop.");
            return;
        }

        Vector3 position = hits[0].pose.position;

        if (!firstPointSelected)
        {
            ClearMeasurement();

            pointA = position;
            markerA = CreateMarker(pointA, "Point A");

            firstPointSelected = true;

            Debug.Log("Point A selected.");
        }
        else
        {
            pointB = position;
            markerB = CreateMarker(pointB, "Point B");

            DrawMeasurement();

            firstPointSelected = false;

            Debug.Log("Point B selected.");
        }
    }

    private GameObject CreateMarker(
        Vector3 position,
        string markerName)
    {
        GameObject marker = GameObject.CreatePrimitive(
            PrimitiveType.Sphere
        );

        marker.name = markerName;
        marker.transform.position = position;
        marker.transform.localScale =
            Vector3.one * markerSize;

        Collider markerCollider =
            marker.GetComponent<Collider>();

        if (markerCollider != null)
            Destroy(markerCollider);

        return marker;
    }

    private void DrawMeasurement()
    {
        float distance = Vector3.Distance(pointA, pointB);

        // Create the measurement line.
        measurementLine =
            new GameObject("Measurement Line");

        lineRenderer =
            measurementLine.AddComponent<LineRenderer>();

        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = 2;

        lineRenderer.SetPosition(0, pointA);
        lineRenderer.SetPosition(1, pointB);

        lineRenderer.startWidth = lineWidth;
        lineRenderer.endWidth = lineWidth;

        lineRenderer.material = new Material(
            Shader.Find("Sprites/Default")
        );

        lineRenderer.startColor = Color.white;
        lineRenderer.endColor = Color.white;

        // Format the distance.
        string formattedDistance = distance < 1f
            ? (distance * 100f).ToString("F1") + " cm"
            : distance.ToString("F2") + " m";

        // Create the TMP distance label.
        distanceLabel =
            new GameObject("Distance Label");

        distanceText =
            distanceLabel.AddComponent<TextMeshPro>();

        distanceText.text = formattedDistance;
        distanceText.fontSize = labelFontSize;
        distanceText.alignment =
            TextAlignmentOptions.Center;

        distanceText.fontStyle = FontStyles.Bold;
        distanceText.color = Color.white;

        distanceText.outlineWidth = 0.2f;
        distanceText.outlineColor = Color.black;

        distanceText.rectTransform.sizeDelta =
            new Vector2(2f, 0.5f);

        UpdateLabelPosition();
        FaceLabelToCamera();

        Debug.Log("Measured distance: " + formattedDistance);
    }

    private void UpdateLabelPosition()
    {
        if (distanceLabel == null)
            return;

        // Place the label below the midpoint of the line.
        Vector3 midpoint = (pointA + pointB) / 2f;

        distanceLabel.transform.position =
            midpoint - Vector3.up * labelOffset;
    }

    private void FaceLabelToCamera()
    {
        Camera arCamera = Camera.main;

        if (arCamera == null || distanceLabel == null)
            return;

        Vector3 direction =
            distanceLabel.transform.position -
            arCamera.transform.position;

        if (direction.sqrMagnitude > 0.001f)
        {
            distanceLabel.transform.rotation =
                Quaternion.LookRotation(
                    direction.normalized,
                    arCamera.transform.up
                );
        }
    }

    private void ClearMeasurement()
    {
        if (markerA != null)
            Destroy(markerA);

        if (markerB != null)
            Destroy(markerB);

        if (measurementLine != null)
            Destroy(measurementLine);

        if (distanceLabel != null)
            Destroy(distanceLabel);

        markerA = null;
        markerB = null;
        measurementLine = null;
        distanceLabel = null;
        lineRenderer = null;
        distanceText = null;
    }
}