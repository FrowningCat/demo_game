using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace MiniatureStudio
{
    internal sealed class WorkshopPanel
    {
        const float RailWidth = 264;
        PaintSurface surface;
        readonly VisualElement root, rail, cursor, swatches;
        readonly Label pigmentLabel, message;
        readonly Button undo, redo, shieldButton, sphereButton;
        Button selected;
        public float Radius { get; private set; } = 0.045f;
        // Each sample leaves a partial coat even at full flow. Extra passes build on it.
        public float DepositPerStamp { get; private set; } = 0.20f;
        public float Softness { get; private set; } = 0.35f;
        public Color Pigment { get; private set; }
        public float PixelScale { get; set; } = 1;
        public float WidthPixels => RailWidth * PixelScale;

        public WorkshopPanel(VisualElement root, PaintSurface surface, Action<StudioModel> selectModel, Action save, Action load)
        {
            this.root = root;
            this.surface = surface;
            root.pickingMode = PickingMode.Ignore;
            root.styleSheets.Add(Resources.Load<StyleSheet>("Workshop"));
            AddLabel(root, "Miniature Studio", "brand");
            AddLabel(root, "Удерживай ПКМ для вращения   ·   Колесо для приближения", "hint");
            rail = new VisualElement { name = "rail" };
            rail.style.width = RailWidth;
            root.Add(rail);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            rail.Add(scroll);
            var body = scroll.contentContainer;
            body.AddToClassList("body");
            AddLabel(body, "Мастерская", "title");
            AddLabel(body, "Модель", "section");
            var models = Row(body, "actions");
            shieldButton = ActionButton(models, "Щит", () => selectModel(StudioModel.Shield));
            sphereButton = ActionButton(models, "Сфера", () => selectModel(StudioModel.Sphere));
            AddLabel(body, "Цвет кисти", "section");
            swatches = Row(body, "swatches");
            pigmentLabel = new Label();
            string[] colors = { "BD533D", "E79C68", "ECD69A", "BABC80", "67998F", "588CAE", "7377AD", "A87B9F", "F1EDE5", "B6B7BB", "727982", "343944" };
            string[] names = { "Терракота", "Охра", "Песок", "Шалфей", "Нефрит", "Лазурь", "Индиго", "Вереск", "Мел", "Серебро", "Графит", "Уголь" };
            for (int i = 0; i < colors.Length; i++)
            {
                string hex = colors[i], name = names[i];
                ColorUtility.TryParseHtmlString("#" + hex, out var color);
                var swatch = new Button { tooltip = name };
                swatch.AddToClassList("swatch");
                swatch.style.backgroundColor = color;
                swatch.clicked += () => Select(swatch, color, name, hex);
                swatches.Add(swatch);
                if (i == 0) Select(swatch, color, name, hex);
            }
            pigmentLabel.AddToClassList("pigment");
            body.Add(pigmentLabel);
            AddLabel(body, "Кисть", "section");
            SliderControl(body, "Размер", 1, 16, 5, " ед.", v => Radius = v * 0.009f);
            SliderControl(body, "Подача краски", 1, 100, 100, "%", v => DepositPerStamp = 0.20f * v / 100f);
            SliderControl(body, "Мягкость", 0, 100, 35, "%", v => Softness = v / 100f);
            AddLabel(body, "История", "section");
            var history = Row(body, "actions");
            undo = ActionButton(history, "Отменить", () => this.surface.Undo());
            redo = ActionButton(history, "Повторить", () => this.surface.Redo());
            ActionButton(body, "Очистить поверхность", () => this.surface.Clear());
            AddLabel(body, "Работа", "section");
            var files = Row(body, "actions");
            ActionButton(files, "Сохранить", save).AddToClassList("primary");
            ActionButton(files, "Загрузить", load);
            message = AddLabel(body, "", "message");
            cursor = new VisualElement { name = "brush-cursor", pickingMode = PickingMode.Ignore };
            root.Add(cursor);
            Refresh();
        }

        static Label AddLabel(VisualElement parent, string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            parent.Add(label);
            return label;
        }

        static VisualElement Row(VisualElement parent, string style)
        {
            var row = new VisualElement();
            row.AddToClassList(style);
            parent.Add(row);
            return row;
        }

        static Button ActionButton(VisualElement parent, string title, Action action)
        {
            var button = new Button(action) { text = title };
            button.AddToClassList("action");
            parent.Add(button);
            return button;
        }

        static void SliderControl(VisualElement body, string title, int low, int high, int initial, string unit, Action<int> set)
        {
            var captions = Row(body, "captions");
            AddLabel(captions, title, "parameter");
            var value = AddLabel(captions, initial + unit, "value");
            var slider = new SliderInt(low, high) { value = initial };
            slider.RegisterValueChangedCallback(evt => { value.text = evt.newValue + unit; set(evt.newValue); });
            body.Add(slider);
        }

        void Select(Button swatch, Color color, string name, string hex)
        {
            selected?.RemoveFromClassList("selected");
            selected = swatch;
            selected.AddToClassList("selected");
            Pigment = color;
            pigmentLabel.text = name + "   ·   #" + hex;
        }

        public void ShowCursor(Vector2 mouse, float radius, bool visible)
        {
            cursor.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;
            radius /= PixelScale;
            cursor.style.width = radius * 2;
            cursor.style.height = radius * 2;
            cursor.style.left = mouse.x / PixelScale - radius;
            cursor.style.top = (Screen.height - mouse.y) / PixelScale - radius;
        }

        public void SetSurface(PaintSurface target)
        {
            surface = target;
            shieldButton.EnableInClassList("primary", target.Model == StudioModel.Shield);
            sphereButton.EnableInClassList("primary", target.Model == StudioModel.Sphere);
            Status("");
            Refresh();
        }

        public void Refresh()
        {
            if (undo.enabledSelf != surface.CanUndo) undo.SetEnabled(surface.CanUndo);
            if (redo.enabledSelf != surface.CanRedo) redo.SetEnabled(surface.CanRedo);
        }

        public void Status(string text) => message.text = text;
    }
}
