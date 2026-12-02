using UnityEngine;

namespace MiniatureStudio
{
    internal sealed class StudioCamera
    {
        readonly Camera camera;
        float yaw = 15, pitch = 10, distance = 4.2f;
        public StudioCamera(Camera camera)
        {
            this.camera = camera;
            camera.fieldOfView = 35;
            camera.nearClipPlane = 0.06f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(42, 48, 57, 255);
        }

        public void Move(Vector2 orbit, float scroll, float panelWidth)
        {
            yaw += orbit.x * 0.28f;
            pitch = Mathf.Clamp(pitch - orbit.y * 0.28f, -70, 80);
            distance = Mathf.Clamp(distance * Mathf.Exp(-Mathf.Clamp(scroll, -5, 5) * 0.12f), 2.8f, 6.8f);
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            float worldPerPixel = 2 * distance * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2) / Mathf.Max(1, Screen.height);
            var centre = new Vector3(0, -0.15f, 0) + rotation * Vector3.right * (panelWidth * worldPerPixel * 0.5f);
            camera.transform.SetPositionAndRotation(centre + rotation * Vector3.back * distance, rotation);
        }
    }
}
