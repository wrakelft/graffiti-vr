using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

public sealed class GraffitiSession : MonoBehaviour
{
    enum Screen { Start, School, Playing, Pause, Confirm, Results }
    [SerializeField] Material overlay;
    [SerializeField] SprayCan can;
    [SerializeField] PaintSurface surface;
    readonly List<LocomotionProvider> suspended = new();
    readonly InputAction pause = new(binding: "<XRController>{RightHand}/secondaryButton");
    readonly InputAction school = new(binding: "<XRController>{LeftHand}/secondaryButton");
    readonly InputAction move = new(binding: "<XRController>/{Primary2DAxis}", type: InputActionType.Value);
    SprayReticle reticle;
    GraffitiMenu menu;
    Screen screen;
    bool training;
    int level;
    bool newRecord;
    Texture2D review;
    Screen afterConfirm;
    bool armed;
    bool schoolHeld;
    bool pauseHeld;
    float elapsed;
    float started = -1;

    TrainingLesson Lesson => TrainingLesson.All[level];

    void Start()
    {
        reticle = can.GetComponent<SprayReticle>();
        reticle.Overlay = overlay;
        menu = gameObject.AddComponent<GraffitiMenu>();
        menu.Initialize(Camera.main, can, overlay);
        surface.FirstStroke += StartClock;
        Show(Screen.Start);
    }

    void OnEnable()
    {
        pause.Enable();
        school.Enable();
        move.Enable();
        if (menu != null) Show(screen);
    }

    void OnDisable()
    {
        pause.Disable();
        school.Disable();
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
        school.Dispose();
        move.Dispose();
    }

    void StartClock()
    {
        if (training && screen == Screen.Playing && started < 0)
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

    static bool Pressed(InputAction action, ref bool held)
    {
        bool pressed = action.IsPressed();
        bool startedPress = pressed && !held;
        held = pressed;
        return startedPress;
    }

    void Update()
    {
        bool showSchool = Pressed(school, ref schoolHeld);
        bool togglePause = Pressed(pause, ref pauseHeld);

        if (showSchool)
        {
            if (screen == Screen.Confirm || screen == Screen.School) menu.Open();
            else OpenSchool();
            return;
        }

        if (togglePause)
        {
            if (screen == Screen.Playing || screen == Screen.Confirm) Show(Screen.Pause);
            else if (screen == Screen.Pause) Show(Screen.Playing);
            else if (screen == Screen.School) Exit();
            else if (screen == Screen.Start && training) OpenSchool();
            return;
        }

        if (screen != Screen.Playing)
        {
            menu.HandlePointers();
            return;
        }

        menu.ShowPickupRay();
        if (suspended.Count > 0 && move.ReadValue<Vector2>().sqrMagnitude < 0.02f)
            RestoreMotion();
        if (!armed && !menu.Pressed && !can.TriggerHeld && !can.Pinching && !(Application.isEditor && Keyboard.current?.fKey.isPressed == true))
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
        surface.Clear(withTarget ? Lesson : null);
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
        ResetWall(training);
        Show(Screen.Playing);
    }

    void Confirm(Screen destination)
    {
        afterConfirm = destination;
        if (destination != Screen.Pause && !surface.HasPaint) ApplyChoice();
        else Show(Screen.Confirm);
    }

    void ApplyChoice()
    {
        if (afterConfirm == Screen.Pause)
            ResetWall(training);
        else
        {
            ResetWall(false);
            training = false;
        }
        Show(afterConfirm);
    }

    void Exit()
    {
        ResetWall(false);
        training = false;
        Show(Screen.Start);
    }

    void DrawPanel()
    {
        menu.Clear();
        if (screen == Screen.Confirm)
        {
            string title = afterConfirm switch
            {
                Screen.School => "Перейти к эскизам?",
                Screen.Start => "В главное меню?",
                _ => training ? "Начать заново?" : "Очистить стену?"
            };
            menu.Label(title, 190, 46);
            menu.Label(training ? "Рисунок и время будут сброшены" : "Рисунок будет удалён", 300);
            menu.Button("Отмена", 260, 490, 400, () => Show(Screen.Pause));
            menu.Button(afterConfirm == Screen.Pause ? "Очистить" : "Перейти", 740, 490, 400, ApplyChoice);
            return;
        }

        if (screen == Screen.School)
        {
            menu.School(SelectLesson, Exit);
            return;
        }

        if (screen == Screen.Results)
        {
            menu.Results(surface.Exercise, review, elapsed, newRecord);
            menu.Button("Повторить", 270, 605, 440, Begin);
            if (level + 1 < TrainingLesson.All.Length && TrainingLesson.Unlocked(level + 1))
                menu.Button("Следующий урок", 730, 605, 440, () => SelectLesson(level + 1), true);
            else
                menu.Button("В главное меню", 730, 605, 440, Exit);
            menu.Button("Все уроки", 500, 700, 900, OpenSchool);
            return;
        }

        bool start = screen == Screen.Start;
        if (start && training)
            menu.Briefing(Lesson, level + 1);
        else if (start)
        {
            menu.Label("Graffiti VR", 56, 44);
            menu.Button("Рисование по эскизам   ·   Y", 500, 147, 900, OpenSchool, true);
            menu.Label("Y на левом контроллере открывает выбор эскизов", 222, 28);
        }
        else
        {
            string mode = training ? Lesson.Title : "Свободное рисование";
            menu.Label("Пауза  /  " + mode, 56, 40, training ? 565 : 500, training ? 590 : 960);
            menu.Button("Продолжить", 500, 148, 900, () => Show(Screen.Playing), true);
            if (training)
            {
                menu.Picture(Lesson.Reference, 157, 56, 184, 92);
                menu.Label("Время   " + GraffitiMenu.TimeText(elapsed), 224);
            }
            else menu.Label("B — вернуться к рисунку", 224);
        }
        menu.Tools(can, DrawPanel);
        if (start)
        {
            if (training)
            {
                menu.Button("Все уроки", 270, 616, 440, OpenSchool);
                menu.Button("Начать", 730, 616, 440, Begin, true);
                menu.Label("Образец справа на стене     B — краска и завершение", 705, 28);
            }
            else
            {
                menu.Button("Начать свободное рисование", 500, 616, 900, Begin, true);
                menu.Label("Grip — взять     Trigger — рисовать     B — пауза", 705, 29);
            }
        }
        else
        {
            menu.Button(training ? "Начать заново" : "Очистить стену", 270, 605, 440, () => Confirm(Screen.Pause));
            menu.Button("В главное меню", 730, 605, 440, () => Confirm(Screen.Start));
            menu.Button("Эскизы   ·   Y", training ? 270 : 500, 700, training ? 440 : 900, OpenSchool, !training);
            if (training && surface.HasPaint)
                menu.Button("Завершить попытку", 730, 700, 440, Finish, true);
            else if (training) menu.Label("Сначала нанесите краску", 700, 26, 730, 440);
        }
    }

    void Finish()
    {
        review = surface.Review();
        newRecord = Lesson.Record(surface.Exercise.Score, elapsed);
        Show(Screen.Results);
    }

    void OpenSchool()
    {
        if (screen == Screen.Playing || screen == Screen.Pause)
        {
            Confirm(Screen.School);
            return;
        }
        if (screen == Screen.Results) ResetWall(false);
        Show(Screen.School);
    }

    void SelectLesson(int index)
    {
        if (!TrainingLesson.Unlocked(index)) return;
        if (screen == Screen.Results) ResetWall(false);
        level = index;
        training = true;
        Show(Screen.Start);
    }
}
