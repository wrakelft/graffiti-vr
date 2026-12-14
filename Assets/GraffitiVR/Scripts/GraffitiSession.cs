using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

public sealed class GraffitiSession : MonoBehaviour
{
    enum Screen { Start, Playing, Pause, Confirm, Results }
    [SerializeField] Material overlay;
    [SerializeField] SprayCan can;
    [SerializeField] PaintSurface surface;
    readonly List<LocomotionProvider> suspended = new();
    readonly InputAction pause = new(binding: "<XRController>{RightHand}/secondaryButton");
    readonly InputAction move = new(binding: "<XRController>/{Primary2DAxis}", type: InputActionType.Value);
    SprayReticle reticle;
    GraffitiMenu menu;
    Screen screen;
    bool exercise;
    bool leaving;
    bool armed;
    float elapsed;
    float started = -1;
    Color orange;

    string Duration
    {
        get
        {
            int seconds = Mathf.FloorToInt(elapsed);
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }
    }

    void Start()
    {
        orange = can.PaintColor;
        reticle = can.GetComponent<SprayReticle>();
        menu = gameObject.AddComponent<GraffitiMenu>();
        menu.Initialize(Camera.main, orange, overlay);
        surface.FirstStroke += StartClock;
        Show(Screen.Start);
    }

    void OnEnable()
    {
        pause.Enable();
        move.Enable();
        if (menu != null) Show(screen);
    }

    void OnDisable()
    {
        pause.Disable();
        move.Disable();
        if (menu == null) return;
        StopClock();
        menu.Hide();
        RestoreMotion();
        can.AllowPainting(false);
    }

    void OnDestroy()
    {
        if (surface != null) surface.FirstStroke -= StartClock;
        pause.Dispose();
        move.Dispose();
    }

    void StartClock()
    {
        if (exercise && screen == Screen.Playing && started < 0)
            started = Time.unscaledTime;
    }

    void StopClock()
    {
        if (started < 0) return;
        elapsed += Time.unscaledTime - started;
        started = -1;
    }

    void RestoreMotion()
    {
        foreach (var provider in suspended)
            if (provider != null) provider.enabled = true;
        suspended.Clear();
    }

    void Update()
    {
        if (pause.WasPressedThisFrame())
        {
            if (screen == Screen.Playing || screen == Screen.Confirm) Show(Screen.Pause);
            else if (screen == Screen.Pause) Show(Screen.Playing);
            return;
        }

        if (screen != Screen.Playing)
        {
            menu.HandlePointers();
            return;
        }

        if (suspended.Count > 0 && move.ReadValue<Vector2>().sqrMagnitude < 0.02f)
            RestoreMotion();
        if (!armed && !menu.Pressed && !can.Pinching && !(Application.isEditor && Keyboard.current?.fKey.isPressed == true))
        {
            armed = true;
            can.AllowPainting(true);
        }
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && menu != null && screen == Screen.Playing) Show(Screen.Pause);
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) OnApplicationFocus(false);
    }

    void ResetWall(bool withTarget)
    {
        elapsed = 0;
        surface.Clear(withTarget);
    }

    void Show(Screen next)
    {
        StopClock();
        screen = next;
        armed = false;
        can.AllowPainting(false);
        reticle.enabled = screen == Screen.Playing;
        if (screen == Screen.Playing)
        {
            menu.Hide();
            if (surface.HasPaint) StartClock();
            return;
        }

        foreach (var provider in FindObjectsByType<LocomotionProvider>(FindObjectsSortMode.None))
        {
            if (!provider.enabled || provider.gameObject.name == "Gravity") continue;
            suspended.Add(provider);
            provider.enabled = false;
        }

        menu.Open();
        DrawPanel();
    }

    void Begin()
    {
        ResetWall(exercise);
        Show(Screen.Playing);
    }

    void Confirm(bool exit)
    {
        leaving = exit;
        if (exit && !surface.HasPaint) Exit();
        else Show(Screen.Confirm);
    }

    void Exit()
    {
        ResetWall(false);
        Show(Screen.Start);
    }

    void DrawPanel()
    {
        menu.Clear();
        if (screen == Screen.Confirm)
        {
            menu.Label(leaving ? "В главное меню?" : exercise ? "Начать заново?" : "Очистить стену?", 190, 46);
            menu.Label(exercise ? "Рисунок и время будут сброшены" : "Рисунок будет удалён", 300);
            menu.Button("Отмена", 260, 490, 400, () => Show(Screen.Pause));
            menu.Button(leaving ? "Выйти" : "Очистить", 740, 490, 400, () =>
            {
                if (leaving) Exit();
                else
                {
                    ResetWall(exercise);
                    Show(Screen.Pause);
                }
            });
            return;
        }

        if (screen == Screen.Results)
        {
            menu.Label("Упражнение завершено", 95, 48);
            menu.Label($"Заполнено   {surface.Exercise.Fill:F1} %", 220, 42);
            menu.Label($"За контуром   {surface.Exercise.Spill:F1} %", 305, 42);
            menu.Label($"Время   {Duration}", 390, 42);
            menu.Label("При выходе рисунок будет очищен", 510);
            menu.Button("Повторить", 260, 620, 410, Begin, true);
            menu.Button("В главное меню", 740, 620, 410, Exit);
            return;
        }

        bool start = screen == Screen.Start;
        string mode = exercise ? "Упражнение" : "Свободное рисование";
        menu.Label(start ? "Graffiti VR" : "Пауза  /  " + mode, 56, 44);
        if (start)
        {
            menu.Button("Свободное рисование", 270, 147, 440, () => SelectMode(false), !exercise);
            menu.Button("Упражнение", 730, 147, 440, () => SelectMode(true), exercise);
            menu.Label(exercise ? "Закрасьте круг, не выходя за контур" : "Рисуйте на бетонной стене", 222);
        }
        else
        {
            menu.Button("Продолжить", 500, 148, 900, () => Show(Screen.Playing), true);
            menu.Label(exercise ? "Время   " + Duration : "B — вернуться к рисунку", 224);
        }
        menu.Tools(can, DrawPanel);
        if (start)
        {
            menu.Button("Начать", 500, 616, 900, Begin, true);
            menu.Label("Grip — взять     Trigger — рисовать     B — пауза", 705, 29);
        }
        else
        {
            menu.Button(exercise ? "Начать заново" : "Очистить стену", 270, 605, 440, () => Confirm(false));
            menu.Button("В главное меню", 730, 605, 440, () => Confirm(true));
            if (exercise && surface.HasPaint)
                menu.Button("Завершить попытку", 500, 700, 900, () => Show(Screen.Results), true);
            else if (exercise) menu.Label("Сначала нанесите краску", 700);
        }
    }

    void SelectMode(bool selected)
    {
        exercise = selected;
        DrawPanel();
    }
}
