using UnityEngine;

namespace Battleship.Visuals
{
    public enum CameraFocusTarget
    {
        Overview = 0,
        PlayerBoard = 1,
        EnemyBoard = 2,
        AdminShowcase = 3
    }

    /// <summary>
    /// Handles seamless switching between 2D Top-Down Orthographic view and 3D Perspective Naval view.
    /// Supports right-mouse drag orbit and scroll zoom in 3D mode.
    /// </summary>
    public class CameraViewController : MonoBehaviour
    {
        public bool Is2DMode { get; private set; } = false;
        public CameraFocusTarget CurrentFocus { get; private set; } = CameraFocusTarget.Overview;

        private Camera _cam;
        private Vector3 _pivot = Vector3.zero;
        private Vector3 _targetPivot = Vector3.zero;

        private float _yaw = 0f;
        private float _pitch = 46f;
        private float _distance = 22.5f;

        private float _targetYaw = 0f;
        private float _targetPitch = 46f;
        private float _targetDistance = 22.5f;

        private float _targetOrthoSize = 8.4f;
        private bool _dragging;
        private Vector3 _lastMouse;

        public System.Action<bool> OnViewModeChanged;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            if (_cam == null) _cam = Camera.main;
            ApplyFocusImmediate(CameraFocusTarget.Overview);
        }

        public void Set2DMode(bool enable2D)
        {
            if (Is2DMode == enable2D && _cam != null && _cam.orthographic == enable2D)
                return;

            Is2DMode = enable2D;
            if (_cam != null)
            {
                _cam.orthographic = Is2DMode;
                if (Is2DMode)
                {
                    _cam.orthographicSize = _targetOrthoSize;
                }
                else
                {
                    _cam.fieldOfView = 42f;
                }
            }

            SetFocus(CurrentFocus);
            OnViewModeChanged?.Invoke(Is2DMode);
        }

        public void ToggleViewMode()
        {
            Set2DMode(!Is2DMode);
        }

        public void SetFocus(CameraFocusTarget focus)
        {
            CurrentFocus = focus;
            switch (focus)
            {
                case CameraFocusTarget.PlayerBoard:
                    _targetPivot = new Vector3(-7.0f, 0f, 0f);
                    _targetDistance = 15.0f;
                    _targetPitch = 48f;
                    _targetYaw = 0f;
                    _targetOrthoSize = 6.6f;
                    break;
                case CameraFocusTarget.EnemyBoard:
                    _targetPivot = new Vector3(7.0f, 0f, 0f);
                    _targetDistance = 15.0f;
                    _targetPitch = 48f;
                    _targetYaw = 0f;
                    _targetOrthoSize = 6.6f;
                    break;
                case CameraFocusTarget.AdminShowcase:
                    _targetPivot = new Vector3(0f, 0.4f, 0f);
                    _targetDistance = 9.5f;
                    _targetPitch = 28f;
                    _targetYaw = -26f;
                    _targetOrthoSize = 5.2f;
                    break;
                case CameraFocusTarget.Overview:
                default:
                    _targetPivot = new Vector3(0f, 0f, 0f);
                    _targetDistance = 23.0f;
                    _targetPitch = 46f;
                    _targetYaw = 0f;
                    _targetOrthoSize = 8.8f;
                    break;
            }
        }

        public void ApplyFocusImmediate(CameraFocusTarget focus)
        {
            SetFocus(focus);
            _pivot = _targetPivot;
            _yaw = _targetYaw;
            _pitch = _targetPitch;
            _distance = _targetDistance;
            UpdateCameraTransform(1f);
        }

        private void Update()
        {
            if (_cam == null) return;

            HandleUserOrbitAndZoom();
            UpdateCameraTransform(Time.deltaTime * 7f);
        }

        private void HandleUserOrbitAndZoom()
        {
            // Right-mouse drag to orbit in 3D mode
            if (!Is2DMode)
            {
                if (Input.GetMouseButtonDown(1))
                {
                    _dragging = true;
                    _lastMouse = Input.mousePosition;
                }
                else if (Input.GetMouseButtonUp(1))
                {
                    _dragging = false;
                }

                if (_dragging)
                {
                    Vector3 delta = Input.mousePosition - _lastMouse;
                    _lastMouse = Input.mousePosition;
                    _targetYaw += delta.x * 0.35f;
                    _targetPitch = Mathf.Clamp(_targetPitch - delta.y * 0.25f, 18f, 82f);
                }

                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    _targetDistance = Mathf.Clamp(_targetDistance - scroll * 1.4f, 6f, 34f);
                }
            }
            else
            {
                float scroll = Input.mouseScrollDelta.y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    _targetOrthoSize = Mathf.Clamp(_targetOrthoSize - scroll * 0.6f, 4.5f, 13.0f);
                }
            }
        }

        private void UpdateCameraTransform(float t)
        {
            float lerpT = Mathf.Clamp01(t);
            _pivot = Vector3.Lerp(_pivot, _targetPivot, lerpT);

            if (Is2DMode)
            {
                _cam.orthographic = true;
                _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, _targetOrthoSize, lerpT);
                Vector3 desiredPos = new Vector3(_pivot.x, 22f, _pivot.z);
                transform.position = Vector3.Lerp(transform.position, desiredPos, lerpT);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(90f, 0f, 0f), lerpT);
            }
            else
            {
                _cam.orthographic = false;
                _yaw = Mathf.Lerp(_yaw, _targetYaw, lerpT);
                _pitch = Mathf.Lerp(_pitch, _targetPitch, lerpT);
                _distance = Mathf.Lerp(_distance, _targetDistance, lerpT);

                Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
                Vector3 offset = rot * new Vector3(0f, 0f, -_distance);
                transform.position = _pivot + offset;
                transform.LookAt(_pivot);
            }
        }
    }
}
