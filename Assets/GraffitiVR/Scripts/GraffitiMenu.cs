using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public sealed class GraffitiMenu : MonoBehaviour
{
    sealed class Pointer
    {
        public Transform Controller;
        public InputAction Trigger;
        public Image Cursor;
        public LineRenderer Beam;
        public bool Held;
        public Image Down;
    }

    readonly List<(Image face, Color normal, Action click)> buttons = new();
    readonly string[] names = { "Оранжевый", "Красный", "Жёлтый", "Зелёный", "Голубой", "Синий", "Белый", "Чёрный" };
    readonly Color[] colors = {
        Color.white, new Color32(229,57,53,255), new Color32(255,205,40,255), new Color32(39,185,103,255),
        new Color32(38,198,218,255), new Color32(50,98,219,255), new Color32(245,245,245,255), new Color32(32,33,36,255)
    };
    readonly Color accent = new Color32(239, 91, 23, 255);
    readonly Color neutral = new Color32(50, 59, 75, 255);
    Pointer[] pointers;
    Pointer right;
    NearFarInteractor rightGrab;
    XRGrabInteractable can;
    RectTransform panel;
    RectTransform content;
    Transform head;
    Material overlay;
    Font font;
    Texture2D star;
    bool place;
    float outOfView;
    public bool Pressed => pointers[0].Trigger.IsPressed() || pointers[1].Trigger.IsPressed();

    public void Initialize(Camera camera, SprayCan sprayCan, Material material)
    {
        colors[0] = sprayCan.PaintColor;
        can = sprayCan.GetComponent<XRGrabInteractable>();
        overlay = material;
        head = camera.transform;
        star = Resources.Load<Texture2D>("School/Star");
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        panel = new GameObject("Menu Canvas", typeof(RectTransform), typeof(Canvas)).GetComponent<RectTransform>();
        panel.SetParent(transform, false);
        panel.sizeDelta = new Vector2(1000, 760);
        panel.localScale = Vector3.one * 0.001f;
        var canvas = panel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        canvas.sortingOrder = 100;
        content = panel;
        GraphicBox<Image>("Background", 500, 380, 1000, 760, new Color32(17, 22, 32, 255));
        var container = new GameObject("Controls", typeof(RectTransform)).GetComponent<RectTransform>();
        container.SetParent(panel, false);
        container.sizeDelta = panel.sizeDelta;
        var left = MakePointer("Left", Color.cyan);
        right = MakePointer("Right", Color.white);
        pointers = new[] { left, right };

        // The rig's far ray stays visible independently of the menu and can grab from afar.
        var leftGrab = left.Controller?.GetComponentInChildren<NearFarInteractor>(true);
        if (leftGrab != null) leftGrab.enableFarCasting = false;
        rightGrab = right.Controller?.GetComponentInChildren<NearFarInteractor>(true);
        content = container;
    }

    Pointer MakePointer(string side, Color color)
    {
        var trigger = new InputAction(binding: $"<XRController>{{{side}Hand}}/{{TriggerButton}}");
        trigger.Enable();
        var cursor = GraphicBox<Image>(side, 500, 380, 18, 18, color);
        cursor.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        cursor.enabled = false;
        var beam = new GameObject(side + " UI Ray").AddComponent<LineRenderer>();
        beam.transform.SetParent(transform, false);
        beam.sharedMaterial = overlay;
        beam.positionCount = 2;
        beam.startWidth = 0.003f;
        beam.endWidth = 0.006f;
        beam.startColor = beam.endColor = color;
        beam.enabled = false;
        return new Pointer {
            Controller = head.parent.Find(side + " Controller"),
            Trigger = trigger,
            Beam = beam,
            Cursor = cursor
        };
    }

    void OnDestroy()
    {
        if (pointers == null) return;
        foreach (var pointer in pointers) pointer.Trigger.Dispose();
    }

    public void Open()
    {
        right.Beam.startColor = right.Beam.endColor = right.Cursor.color;
        panel.gameObject.SetActive(true);
        place = true;
    }

    public void Hide()
    {
        panel.gameObject.SetActive(false);
        foreach (var pointer in pointers) pointer.Beam.enabled = false;
    }

    public void ShowPickupRay()
    {
        var beam = right.Beam;
        beam.enabled = !can.isSelected && rightGrab != null && rightGrab.isActiveAndEnabled;
        if (!beam.enabled) return;

        var controller = right.Controller;
        var ray = new Ray(controller.position, controller.forward);
        bool ready = rightGrab.IsHovering(can);
        float length = 1.6f;
        if (Physics.Raycast(ray, out var hit, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            length = hit.distance;

        // Only the near interactor decides when Grip will succeed.
        beam.startColor = beam.endColor = ready ? Color.green : Color.white;
        beam.SetPosition(0, ray.origin);
        beam.SetPosition(1, ray.GetPoint(ready ? 0.18f : length));
    }

    public void Clear()
    {
        foreach (Transform child in content)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        buttons.Clear();
        foreach (var pointer in pointers)
        {
            pointer.Held = pointer.Trigger.IsPressed();
            pointer.Down = null;
        }
    }

    T GraphicBox<T>(string title, float x, float y, float width, float height, Color color) where T : Graphic
    {
        var rect = new GameObject(title, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(content, false);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x - 500, 380 - y);
        var graphic = rect.gameObject.AddComponent<T>();
        graphic.material = overlay;
        graphic.color = color;
        graphic.raycastTarget = false;
        return graphic;
    }

    public void Label(string value, int y, int size = 32, int x = 500, int width = 960)
    {
        var label = GraphicBox<Text>(value, x, y, width, 70, Color.white);
        label.font = font;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.text = value;
    }

    public void Button(string caption, int x, int y, int width, Action action, bool active = false)
    {
        var face = GraphicBox<Image>(caption, x, y, width, 78, active ? accent : neutral);
        buttons.Add((face, face.color, action));
        Label(caption, y, 31, x, width);
    }

    public void Tools(SprayCan can, Action refresh)
    {
        int selected = Mathf.Max(0, Array.IndexOf(colors, can.PaintColor));
        Label("Цвет  /  " + names[selected], 290);
        for (int i = 0; i < colors.Length; i++)
        {
            int index = i;
            int x = 101 + i * 114;
            var frame = GraphicBox<Image>(names[i], x, 380, 98, 88, i == selected ? Color.white : neutral);
            GraphicBox<Image>("Swatch", x, 380, 82, 72, colors[i]);
            buttons.Add((frame, frame.color, () =>
            {
                can.SetTool(colors[index], can.Thin);
                refresh();
            }));
        }
        void Cap(bool thin, int x)
        {
            Button(thin ? "Тонкий" : "Широкий", x, 497, 440, () =>
            {
                can.SetTool(can.PaintColor, thin);
                refresh();
            }, can.Thin == thin);
            GraphicBox<Image>("Width", x + 145, 497, 78, thin ? 4 : 12, Color.white);
        }
        Cap(true, 270);
        Cap(false, 730);
    }

    public void School(Action<int> select, Action back)
    {
        Label("Школа граффити   /   Эскизы", 54, 44);
        Label("Наберите 40 %, чтобы открыть следующий урок", 117, 29);
        for (int i = 0; i < TrainingLesson.All.Length; i++)
        {
            int index = i;
            var lesson = TrainingLesson.All[i];
            bool unlocked = TrainingLesson.Unlocked(i);
            int x = 196 + i % 3 * 304;
            int y = 269 + i / 3 * 246;
            var face = GraphicBox<Image>(lesson.Title, x, y, 282, 225, neutral);
            if (unlocked) buttons.Add((face, face.color, () => select(index)));
            Label($"{i + 1}   {lesson.Title}", y - 78, 28, x, 280);
            Picture(lesson.Reference, x, y, 221, 110, unlocked ? 1f : 0.32f);
            if (!unlocked) Label("Закрыто", y + 80, 24, x, 260);
            else if (lesson.BestScore == 0) Label("Начать урок", y + 80, 24, x, 260);
            else
            {
                Stars(TrainingLesson.Stars(lesson.BestScore), x - 49, y + 80, 29);
                Label($"{lesson.BestScore} %", y + 80, 25, x + 65, 110);
            }
        }
        Button("В главное меню", 500, 690, 540, back);
    }

    public void Briefing(TrainingLesson lesson, int number)
    {
        Label($"{number}   /   {lesson.Title}", 47, 42);
        Picture(lesson.Reference, 210, 165, 312, 156);
        Label(lesson.Task, 115, 27, 676, 578);
        Label(lesson.MatchColors ? "Соблюдайте цвета образца" : "Любой цвет", 170, 26, 676, 575);
        string best = lesson.BestScore == 0 ? "Первая попытка" :
            $"Рекорд   {lesson.BestScore} %   /   {TimeText(lesson.BestTime)}";
        Label(best, 222, 26, 676, 565);
    }

    public void Results(ExerciseProgress result, Texture2D review, float time, bool record)
    {
        int stars = TrainingLesson.Stars(result.Score);
        Label($"{result.Lesson.Title}   /   {result.Score} %", 54, 43, 320, 570);
        Stars(stars, 745, 54, 57);
        Picture(review, 290, 249, 490, 292);
        Label($"Заполнено   {result.Fill:F1} %", 140, 30, 751, 416);
        Label($"За контуром   {result.Spill:F1} %", 200, 30, 751, 416);
        Label(result.Lesson.MatchColors ? $"Верный цвет   {result.ColorAccuracy:F1} %" : "Цвет на выбор",
            260, 29, 751, 416);
        Label($"Время   {TimeText(time)}", 323, 29, 751, 416);
        Label(record ? "Новый рекорд" : $"Рекорд   {result.Lesson.BestScore} %", 374, 28, 751, 416);
        Legend("Верно", 68, ExerciseProgress.Hit);
        Legend("Пропуск", 280, ExerciseProgress.Missing);
        Legend("Лишнее", 514, ExerciseProgress.Excess);
        if (result.Lesson.MatchColors) Legend("Другой цвет", 743, ExerciseProgress.Wrong);
        string goal = stars == 3 ? "Три звезды! Попробуйте улучшить время" :
            stars == 2 ? "До трёх звёзд нужно 82 %" :
            stars == 1 ? "До двух звёзд нужно 65 %" : "Для первой звезды нужно 40 %";
        Label(goal, 516, 29);
    }

    void Legend(string caption, int x, Color color)
    {
        GraphicBox<Image>("Marker", x, 447, 25, 25, color);
        Label(caption, 447, 24, x + 105, 181);
    }

    public void Picture(Texture2D texture, int x, int y, int width, int height, float opacity = 1f)
    {
        var image = GraphicBox<RawImage>("Sample", x, y, width, height, new Color(1, 1, 1, opacity));
        image.texture = texture;
    }

    void Stars(int count, int x, int y, int size)
    {
        for (int i = 0; i < 3; i++)
        {
            Color color = i < count ? new Color32(255, 205, 40, 255) : new Color32(100, 110, 132, 255);
            GraphicBox<RawImage>("Star", x + (i - 1) * (size + 8), y, size, size, color).texture = star;
        }
    }

    public static string TimeText(float seconds)
    {
        int value = Mathf.FloorToInt(seconds);
        return $"{value / 60:00}:{value % 60:00}";
    }

    public void HandlePointers()
    {
        // The first tracked headset pose can arrive after the initial menu placement.
        var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.5f) return;
        var offset = panel.position - head.position;
        bool lost = Vector3.Dot(forward, offset.normalized) < 0.6f ||
                    Mathf.Abs(offset.y) > 0.65f || offset.sqrMagnitude < 0.49f || offset.sqrMagnitude > 6.25f;
        outOfView = lost ? outOfView + Time.unscaledDeltaTime : 0f;
        if (place || outOfView > 0.6f)
        {
            panel.SetPositionAndRotation(head.position + forward * 1.4f - Vector3.up * 0.08f,
                Quaternion.LookRotation(forward));
            place = false;
            outOfView = 0f;
            foreach (var pointer in pointers)
            {
                pointer.Down = null;
                pointer.Held = pointer.Trigger.IsPressed();
            }
        }

        foreach (var button in buttons) button.face.color = button.normal;
        foreach (var pointer in pointers)
        {
            bool pressed = pointer.Trigger.IsPressed();
            bool wasPressed = pointer.Held;
            pointer.Held = pressed;
            if (!wasPressed) pointer.Down = null;
            var controller = pointer.Controller;
            pointer.Cursor.enabled = false;
            pointer.Beam.enabled = false;
            if (controller == null || !controller.gameObject.activeInHierarchy) continue;
            var ray = new Ray(controller.position, controller.forward);
            var plane = new Plane(panel.forward, panel.position);
            bool intersects = plane.Raycast(ray, out float distance);
            pointer.Beam.enabled = true;
            pointer.Beam.SetPosition(0, ray.origin);
            pointer.Beam.SetPosition(1, ray.GetPoint(intersects ? Mathf.Min(distance, 3f) : 1f));
            if (!intersects) continue;
            Vector2 point = panel.InverseTransformPoint(ray.GetPoint(distance));
            if (!panel.rect.Contains(point)) continue;
            pointer.Cursor.enabled = true;
            pointer.Cursor.rectTransform.anchoredPosition = point;
            foreach (var button in buttons)
            {
                var rect = button.face.rectTransform;
                if (!rect.rect.Contains(point - rect.anchoredPosition)) continue;
                if (pressed && !wasPressed) pointer.Down = button.face;
                button.face.color = pressed ? accent : Color.Lerp(button.normal, Color.cyan, 0.5f);
                if (!pressed && wasPressed && pointer.Down == button.face)
                {
                    button.click();
                    return;
                }
                break;
            }
        }
    }
}
