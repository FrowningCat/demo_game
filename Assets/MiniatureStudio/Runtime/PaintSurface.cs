using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniatureStudio
{
    public sealed class PaintSurface : IDisposable
    {
        public const int Resolution = 1024;
        public static readonly Color Ground = new Color32(166, 162, 155, 255);
        const int HistoryLimit = 12;
        readonly List<RenderTexture> undo = new();
        readonly List<RenderTexture> redo = new();
        readonly Mesh mesh;
        readonly Material stamp;
        readonly RenderTexture coverage;
        bool pending;
        Color strokeColor;
        public StudioModel Model { get; }
        readonly CommandBuffer commands = new() { name = "Miniature brush" };
        readonly MaterialPropertyBlock properties = new();
        RenderTexture before;
        public RenderTexture Texture { get; }
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;

        public PaintSurface(Mesh mesh, StudioModel model = StudioModel.Sphere)
        {
            this.mesh = mesh;
            Model = model;
            stamp = new Material(Resources.Load<Shader>("SurfaceStamp"));
            Texture = new RenderTexture(Resolution, Resolution, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB) { name = "Paint", wrapMode = TextureWrapMode.Clamp };
            Texture.Create();
            coverage = new RenderTexture(Resolution, Resolution, 0, RenderTextureFormat.RHalf,
                RenderTextureReadWrite.Linear) { name = "Stroke coverage", wrapMode = TextureWrapMode.Clamp };
            coverage.Create();
            FillGround();
        }

        public void Dab(Vector3 localPoint, float radius, Color pigment, float opacity,
            float softness = 0.18f, Vector3 localNormal = default)
        {
            Stamp(localPoint, radius, pigment, opacity, softness, localNormal);
            ApplyStroke();
        }

        internal void Stamp(Vector3 localPoint, float radius, Color pigment, float opacity,
            float softness, Vector3 localNormal, bool flat = false, Vector3 widthAxis = default)
        {
            if (radius <= 0 || opacity <= 0) return;
            commands.Clear();
            if (before == null)
            {
                before = Snapshot();
                strokeColor = QualitySettings.activeColorSpace == ColorSpace.Linear ? pigment.linear : pigment;
                commands.SetRenderTarget(coverage);
                commands.ClearRenderTarget(false, true, Color.clear);
            }
            properties.SetVector("_Centre", localPoint);
            properties.SetVector("_HitNormal", localNormal.normalized);
            properties.SetVector("_WidthAxis", widthAxis);
            properties.SetFloat("_Flat", flat ? 1f : 0f);
            properties.SetFloat("_Radius", radius);
            properties.SetFloat("_Softness", Mathf.Clamp01(softness));
            properties.SetFloat("_Opacity", Mathf.Clamp01(opacity));
            commands.SetRenderTarget(coverage, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
            commands.DrawMesh(mesh, Matrix4x4.identity, stamp, 0, 0, properties);
            Graphics.ExecuteCommandBuffer(commands);
            pending = true;
        }

        internal void ApplyStroke()
        {
            if (!pending) return;
            stamp.SetVector("_Pigment", strokeColor);
            stamp.SetTexture("_Coverage", coverage);
            Graphics.Blit(before, Texture, stamp, 1);
            pending = false;
        }

        public void FinishStroke()
        {
            if (before == null) return;
            ApplyStroke();
            ReleaseAll(redo);
            if (undo.Count == HistoryLimit)
            {
                Release(undo[0]);
                undo.RemoveAt(0);
            }
            undo.Add(before);
            before = null;
        }

        public void Clear()
        {
            FinishStroke();
            before = Snapshot();
            FillGround();
            FinishStroke();
        }

        void FillGround()
        {
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = Texture;
                GL.Clear(false, true, QualitySettings.activeColorSpace == ColorSpace.Linear ? Ground.linear : Ground);
            }
            finally { RenderTexture.active = previous; }
        }

        RenderTexture Snapshot()
        {
            var copy = new RenderTexture(Texture.descriptor);
            copy.Create();
            Graphics.CopyTexture(Texture, copy);
            return copy;
        }

        public void Undo() => Restore(undo, redo);
        public void Redo() => Restore(redo, undo);

        void Restore(List<RenderTexture> from, List<RenderTexture> to)
        {
            FinishStroke();
            if (from.Count == 0) return;
            to.Add(Snapshot());
            int last = from.Count - 1;
            Graphics.CopyTexture(from[last], Texture);
            Release(from[last]);
            from.RemoveAt(last);
        }

        public Color32 SampleColor(Vector2 uv)
        {
            ApplyStroke();
            int x = Mathf.Clamp(Mathf.FloorToInt(uv.x * Texture.width), 0, Texture.width - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt(uv.y * Texture.height), 0, Texture.height - 1);
            var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = Texture;
                pixel.ReadPixels(new Rect(x, y, 1, 1), 0, 0, false);
                return pixel.GetPixel(0, 0);
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.Destroy(pixel);
            }
        }

        public Texture2D ReadPixels()
        {
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = Texture;
                var image = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, Resolution, Resolution), 0, 0);
                image.Apply();
                return image;
            }
            finally { RenderTexture.active = previous; }
        }

        public void LoadImage(Texture2D image)
        {
            pending = false;
            Graphics.Blit(image, Texture);
            if (before != null) Release(before);
            before = null;
            ReleaseAll(undo);
            ReleaseAll(redo);
        }

        static void Release(RenderTexture rt)
        {
            rt.Release();
            UnityEngine.Object.Destroy(rt);
        }

        static void ReleaseAll(List<RenderTexture> entries)
        {
            foreach (var item in entries) Release(item);
            entries.Clear();
        }

        public void Dispose()
        {
            ReleaseAll(undo);
            ReleaseAll(redo);
            if (before != null) Release(before);
            Release(coverage);
            Release(Texture);
            commands.Release();
            UnityEngine.Object.Destroy(stamp);
        }
    }
}
