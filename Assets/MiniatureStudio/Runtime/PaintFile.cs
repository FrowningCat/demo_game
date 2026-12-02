using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace MiniatureStudio
{
    public enum StudioModel { Sphere, Shield }

    public static class PaintFile
    {
        // The header identifies both the layout revision and the built-in model.
        static string Signature(StudioModel model) => model == StudioModel.Shield ? "MS01SHD1" : "MS01SPH1";
        const int MaxBytes = 6 * 1024 * 1024;
        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "workshop.mspaint");

        public static string PathFor(StudioModel model) => model == StudioModel.Shield
            ? Path.Combine(Application.persistentDataPath, "shield.mspaint") : DefaultPath;

        public static void Save(string path, PaintSurface surface)
        {
            var image = surface.ReadPixels();
            byte[] png;
            try { png = image.EncodeToPNG(); }
            finally { UnityEngine.Object.Destroy(image); }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new BinaryWriter(stream))
                {
                    writer.Write(Encoding.ASCII.GetBytes(Signature(surface.Model)));
                    writer.Write(png.Length);
                    writer.Write(png);
                    stream.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        public static void Load(string path, PaintSurface target)
        {
            using var stream = File.OpenRead(path);
            using var reader = new BinaryReader(stream);
            string expected = Signature(target.Model);
            string signature = Encoding.ASCII.GetString(reader.ReadBytes(expected.Length));
            if (signature != expected) throw new InvalidDataException("Неизвестный формат или модель.");
            int size = reader.ReadInt32();
            if (size < 33 || size > MaxBytes || size != stream.Length - stream.Position)
                throw new InvalidDataException("Неверная длина изображения.");
            byte[] png = reader.ReadBytes(size);
            byte[] prefix = { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82 };
            for (int i = 0; i < prefix.Length; ++i)
                if (png[i] != prefix[i]) throw new InvalidDataException("Повреждён заголовок PNG.");
            if (ReadDimension(png, 16) != PaintSurface.Resolution || ReadDimension(png, 20) != PaintSurface.Resolution)
                throw new InvalidDataException("Неподдерживаемый размер поверхности.");
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!image.LoadImage(png)) throw new InvalidDataException("Повреждено изображение.");
                target.LoadImage(image);
            }
            finally { UnityEngine.Object.Destroy(image); }
        }

        static uint ReadDimension(byte[] bytes, int i) =>
            ((uint)bytes[i] << 24) | ((uint)bytes[i + 1] << 16) | ((uint)bytes[i + 2] << 8) | bytes[i + 3];
    }
}
