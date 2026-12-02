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
        MeshCollider model, sphereCollider, shieldCollider;
        Mesh shieldMesh;
        PaintSurface spherePaint, shieldPaint;
        PaintSurface paint;
        WorkshopPanel panel;
        StudioBrush brush;
        bool cursorHidden;
        Material clay, stand, trim;
        PanelSettings settings;
        GameObject display;
        const float StampSpacing = 0.45f; // In projected brush radii.
        float spacingRemainder;
        Vector2? previousPoint;
        bool dragging, rotating;
        public PaintSurface Surface => paint;

        void Start()
        {
            view = GetComponent<Camera>();
            orbit = new StudioCamera(view);
            display = new GameObject("Studio display");
            brush = new StudioBrush(display.transform, surfaceTemplate);
            var key = RenderSettings.sun ?? FindAnyObjectByType<Light>();
            if (key != null)
            {
                key.transform.rotation = Quaternion.Euler(38, 38, 0);
                key.color = new Color(1f, .97f, .93f);
                key.intensity = 1.18f;
            }
            var fill = new GameObject("Studio fill").AddComponent<Light>();
            fill.transform.SetParent(display.transform);
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(12, -65, 0);
            fill.color = new Color(.90f, .95f, 1f);
            fill.intensity = .48f;
            fill.shadows = LightShadows.None;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.55f, .57f, .60f);
            RenderSettings.ambientEquatorColor = new Color(.43f, .43f, .43f);
            RenderSettings.ambientGroundColor = new Color(.32f, .30f, .28f);
            var sphere = Part(PrimitiveType.Sphere, "Painting sphere", Vector3.zero, Vector3.one * 1.8f);
            var mesh = sphere.GetComponent<MeshFilter>().sharedMesh;
            sphere.GetComponent<Collider>().enabled = false;
            sphereCollider = sphere.AddComponent<MeshCollider>();
            sphereCollider.sharedMesh = mesh;
            spherePaint = new PaintSurface(mesh);
            shieldMesh = ShieldMesh.Create();
            var shield = new GameObject("Compass shield");
            shield.transform.SetParent(display.transform, false);
            shield.transform.localScale = Vector3.one * 1.8f;
            shield.AddComponent<MeshFilter>().sharedMesh = shieldMesh;
            shieldCollider = shield.AddComponent<MeshCollider>();
            shieldCollider.sharedMesh = shieldMesh;
            shieldPaint = new PaintSurface(shieldMesh, StudioModel.Shield);
            clay = MaterialFor(Color.white, 0.34f);
            shield.AddComponent<MeshRenderer>().sharedMaterial = clay;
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
            panel = new WorkshopPanel(document.rootVisualElement, shieldPaint, SelectModel, Save, Load);
            SelectModel(StudioModel.Shield);
            Resize();
            orbit.Move(Vector2.zero, 0, panel.WidthPixels);
        }

        public void SelectModel(StudioModel selection)
        {
            EndStroke();
            bool shield = selection == StudioModel.Shield;
            sphereCollider.gameObject.SetActive(!shield);
            shieldCollider.gameObject.SetActive(shield);
            model = shield ? shieldCollider : sphereCollider;
            paint = shield ? shieldPaint : spherePaint;
            clay.SetTexture("_BaseMap", paint.Texture);
            panel.SetSurface(paint);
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
            if (mouse == null) { HideBrush(); return; }
            var point = mouse.position.ReadValue();
            bool overScene = point.x >= 0 && point.x < Screen.width - panel.WidthPixels &&
                point.y >= 0 && point.y < Screen.height;
            if (mouse.rightButton.wasPressedThisFrame) rotating = overScene;
            if (!mouse.rightButton.isPressed) rotating = false;
            orbit.Move(rotating ? mouse.delta.ReadValue() : Vector2.zero,
                overScene ? Mathf.Sign(mouse.scroll.y.ReadValue()) * Mathf.Min(Mathf.Abs(mouse.scroll.y.ReadValue()), 1) : 0,
                panel.WidthPixels);

            bool hit = Physics.Raycast(view.ScreenPointToRay(point), out RaycastHit contact, 100) && contact.collider == model;
            float pixels = hit ? ScreenRadius(contact.point) : 1;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.iKey.wasPressedThisFrame && !dragging)
                panel.SetSampling(!panel.Sampling);
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && panel.Sampling)
                panel.SetSampling(false);
            if (mouse.leftButton.wasPressedThisFrame)
            {
                dragging = overScene && !rotating && !panel.Sampling;
                if (panel.Sampling && overScene && !rotating && hit)
                    panel.UseSample(paint.SampleColor(contact.textureCoord));
            }
            if (dragging && (mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame) && overScene && !rotating)
            {
                SamplePath(point, hit ? pixels : ScreenRadius(model.transform.position));
            }
            else previousPoint = null;
            if (!mouse.leftButton.isPressed || rotating) EndStroke();
            bool hovering = hit && overScene && !rotating && (Application.isFocused || Application.isBatchMode);
            panel.ShowCursor(point, pixels, hovering && panel.Sampling);
            if (hovering && !panel.Sampling)
            {
                brush.Show(contact, view.transform, panel.Shape, panel.Radius * model.transform.lossyScale.x,
                    panel.Pigment, dragging);
                if (UnityEngine.Cursor.visible) { UnityEngine.Cursor.visible = false; cursorHidden = true; }
            }
            else HideBrush();
            if (keyboard != null && keyboard.ctrlKey.isPressed && !dragging)
            {
                if (keyboard.zKey.wasPressedThisFrame)
                {
                    if (keyboard.shiftKey.isPressed) paint.Redo(); else paint.Undo();
                }
                if (keyboard.yKey.wasPressedThisFrame) paint.Redo();
                if (keyboard.sKey.wasPressedThisFrame) Save();
            }
            paint.ApplyStroke();
            panel.Refresh();
        }

        float ScreenRadius(Vector3 at)
        {
            float radius = EffectiveRadius * model.transform.lossyScale.x;
            return Vector3.Distance(view.WorldToScreenPoint(at), view.WorldToScreenPoint(at + view.transform.right * radius));
        }

        void SamplePath(Vector2 point, float radiusPixels)
        {
            if (previousPoint.HasValue)
            {
                Vector2 from = previousPoint.Value;
                float steps = Vector2.Distance(from, point) / Mathf.Max(.5f, radiusPixels * StampSpacing);
                float total = steps + spacingRemainder;
                int count = Mathf.FloorToInt(total);
                for (int i = 1; i <= count; i++)
                    Stamp(Vector2.Lerp(from, point, (i - spacingRemainder) / steps));
                spacingRemainder = total - count;
            }
            else
            {
                Stamp(point);
                spacingRemainder = 0;
            }
            previousPoint = point;
        }

        void Stamp(Vector2 point)
        {
            // Raycast all intermediate samples so an empty interval or a hidden part cannot bridge two hits.
            if (Physics.Raycast(view.ScreenPointToRay(point), out var hit, 100) && hit.collider == model)
            {
                panel.RememberPigment();
                var width = StudioBrush.WidthAxis(view.transform, hit.normal);
                paint.Stamp(model.transform.InverseTransformPoint(hit.point), EffectiveRadius, panel.Pigment,
                    panel.DepositPerStamp, panel.Softness, model.transform.InverseTransformDirection(hit.normal),
                    panel.Shape == BrushShape.Flat, model.transform.InverseTransformDirection(width));
            }
        }

        void EndStroke()
        {
            paint?.FinishStroke();
            previousPoint = null;
            dragging = false;
        }

        float EffectiveRadius => panel.Radius * (panel.Shape == BrushShape.Liner ? .32f : 1f);

        void HideBrush()
        {
            brush?.Hide();
            if (cursorHidden) { UnityEngine.Cursor.visible = true; cursorHidden = false; }
        }

        void OnDisable() => HideBrush();
        void OnApplicationFocus(bool focused) { if (!focused) { EndStroke(); rotating = false; HideBrush(); } }

        void Save()
        {
            EndStroke();
            try { PaintFile.Save(PaintFile.PathFor(paint.Model), paint); panel.Status("Работа сохранена"); }
            catch (Exception e) { panel.Status("Ошибка сохранения: " + e.Message); }
        }

        void Load()
        {
            EndStroke();
            try { PaintFile.Load(PaintFile.PathFor(paint.Model), paint); panel.Status("Работа загружена"); }
            catch (System.IO.FileNotFoundException) { panel.Status("Сначала сохрани работу"); }
            catch (Exception e) { panel.Status("Ошибка загрузки: " + e.Message); }
        }

        void OnDestroy()
        {
            panel?.Dispose();
            brush?.Dispose();
            spherePaint?.Dispose();
            shieldPaint?.Dispose();
            if (shieldMesh != null) Destroy(shieldMesh);
            if (display != null) Destroy(display);
            if (clay != null) Destroy(clay);
            if (stand != null) Destroy(stand);
            if (trim != null) Destroy(trim);
            if (settings != null) Destroy(settings);
        }
    }
}
