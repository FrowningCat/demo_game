using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace MiniatureStudio.Tests
{
    public class StrokeInputTests
    {
        [UnityTest]
        public IEnumerator FastDragPaintsEverySampleAndUndoesAsOneStroke()
        {
            yield return SceneManager.LoadSceneAsync("SampleScene");
            yield return null;
            var workshop = Object.FindAnyObjectByType<Workshop>();
            workshop.SelectModel(StudioModel.Sphere);
            var surface = workshop.Surface;
            var model = GameObject.Find("Painting sphere").GetComponent<MeshCollider>();
            var camera = Camera.main;
            var centre = (Vector2)camera.WorldToScreenPoint(model.transform.position);
            float travel = Vector2.Distance(centre, camera.WorldToScreenPoint(model.transform.position + camera.transform.right * 0.53f));
            var start = centre - Vector2.right * travel;
            var end = centre + Vector2.right * travel;
            var settings = InputSystem.settings;
            var oldFocus = settings.backgroundBehavior;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            var oldRouting = settings.editorInputBehaviorInPlayMode;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            var mouse = InputSystem.AddDevice<Mouse>();
            var original = surface.ReadPixels();
            try
            {
                yield return Send(mouse, start, false);
                yield return Send(mouse, start, true);
                yield return Send(mouse, end, true);
                var firstPass = CentrePixel(surface, camera, model, centre);
                // Keep LMB held. Revisiting the same place adds paint, even before a new undo entry.
                for (int pass = 2; pass <= 10; pass++)
                    yield return Send(mouse, pass % 2 == 0 ? start : end, true);
                var tenthPass = CentrePixel(surface, camera, model, centre);
                Assert.That(firstPass.g - tenthPass.g, Is.GreaterThan(14), "Repeated drag at default flow");
                yield return Send(mouse, start, false);
                Assert.That(surface.CanUndo, Is.True, $"Mouse {mouse.position.ReadValue()}, centre {centre}, screen {Screen.width} x {Screen.height}, active {Mouse.current == mouse}, hit {model.Raycast(camera.ScreenPointToRay(centre), out _, 100)}");
                var result = surface.ReadPixels();
                try
                {
                    for (int i = 0; i <= 20; i++)
                    {
                        var ray = camera.ScreenPointToRay(Vector2.Lerp(start, end, i / 20f));
                        Assert.That(model.Raycast(ray, out var hit, 100), Is.True);
                        var color = result.GetPixelBilinear(hit.textureCoord.x, hit.textureCoord.y);
                        Assert.That(color.r - color.g, Is.GreaterThan(0.035f), "Gap in fast stroke, sample " + i);
                    }
                }
                finally { Object.Destroy(result); }
                string artifacts = System.Environment.GetEnvironmentVariable("MINIATURE_QA_ARTIFACTS");
                if (!string.IsNullOrEmpty(artifacts))
                {
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(artifacts, "Workshop.png"));
                    yield return null;
                    yield return null;
                }
                var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
                var picker = root.Q<Foldout>("custom-colour");
                picker.value = true;
                var hue = root.Q<SliderInt>("palette-hue");
                hue.value = 127;
                var chip = root.Q<VisualElement>("current-pigment");
                Color32 custom = chip.style.backgroundColor.value;
                Assert.That(custom.g, Is.GreaterThan(custom.r));
                picker.value = false;

                Assert.That(model.Raycast(camera.ScreenPointToRay(centre), out var sampleHit, 100), Is.True);
                var painted = surface.ReadPixels();
                Color32 sampled;
                try
                {
                    var uv = sampleHit.textureCoord;
                    sampled = painted.GetPixel((int)(uv.x * painted.width), (int)(uv.y * painted.height));
                }
                finally { Object.Destroy(painted); }
                var dropper = root.Q<Button>("eyedropper");
                using (var submit = NavigationSubmitEvent.GetPooled())
                {
                    submit.target = dropper;
                    dropper.SendEvent(submit);
                }
                yield return null;
                Assert.That(dropper.ClassListContains("primary"), Is.True);
                var miss = new Vector2(2, Screen.height - 2);
                yield return Send(mouse, miss, true);
                yield return Send(mouse, miss, false);
                Assert.That(dropper.ClassListContains("primary"), Is.True, "Picking the background must keep the tool active.");
                yield return Send(mouse, centre, true);
                yield return Send(mouse, centre, false);
                Assert.That(dropper.ClassListContains("primary"), Is.False);
                Assert.That((Color32)chip.style.backgroundColor.value, Is.EqualTo(sampled));
                Assert.That(surface.SampleColor(sampleHit.textureCoord), Is.EqualTo(sampled));
                var next = centre + Vector2.up * travel * .55f;
                Assert.That(model.Raycast(camera.ScreenPointToRay(next), out var nextHit, 100), Is.True);
                Color32 ground = surface.SampleColor(nextHit.textureCoord);
                yield return Send(mouse, next, true);
                yield return Send(mouse, next, false);
                var deposit = surface.SampleColor(nextHit.textureCoord);
                Assert.That(deposit.g, Is.LessThan(ground.g), "Next gesture must paint with the sampled terracotta.");
                surface.Undo();
                Assert.That(surface.SampleColor(nextHit.textureCoord), Is.EqualTo(ground));
                surface.Undo();
                Assert.That(surface.CanUndo, Is.False);
                var restored = surface.ReadPixels();
                try { CollectionAssert.AreEqual(original.GetRawTextureData(), restored.GetRawTextureData()); }
                finally { Object.Destroy(restored); }
            }
            finally
            {
                Object.Destroy(original);
                InputSystem.RemoveDevice(mouse);
                settings.backgroundBehavior = oldFocus;
#if UNITY_EDITOR
                settings.editorInputBehaviorInPlayMode = oldRouting;
#endif
            }
        }

        static Color32 CentrePixel(PaintSurface surface, Camera camera, MeshCollider model, Vector2 centre)
        {
            Assert.That(model.Raycast(camera.ScreenPointToRay(centre), out var hit, 100), Is.True);
            var image = surface.ReadPixels();
            try { return image.GetPixelBilinear(hit.textureCoord.x, hit.textureCoord.y); }
            finally { Object.Destroy(image); }
        }

        static IEnumerator Send(Mouse mouse, Vector2 position, bool pressed)
        {
            var state = new MouseState { position = position }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, pressed);
            InputSystem.QueueStateEvent(mouse, state);
            yield return null;
            yield return null;
        }
    }
}
