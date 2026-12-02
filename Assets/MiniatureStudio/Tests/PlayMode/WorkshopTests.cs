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
            workshop.SelectModel(StudioModel.Sphere);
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

        [UnityTest]
        public IEnumerator ShieldReliefSoftnessAndModelIsolation()
        {
            yield return SceneManager.LoadSceneAsync("SampleScene");
            yield return null;
            var workshop = Object.FindAnyObjectByType<Workshop>();
            var paint = workshop.Surface;
            Assert.That(paint.Model, Is.EqualTo(StudioModel.Shield));
            var model = GameObject.Find("Compass shield").GetComponent<MeshCollider>();

            RaycastHit Hit(float x, float y, bool back = false)
            {
                var origin = model.transform.TransformPoint(new Vector3(x, y, back ? 2 : -2));
                var direction = model.transform.TransformDirection(back ? Vector3.back : Vector3.forward);
                Assert.That(model.Raycast(new Ray(origin, direction), out var hit, 10), Is.True);
                return hit;
            }

            var emblem = Hit(0, .003f);
            var border = Hit(.333f, 0);
            var groove = Hit(.306f, 0);
            Assert.That(emblem.point.z, Is.LessThan(groove.point.z - .08f));
            Assert.That(border.point.z, Is.LessThan(groove.point.z - .015f));
            var opposite = Hit(.333f, 0, true);
            var ground = Pixel(paint, opposite.textureCoord);
            void Stamp(RaycastHit hit, float radius, float opacity, float softness)
            {
                paint.Dab(model.transform.InverseTransformPoint(hit.point), radius, Color.red, opacity,
                    softness, model.transform.InverseTransformDirection(hit.normal));
            }
            foreach (var hit in new[] { emblem, groove, border })
            {
                Stamp(hit, .14f, 1, .2f);
                paint.FinishStroke();
                Assert.That(Pixel(paint, hit.textureCoord).g, Is.LessThan(15));
            }
            Assert.That(Pixel(paint, opposite.textureCoord), Is.EqualTo(ground), "Bleed to back face");

            var field = Hit(0, .30f);
            var edge = Hit(.036f, .30f);
            Stamp(field, .05f, 1, 0);
            paint.FinishStroke();
            var hard = Pixel(paint, edge.textureCoord);
            paint.Undo();
            Stamp(field, .05f, 1, 1);
            paint.FinishStroke();
            var soft = Pixel(paint, edge.textureCoord);
            Assert.That(soft.g, Is.GreaterThan(hard.g + 25));
            paint.Undo();
            Stamp(field, .05f, .42f, .2f);
            var single = Pixel(paint, field.textureCoord);
            Stamp(field, .05f, .42f, .2f);
            var retraced = Pixel(paint, field.textureCoord);
            Assert.That(retraced.g, Is.LessThan(single.g - 8), "Retracing within one stroke");
            paint.FinishStroke();
            Stamp(field, .05f, .42f, .2f);
            paint.FinishStroke();
            var twice = Pixel(paint, field.textureCoord);
            Assert.That(twice.g, Is.LessThan(retraced.g - 4), "New glaze");

            var path = Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".mspaint");
            try
            {
                PaintFile.Save(path, paint);
                workshop.SelectModel(StudioModel.Sphere);
                Assert.That(workshop.Surface.CanUndo, Is.False);
                Assert.Throws<InvalidDataException>(() => PaintFile.Load(path, workshop.Surface));
                workshop.SelectModel(StudioModel.Shield);
                Assert.That(workshop.Surface.CanUndo, Is.True);
                Assert.That(Pixel(workshop.Surface, field.textureCoord), Is.EqualTo(twice));
                paint.Clear();
                PaintFile.Load(path, paint);
                Assert.That(Mathf.Abs(Pixel(paint, field.textureCoord).g - twice.g), Is.LessThanOrEqualTo(2));
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        [UnityTest]
        public IEnumerator RepeatedJadeAndCrossingPaletteColours()
        {
            yield return SceneManager.LoadSceneAsync("SampleScene");
            yield return null;
            var surface = Object.FindAnyObjectByType<Workshop>().Surface;
            var mesh = GameObject.Find("Compass shield").GetComponent<MeshFilter>().sharedMesh;
            var uv = new Vector2(.31f, .78f);
            var position = SurfacePosition(mesh, uv);
            Color32 jade = new(103, 153, 143, 255);
            Color32 terracotta = new(189, 83, 61, 255);
            Color32 sand = new(236, 214, 154, 255);
            Color32 azure = new(88, 140, 174, 255);
            Color32 Coat(Color color, float amount)
            {
                surface.Dab(position, .04f, color, amount);
                surface.FinishStroke();
                return Pixel(surface, uv);
            }
            var one = Coat(jade, .2f);
            for (int i = 1; i < 10; i++) Coat(jade, .2f);
            var ten = Pixel(surface, uv);
            Assert.That(one.r - ten.r, Is.GreaterThan(25), "One versus ten separate jade coats");
            Coat(terracotta, 1);
            var orange = Coat(sand, .5f);
            Assert.That(orange.g, Is.InRange((int)terracotta.g + 15, (int)sand.g - 15));
            Assert.That((int)orange.r, Is.GreaterThan((int)orange.g + 25));
            Coat(azure, 1);
            var green = Coat(sand, .5f);
            Assert.That(green.g, Is.GreaterThan(green.r + 4), "Blue and yellow mix toward green");
            Assert.That(green.g, Is.GreaterThan(green.b + 4));
            Debug.Log($"Shield pigment samples: jade x1 {one}, jade x10 {ten}, terracotta with sand {orange}, azure with sand {green}");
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
