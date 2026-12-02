using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniatureStudio
{
    public sealed class PaintSurface : IDisposable
    {
        public const int Resolution = 1024;
        public static readonly Color Ground = new Color32(170, 172, 177, 255);
        const int HistoryLimit = 12;
        readonly List<RenderTexture> undo = new();
        readonly List<RenderTexture> redo = new();
        readonly Mesh mesh;
        readonly Material stamp;
        readonly CommandBuffer commands = new() { name = "Miniature brush" };
        readonly MaterialPropertyBlock properties = new();
        RenderTexture before;
        public RenderTexture Texture { get; }
        public bool CanUndo => undo.Count > 0;
        public bool CanRedo => redo.Count > 0;

        public PaintSurface(Mesh mesh)
        {
            this.mesh = mesh;
            stamp = new Material(Resources.Load<Shader>("SurfaceStamp"));
            Texture = new RenderTexture(Resolution, Resolution, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB) { name = "Paint", wrapMode = TextureWrapMode.Clamp };
            Texture.Create();
            FillGround();
        }

        public void Dab(Vector3 localPoint, float radius, Color pigment, float opacity)
        {
            if (radius <= 0 || opacity <= 0) return;
            before ??= Snapshot();
            var color = QualitySettings.activeColorSpace == ColorSpace.Linear ? pigment.linear : pigment;
            color.a = Mathf.Clamp01(opacity);
            properties.SetVector("_Centre", localPoint);
            properties.SetFloat("_Radius", radius);
            properties.SetVector("_Pigment", color);
            commands.Clear();
            commands.SetRenderTarget(Texture, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
            commands.DrawMesh(mesh, Matrix4x4.identity, stamp, 0, 0, properties);
            Graphics.ExecuteCommandBuffer(commands);
        }

        public void FinishStroke()
        {
            if (before == null) return;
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
            Release(Texture);
            commands.Release();
            UnityEngine.Object.Destroy(stamp);
        }
    }
}
