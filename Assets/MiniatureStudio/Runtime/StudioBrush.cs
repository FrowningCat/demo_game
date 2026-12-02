using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniatureStudio
{
    internal enum BrushShape { Round, Flat, Liner }

    internal sealed class StudioBrush : IDisposable
    {
        readonly GameObject tool;
        readonly MeshFilter filter;
        readonly Mesh[] heads;
        readonly Material pigment, hair, metal, lacquer;

        public StudioBrush(Transform parent, Material template)
        {
            tool = new GameObject("Studio paintbrush");
            tool.transform.SetParent(parent, false);
            filter = tool.AddComponent<MeshFilter>();
            var renderer = tool.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            pigment = Finish(template, Color.white, .34f);
            hair = Finish(template, new Color32(165, 104, 57, 255), .32f);
            metal = Finish(template, new Color32(211, 191, 157, 255), .78f);
            lacquer = Finish(template, new Color32(40, 83, 91, 255), .52f);
            renderer.sharedMaterials = new[] { pigment, hair, metal, lacquer };
            heads = new[] { Build(BrushShape.Round), Build(BrushShape.Flat), Build(BrushShape.Liner) };
            tool.SetActive(false);
        }

        static Material Finish(Material template, Color color, float smoothness)
        {
            var material = new Material(template);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        // Model the profile from the painted toe, through the crimped ferrule, to the handle end.
        static Mesh Build(BrushShape shape)
        {
            const int sides = 24;
            bool flat = shape == BrushShape.Flat, fine = shape == BrushShape.Liner;
            float belly = flat ? .96f : fine ? .30f : .65f;
            float length = fine ? 3f : 2f;
            var vertices = new List<Vector3>();
            var triangles = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            void Ring(float height, float width, float depth, int finish)
            {
                int start = vertices.Count;
                for (int i = 0; i < sides; i++)
                {
                    float angle = 2 * Mathf.PI * i / sides;
                    vertices.Add(new Vector3(width * Mathf.Cos(angle), height, depth * Mathf.Sin(angle)));
                    if (start == 0) continue;
                    int a = start + i, b = start + (i + 1) % sides;
                    triangles[finish].AddRange(new[] { a - sides, a, b, a - sides, b, b - sides });
                }
            }
            float depth = flat ? .27f : belly;
            Ring(0, flat ? belly * .94f : .025f, .025f, 0);
            Ring(length * .19f, flat ? belly : belly * .42f, depth * .46f, 0);
            Ring(length * .49f, belly, depth, 1);
            Ring(length, belly * .86f, depth * .92f, 1);
            Ring(length + .04f, belly * .94f, depth, 2);
            Ring(length + .22f, belly * .94f, depth, 2);
            Ring(length + .30f, belly * .86f, depth * .94f, 2);
            Ring(length + 1.65f, .42f, .42f, 2);
            Ring(length + 1.76f, .46f, .46f, 2);
            Ring(length + 1.88f, .46f, .46f, 2);
            Ring(length + 2.4f, .48f, .48f, 3);
            Ring(length + 4f, .52f, .52f, 3);
            Ring(length + 10f, .22f, .22f, 3);
            Ring(length + 10.4f, .015f, .015f, 3);
            var mesh = new Mesh { name = shape + " paintbrush" };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            return mesh;
        }

        public static Vector3 WidthAxis(Transform camera, Vector3 normal)
        {
            var width = Vector3.ProjectOnPlane(camera.right * .8f - camera.up * .6f, normal);
            if (width.sqrMagnitude < .01f) width = Vector3.ProjectOnPlane(camera.forward, normal);
            return width.normalized;
        }

        public void Show(RaycastHit hit, Transform camera, BrushShape shape, float worldRadius, Color color, bool pressed)
        {
            var width = WidthAxis(camera, hit.normal);
            var along = Vector3.Cross(width, hit.normal);
            if (Vector3.Dot(along, camera.up) < 0) along = -along;
            var handle = (hit.normal * (pressed ? .85f : 1.15f) + along).normalized;
            var rotation = Quaternion.LookRotation(Vector3.Cross(width, handle), handle);
            tool.transform.SetPositionAndRotation(hit.point + hit.normal * (pressed ? .001f : worldRadius * .16f), rotation);
            tool.transform.localScale = new Vector3(worldRadius, Mathf.Clamp(worldRadius, .055f, .095f), worldRadius);
            filter.sharedMesh = heads[(int)shape];
            pigment.SetColor("_BaseColor", color);
            if (!tool.activeSelf) tool.SetActive(true);
        }

        public void Hide() { if (tool != null && tool.activeSelf) tool.SetActive(false); }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(tool);
            foreach (var mesh in heads) UnityEngine.Object.Destroy(mesh);
            foreach (var material in new[] { pigment, hair, metal, lacquer }) UnityEngine.Object.Destroy(material);
        }
    }
}
