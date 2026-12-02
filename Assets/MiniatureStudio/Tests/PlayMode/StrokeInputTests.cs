using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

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
                yield return Send(mouse, end, false);
                Assert.That(surface.CanUndo, Is.True, $"Mouse {mouse.position.ReadValue()}, centre {centre}, screen {Screen.width} x {Screen.height}, active {Mouse.current == mouse}, hit {model.Raycast(camera.ScreenPointToRay(centre), out _, 100)}");
                var result = surface.ReadPixels();
                try
                {
                    for (int i = 0; i <= 20; i++)
                    {
                        var ray = camera.ScreenPointToRay(Vector2.Lerp(start, end, i / 20f));
                        Assert.That(model.Raycast(ray, out var hit, 100), Is.True);
                        var color = result.GetPixelBilinear(hit.textureCoord.x, hit.textureCoord.y);
                        Assert.That(color.r - color.g, Is.GreaterThan(0.1f), "Gap in fast stroke, sample " + i);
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

        static IEnumerator Send(Mouse mouse, Vector2 position, bool pressed)
        {
            var state = new MouseState { position = position }.WithButton(MouseButton.Left, pressed);
            InputSystem.QueueStateEvent(mouse, state);
            yield return null;
            yield return null;
        }
    }
}
