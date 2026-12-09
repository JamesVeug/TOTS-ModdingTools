using TotS;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TOTS_ModdingTools;

/// <summary>
/// A keyboard-and-mouse free-roam camera, registered with the game's <see cref="CameraManager"/>
/// as a virtual camera so the game blends to it like any of its own. The game's
/// <c>DebugFreeCamera</c> only takes a second gamepad, which is why this exists.
/// <para>
/// Mouse looks, WASD / arrows move, Q and E go down and up, Shift is fast, Ctrl is slow, the
/// wheel changes the base speed. Nothing moves while the console is open, so commands can be
/// typed without the camera drifting.
/// </para>
/// </summary>
internal sealed class FreeRoamCamera : IVirtualCamera
{
    private const int CameraPriority = 100000;
    private const float LookDegreesPerPixel = 0.12f;

    private static FreeRoamCamera s_active;

    private readonly GameObject m_gameObject;
    private readonly Transform m_transform;
    private float m_yaw;
    private float m_pitch;
    private float m_speed = 6f;
    private float m_fieldOfView;
    private float m_nearClipPlane;
    private float m_focusDistance;
    private float m_focalLength;
    private float m_aperture;

    public static bool IsRunning => s_active != null;

    public static FreeRoamCamera Active => s_active;

    public Transform Transform => m_transform;

    public float Speed
    {
        get => m_speed;
        set => m_speed = Mathf.Clamp(value, 0.1f, 500f);
    }

    private FreeRoamCamera()
    {
        m_gameObject = new GameObject("ModdingTools_FreeRoamCamera");
        m_gameObject.hideFlags = HideFlags.HideAndDontSave;
        m_transform = m_gameObject.transform;
    }

    /// <summary>Starts the camera where the current one is. Returns a message for the console.</summary>
    public static string Start()
    {
        if (s_active != null)
        {
            return "Free-roam camera is already running.";
        }

        CameraManager manager = CameraManager.Instance;
        if (manager == null || manager.MainCamera == null)
        {
            return "No camera manager yet: load into the world first.";
        }

        s_active = new FreeRoamCamera();
        Camera main = manager.MainCamera;
        s_active.m_fieldOfView = main.fieldOfView;
        s_active.m_nearClipPlane = main.nearClipPlane;
        s_active.m_focusDistance = main.focusDistance;
        s_active.m_focalLength = main.focalLength;
        s_active.m_aperture = main.aperture;
        s_active.m_transform.SetPositionAndRotation(main.transform.position, main.transform.rotation);
        s_active.ReadYawPitch(main.transform.rotation);

        GameInputBlocker.Acquire();
        manager.AddCamera(s_active);
        return "Free-roam camera on. Mouse looks, WASD moves, Q/E down/up, Shift fast, Ctrl slow, wheel changes speed. 'freecam stop' ends it.";
    }

    public static string Stop()
    {
        if (s_active == null)
        {
            return "Free-roam camera is not running.";
        }

        FreeRoamCamera camera = s_active;
        s_active = null;

        if (CameraManager.Instance != null)
        {
            CameraManager.Instance.RemoveCamera(camera);
        }
        GameInputBlocker.Release();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Object.Destroy(camera.m_gameObject);
        return "Free-roam camera off.";
    }

    public void SetPose(Vector3 position, Vector3 eulerAngles)
    {
        m_transform.SetPositionAndRotation(position, Quaternion.Euler(eulerAngles));
        ReadYawPitch(m_transform.rotation);
    }

    private void ReadYawPitch(Quaternion rotation)
    {
        Vector3 euler = rotation.eulerAngles;
        m_yaw = euler.y;
        m_pitch = euler.x > 180f ? euler.x - 360f : euler.x;
    }

    // ---- IVirtualCamera ------------------------------------------------------------------

    public string Name => "ModdingToolsFreeRoam";

    public bool IsActive => s_active == this;

    public int Priority => CameraPriority;

    public CameraTransitionInfo Transition => new CameraTransitionInfo(true, true, 0f, false);

    public Vector3 Position => m_transform.position;

    public Quaternion Rotation => m_transform.rotation;

    public float FieldOfView => m_fieldOfView;

    public float NearClipPlane => m_nearClipPlane;

    public float FocusDistance => m_focusDistance;

    public float FocalLength => m_focalLength;

    public float Aperture => m_aperture;

    public void Activate(CameraManager.PreviousCameraInfo previousCamera)
    {
        if (previousCamera != null)
        {
            m_transform.SetPositionAndRotation(previousCamera.Position, previousCamera.Rotation);
            ReadYawPitch(previousCamera.Rotation);
        }
    }

    public void Deactivate()
    {
    }

    public void CameraUpdate(bool cut)
    {
        GameInputBlocker.Tick();

        if (DeveloperConsole.IsOpen)
        {
            return;
        }

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb == null)
        {
            return;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (mouse != null)
        {
            Vector2 delta = mouse.delta.ReadValue();
            m_yaw += delta.x * LookDegreesPerPixel;
            m_pitch = Mathf.Clamp(m_pitch - delta.y * LookDegreesPerPixel, -89f, 89f);

            float wheel = mouse.scroll.ReadValue().y;
            if (wheel > 0.01f) Speed *= 1.25f;
            else if (wheel < -0.01f) Speed /= 1.25f;
        }

        m_transform.rotation = Quaternion.Euler(m_pitch, m_yaw, 0f);

        Vector3 move = Vector3.zero;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move += m_transform.forward;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move -= m_transform.forward;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move += m_transform.right;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move -= m_transform.right;
        if (kb.eKey.isPressed || kb.spaceKey.isPressed) move += Vector3.up;
        if (kb.qKey.isPressed) move -= Vector3.up;

        float speed = m_speed;
        if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) speed *= 4f;
        if (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) speed *= 0.25f;

        if (move.sqrMagnitude > 0f)
        {
            m_transform.position += move.normalized * (speed * Time.unscaledDeltaTime);
        }
    }
}
