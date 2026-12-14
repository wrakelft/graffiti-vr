using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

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
    RectTransform panel;
    RectTransform content;
    Transform head;
    Material overlay;
    Font font;
    bool place;
    public bool Pressed => pointers[0].Trigger.IsPressed() || pointers[1].Trigger.IsPressed();

    public void Initialize(Camera camera, Color orange, Material material)
    {
        colors[0] = orange;
        overlay = material;
        head = camera.transform;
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
        pointers = new[] { MakePointer("Left", Color.cyan), MakePointer("Right", Color.white) };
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
        panel.gameObject.SetActive(true);
        place = true;
    }

    public void Hide()
    {
        panel.gameObject.SetActive(false);
        foreach (var pointer in pointers) pointer.Beam.enabled = false;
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

    public void HandlePointers()
    {
        if (place)
        {
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.5f) return;
            panel.SetPositionAndRotation(head.position + forward * 1.4f - Vector3.up * 0.08f,
                Quaternion.LookRotation(forward));
            place = false;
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
