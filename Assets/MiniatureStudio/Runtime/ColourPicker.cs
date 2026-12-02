using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace MiniatureStudio
{
    internal sealed class ColourPicker : IDisposable
    {
        readonly VisualElement square, marker;
        readonly SliderInt hue;
        readonly Texture2D gradient, spectrum;
        readonly Action<Color> changed;
        float saturation, brightness;
        int hueDegrees;

        public ColourPicker(VisualElement parent, Action<Color> changed)
        {
            this.changed = changed;
            square = new VisualElement { name = "colour-square", tooltip = "По горизонтали — насыщенность, по вертикали — яркость" };
            parent.Add(square);
            marker = new VisualElement { name = "colour-marker", pickingMode = PickingMode.Ignore };
            square.Add(marker);
            gradient = MakeTexture(32, 32);
            spectrum = MakeTexture(128, 1);
            for (int x = 0; x < spectrum.width; x++)
                spectrum.SetPixel(x, 0, Color.HSVToRGB(x / (spectrum.width - 1f), 1, 1));
            spectrum.Apply();
            square.style.backgroundImage = gradient;
            hue = new SliderInt(0, 359) { name = "palette-hue", tooltip = "Оттенок" };
            parent.Add(hue);
            hue.Q(className: "unity-base-slider__tracker").style.backgroundImage = spectrum;
            hue.RegisterValueChangedCallback(evt =>
            {
                hueDegrees = evt.newValue;
                UpdateGradient();
                this.changed(Color.HSVToRGB(hueDegrees / 360f, saturation, brightness));
            });
            square.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                square.CapturePointer(evt.pointerId);
                Pick(evt.localPosition);
                evt.StopPropagation();
            });
            square.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (square.HasPointerCapture(evt.pointerId)) Pick(evt.localPosition);
            });
            square.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (square.HasPointerCapture(evt.pointerId))
                    square.ReleasePointer(evt.pointerId);
            });
            UpdateGradient();
        }

        static Texture2D MakeTexture(int width, int height) =>
            new Texture2D(width, height, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        void Pick(Vector2 position)
        {
            var bounds = square.contentRect;
            if (bounds.width <= 0 || bounds.height <= 0) return;
            saturation = Mathf.Clamp01((position.x - bounds.x) / bounds.width);
            brightness = 1 - Mathf.Clamp01((position.y - bounds.y) / bounds.height);
            MoveMarker();
            changed(Color.HSVToRGB(hueDegrees / 360f, saturation, brightness));
        }

        void UpdateGradient()
        {
            for (int y = 0; y < gradient.height; y++)
                for (int x = 0; x < gradient.width; x++)
                    gradient.SetPixel(x, y, Color.HSVToRGB(hueDegrees / 360f,
                        x / (gradient.width - 1f), y / (gradient.height - 1f)));
            gradient.Apply();
        }

        void MoveMarker()
        {
            marker.style.left = Length.Percent(saturation * 100);
            marker.style.top = Length.Percent((1 - brightness) * 100);
        }

        public void SetColor(Color color)
        {
            Color.RGBToHSV(color, out float h, out saturation, out brightness);
            int next = Mathf.RoundToInt(h * 360) % 360;
            if (saturation > .001f && next != hueDegrees)
            {
                hueDegrees = next;
                hue.SetValueWithoutNotify(next);
                UpdateGradient();
            }
            MoveMarker();
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(gradient);
            UnityEngine.Object.Destroy(spectrum);
        }
    }
}
