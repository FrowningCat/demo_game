using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MiniatureStudio.Tests
{
    public class WorkshopTests
    {
        [UnityTest]
        public IEnumerator BrushCrossesSphereSeamAndSurvivesHistoryAndDisk()
        {
            yield return SceneManager.LoadSceneAsync("SampleScene");
            yield return null;
            var workshop = Object.FindAnyObjectByType<Workshop>();
            Assert.That(workshop, Is.Not.Null);
            var paint = workshop.Surface;
            Assert.That(paint, Is.Not.Null);
            var model = GameObject.Find("Painting sphere").GetComponent<MeshFilter>().sharedMesh;
            Vector2 uv = new Vector2(0.003f, 0.36f);
            var point = SurfacePosition(model, uv);
            var initial = Pixel(paint, uv);
            paint.Dab(point, 0.055f, Color.red, 1);
            paint.FinishStroke();
            var painted = Pixel(paint, uv);
            Assert.That(painted.r, Is.GreaterThan(220));
            Assert.That(painted.g, Is.LessThan(30));
            Assert.That(Pixel(paint, new Vector2(0.997f, uv.y)), Is.EqualTo(painted), "Other edge of UV seam");
            Assert.That(Pixel(paint, new Vector2(0.5f, uv.y)), Is.EqualTo(initial), "Opposite hemisphere");
            paint.Undo();
            Assert.That(Pixel(paint, uv), Is.EqualTo(initial));
            paint.Redo();
            Assert.That(Pixel(paint, uv), Is.EqualTo(painted));

            var path = Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".mspaint");
            try
            {
                PaintFile.Save(path, paint);
                PaintFile.Save(path, paint);
                paint.Clear();
                Assert.That(Pixel(paint, uv), Is.EqualTo(initial));
                PaintFile.Load(path, paint);
                var restored = Pixel(paint, uv);
                Assert.That(Mathf.Abs(restored.r - painted.r) + Mathf.Abs(restored.g - painted.g), Is.LessThanOrEqualTo(2));
                Assert.That(paint.CanUndo || paint.CanRedo, Is.False);
                File.WriteAllBytes(path, new byte[32]);
                Assert.Throws<InvalidDataException>(() => PaintFile.Load(path, paint));
                Assert.That(Pixel(paint, uv), Is.EqualTo(restored));
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        static Color32 Pixel(PaintSurface paint, Vector2 uv)
        {
            var image = paint.ReadPixels();
            try { return image.GetPixel((int)(uv.x * image.width), (int)(uv.y * image.height)); }
            finally { Object.Destroy(image); }
        }

        static Vector3 SurfacePosition(Mesh mesh, Vector2 target)
        {
            var uv = mesh.uv;
            var indices = mesh.triangles;
            var positions = mesh.vertices;
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                Vector2 ab = uv[b] - uv[a], ac = uv[c] - uv[a], ap = target - uv[a];
                float det = ab.x * ac.y - ab.y * ac.x;
                if (Mathf.Abs(det) < 1e-8f) continue;
                float u = (ap.x * ac.y - ap.y * ac.x) / det;
                float v = (ab.x * ap.y - ab.y * ap.x) / det;
                if (u >= 0 && v >= 0 && u + v <= 1)
                    return positions[a] + u * (positions[b] - positions[a]) + v * (positions[c] - positions[a]);
            }
            throw new AssertionException("Sample UV lies outside the mesh.");
        }
    }
}
