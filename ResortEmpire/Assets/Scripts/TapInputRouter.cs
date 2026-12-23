using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>Routes taps to 2D world objects and drags to the orthographic camera.</summary>
public sealed class TapInputRouter : MonoBehaviour
{
    [SerializeField] private Camera worldCamera;
    [SerializeField] private LayerMask targetLayers = Physics2D.AllLayers;

    [Header("Camera dragging")]
    [Tooltip("Movement in screen pixels before a press becomes a camera drag.")]
    [SerializeField, Min(0f)] private float dragThresholdPixels = 12f;

    public event Action<Vector2> WorldTapped;
    public event Action<Vector2> UiPressed;

    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private bool isTracking;
    private bool isDragging;
    private bool trackingTouch;
    private int activeTouchId;
    private Vector2 pressPosition;
    private Vector2 previousPosition;

    private void OnEnable() => EnhancedTouchSupport.Enable();

    private void OnDisable()
    {
        ResetGesture();
        EnhancedTouchSupport.Disable();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus) return;
        ResetGesture();

        // The release of a finger that is down right now may never arrive. Without this, Unity
        // would keep counting it as a touch.
        foreach (InputDevice device in InputSystem.devices)
        {
            if (device is Touchscreen) InputSystem.ResetDevice(device);
        }
    }

    private void Awake()
    {
        if (worldCamera == null)
            worldCamera = Camera.main;
    }

    private void Update()
    {
        if (worldCamera == null)
            return;

        // Only a new press and the finger being followed matter. Any other finger that is already down
        // is ignored: a touch whose release got lost stays in this list and must not block input.
        Touch pressed = default;
        Touch followed = default;
        int pressedCount = 0;
        bool hasFollowed = false;
        foreach (Touch touch in Touch.activeTouches)
        {
            if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
            {
                pressed = touch;
                pressedCount++;
            }
            else if (trackingTouch && touch.touchId == activeTouchId)
            {
                // The Device Simulator reuses one ID, so a stuck touch can share it. It never moves
                // or ends, so the touch that does is the real one.
                if (!hasFollowed || touch.phase != UnityEngine.InputSystem.TouchPhase.Stationary)
                    followed = touch;
                hasFollowed = true;
            }
        }

        if (pressedCount > 0)
        {
            // A second finger cancels the gesture until a fresh press, avoiding camera jumps.
            if (pressedCount > 1 || hasFollowed)
            {
                ResetGesture();
                return;
            }

            BeginGesture(pressed.screenPosition);
            trackingTouch = true;
            activeTouchId = pressed.touchId;
            return;
        }

        if (hasFollowed)
        {
            // The press started on UI: the finger stays ignored until it is lifted.
            if (!isTracking) return;

            if (followed.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                ResetGesture();
            else if (followed.phase == UnityEngine.InputSystem.TouchPhase.Ended)
                EndGesture(followed.screenPosition);
            else
                MoveGesture(followed.screenPosition);

            // Touch takes priority over mouse input, including simulated touches.
            return;
        }

        if (trackingTouch)
            ResetGesture();

        // Mouse input provides a convenient Editor testing path.
        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            ResetGesture();
            return;
        }

        Vector2 mousePosition = mouse.position.ReadValue();
        if (mouse.leftButton.wasPressedThisFrame)
            BeginGesture(mousePosition);

        if (!isTracking)
            return;

        if (mouse.leftButton.wasReleasedThisFrame)
            EndGesture(mousePosition);
        else if (mouse.leftButton.isPressed)
            MoveGesture(mousePosition);
        else
            ResetGesture();
    }

    private void BeginGesture(Vector2 screenPosition)
    {
        ResetGesture();
        if (IsOverUI(screenPosition))
        {
            UiPressed?.Invoke(screenPosition);
            return;
        }

        isTracking = true;
        pressPosition = screenPosition;
        previousPosition = screenPosition;
    }

    private void MoveGesture(Vector2 screenPosition)
    {
        if (!isDragging && (screenPosition - pressPosition).sqrMagnitude > dragThresholdPixels * dragThresholdPixels)
            isDragging = true;

        if (isDragging)
        {
            // Convert both points with the same camera pose. Moving opposite the
            // finger makes the world follow it, at the current zoom level.
            Vector3 previousWorld = worldCamera.ScreenToWorldPoint(previousPosition);
            Vector3 currentWorld = worldCamera.ScreenToWorldPoint(screenPosition);
            Vector3 position = worldCamera.transform.position;
            position.x += previousWorld.x - currentWorld.x;
            position.y += previousWorld.y - currentWorld.y;

            worldCamera.transform.position = position;
        }

        previousPosition = screenPosition;
    }

    private void EndGesture(Vector2 screenPosition)
    {
        // Include movement reported on the release frame before deciding to tap.
        MoveGesture(screenPosition);
        bool shouldTap = !isDragging && !IsOverUI(screenPosition);
        ResetGesture();
        if (shouldTap)
            TryTap(screenPosition);
    }

    private void ResetGesture()
    {
        isTracking = false;
        isDragging = false;
        trackingTouch = false;
    }

    private bool IsOverUI(Vector2 screenPosition)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return false;

        var pointer = new PointerEventData(eventSystem) { position = screenPosition };
        uiHits.Clear();
        eventSystem.RaycastAll(pointer, uiHits);
        foreach (RaycastResult hit in uiHits)
        {
            // The camera also has a Physics2DRaycaster; world hits must stay draggable.
            if (hit.module is GraphicRaycaster)
                return true;
        }

        return false;
    }

    private void TryTap(Vector2 screenPosition)
    {
        WorldTapped?.Invoke(screenPosition);
        Vector3 worldPosition = worldCamera.ScreenToWorldPoint(screenPosition);
        Collider2D hit = Physics2D.OverlapPoint(
            new Vector2(worldPosition.x, worldPosition.y), targetLayers);
        if (hit == null)
            return;

        // Search up the hierarchy so child colliders can use a parent behaviour.
        for (Transform current = hit.transform; current != null; current = current.parent)
        {
            foreach (MonoBehaviour behaviour in current.GetComponents<MonoBehaviour>())
            {
                if (behaviour is ITapTarget target)
                {
                    target.OnTapped();
                    return;
                }
            }
        }
    }
}
