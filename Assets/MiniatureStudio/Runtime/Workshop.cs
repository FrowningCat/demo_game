using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace MiniatureStudio
{
    [RequireComponent(typeof(Camera))]
    public sealed class Workshop : MonoBehaviour
    {
        [SerializeField] Material surfaceTemplate;
        Camera view;
        StudioCamera orbit;
        MeshCollider model;
        PaintSurface paint;
        WorkshopPanel panel;
        Material clay, stand, trim;
        PanelSettings settings;
        GameObject display;
        Vector2? previousPoint;
        bool dragging, rotating;
        public PaintSurface Surface => paint;

        void Start()
        {
            view = GetComponent<Camera>();
            orbit = new StudioCamera(view);
            var light = FindAnyObjectByType<Light>();
            if (light != null)
            {
                light.transform.rotation = Quaternion.Euler(43, -30, 0);
                light.color = Color.white;
                light.intensity = 1.6f;
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.65f, 0.65f, 0.65f);
            display = new GameObject("Studio display");
            var sphere = Part(PrimitiveType.Sphere, "Painting sphere", Vector3.zero, Vector3.one * 1.8f);
            var mesh = sphere.GetComponent<MeshFilter>().sharedMesh;
            sphere.GetComponent<Collider>().enabled = false;
            model = sphere.AddComponent<MeshCollider>();
            model.sharedMesh = mesh;
            clay = MaterialFor(Color.white, 0.28f);
            paint = new PaintSurface(mesh);
            clay.SetTexture("_BaseMap", paint.Texture);
            sphere.GetComponent<Renderer>().sharedMaterial = clay;
            stand = MaterialFor(new Color32(51, 56, 63, 255), 0.42f);
            trim = MaterialFor(new Color32(173, 147, 106, 255), 0.52f);
            Plinth("Foot", -1.13f, 1.55f, 0.075f, stand);
            Plinth("Rim", -1.055f, 1.5f, 0.015f, trim);
            Plinth("Turntable", -0.986f, 1.46f, 0.055f, stand);
            Plinth("Seat", -0.914f, 0.59f, 0.045f, stand);

            settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("StudioTheme");
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = settings;
            panel = new WorkshopPanel(document.rootVisualElement, paint, Save, Load);
            Resize();
            orbit.Move(Vector2.zero, 0, panel.WidthPixels);
        }

        GameObject Part(PrimitiveType type, string label, Vector3 pos, Vector3 scale)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = label;
            part.transform.SetParent(display.transform);
            part.transform.localPosition = pos;
            part.transform.localScale = scale;
            return part;
        }

        Material MaterialFor(Color color, float smoothness)
        {
            var material = new Material(surfaceTemplate);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        void Plinth(string label, float y, float width, float height, Material material)
        {
            var part = Part(PrimitiveType.Cylinder, label, Vector3.up * y, new Vector3(width, height, width));
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        void Resize()
        {
            settings.scale = Mathf.Clamp(Mathf.Min(Screen.height / 680f, Screen.width / 1024f), 0.55f, 1.6f);
            panel.PixelScale = settings.scale;
        }

        void Update()
        {
            if (panel == null) return;
            Resize();
            var mouse = Mouse.current;
            if (mouse == null) return;
            var point = mouse.position.ReadValue();
            bool overScene = point.x >= 0 && point.x < Screen.width - panel.WidthPixels &&
                point.y >= 0 && point.y < Screen.height;
            if (mouse.rightButton.wasPressedThisFrame) rotating = overScene;
            if (!mouse.rightButton.isPressed) rotating = false;
            orbit.Move(rotating ? mouse.delta.ReadValue() : Vector2.zero,
                overScene ? Mathf.Sign(mouse.scroll.y.ReadValue()) * Mathf.Min(Mathf.Abs(mouse.scroll.y.ReadValue()), 1) : 0,
                panel.WidthPixels);

            bool hit = model.Raycast(view.ScreenPointToRay(point), out RaycastHit contact, 100);
            float pixels = hit ? ScreenRadius(contact.point) : 1;
            panel.ShowCursor(point, pixels, hit && overScene && !rotating);
            if (mouse.leftButton.wasPressedThisFrame) dragging = overScene && !rotating;
            if (dragging && mouse.leftButton.isPressed && overScene && !rotating)
            {
                if (previousPoint.HasValue)
                {
                    Vector2 from = previousPoint.Value;
                    float length = Vector2.Distance(from, point);
                    int count = Mathf.CeilToInt(length / Mathf.Max(1, pixels * 0.45f));
                    for (int i = 1; i <= count; i++) Stamp(Vector2.Lerp(from, point, (float)i / count));
                }
                else Stamp(point);
                previousPoint = point;
            }
            else previousPoint = null;
            if (!mouse.leftButton.isPressed || rotating) EndStroke();
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.ctrlKey.isPressed && !dragging)
            {
                if (keyboard.zKey.wasPressedThisFrame)
                {
                    if (keyboard.shiftKey.isPressed) paint.Redo(); else paint.Undo();
                }
                if (keyboard.yKey.wasPressedThisFrame) paint.Redo();
                if (keyboard.sKey.wasPressedThisFrame) Save();
            }
            panel.Refresh();
        }

        float ScreenRadius(Vector3 at)
        {
            float radius = panel.Radius * model.transform.lossyScale.x;
            return Vector3.Distance(view.WorldToScreenPoint(at), view.WorldToScreenPoint(at + view.transform.right * radius));
        }

        void Stamp(Vector2 point)
        {
            // Raycast all intermediate samples so an empty interval or a hidden part cannot bridge two hits.
            if (Physics.Raycast(view.ScreenPointToRay(point), out var hit, 100) && hit.collider == model)
                paint.Dab(model.transform.InverseTransformPoint(hit.point), panel.Radius, panel.Pigment, panel.Opacity);
        }

        void EndStroke()
        {
            paint?.FinishStroke();
            previousPoint = null;
            dragging = false;
        }

        void OnApplicationFocus(bool focused) { if (!focused) { EndStroke(); rotating = false; } }

        void Save()
        {
            EndStroke();
            try { PaintFile.Save(PaintFile.DefaultPath, paint); panel.Status("Работа сохранена"); }
            catch (Exception e) { panel.Status("Ошибка сохранения: " + e.Message); }
        }

        void Load()
        {
            EndStroke();
            try { PaintFile.Load(PaintFile.DefaultPath, paint); panel.Status("Работа загружена"); }
            catch (System.IO.FileNotFoundException) { panel.Status("Сначала сохрани работу"); }
            catch (Exception e) { panel.Status("Ошибка загрузки: " + e.Message); }
        }

        void OnDestroy()
        {
            paint?.Dispose();
            if (display != null) Destroy(display);
            if (clay != null) Destroy(clay);
            if (stand != null) Destroy(stand);
            if (trim != null) Destroy(trim);
            if (settings != null) Destroy(settings);
        }
    }
}
