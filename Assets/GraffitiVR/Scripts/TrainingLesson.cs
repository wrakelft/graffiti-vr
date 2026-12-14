using UnityEngine;

public sealed class TrainingLesson
{
    public enum Guide { Dashes, Outline, Frame }

    public static readonly TrainingLesson[] All =
    {
        new("Line", "Линия", "Соедините штрихи одной линией", Guide.Dashes),
        new("Bolt", "Молния", "Пройдите по контуру молнии", Guide.Outline),
        new("Crown", "Корона", "Закрасьте корону и три жемчужины", Guide.Outline),
        new("Orbit", "Орбита", "Раскрасьте ракету и звёзды по образцу", Guide.Outline, true),
        new("Zip", "Тег ZIP", "Повторите росчерк и стрелку", Guide.Outline),
        new("Pop", "Граффити POP", "Повторите граффити внутри рамки", Guide.Frame, true)
    };

    public readonly string Title;
    public readonly string Task;
    public readonly Guide Marking;
    public readonly bool MatchColors;
    readonly string id;
    Texture2D reference;

    public Texture2D Reference
    {
        get
        {
            if (reference == null) reference = Resources.Load<Texture2D>("School/" + id);
            return reference;
        }
    }

    // The local best is ordered by score, then by active time.
    string ScoreKey => "GraffitiVR.School." + id + ".score";
    string TimeKey => "GraffitiVR.School." + id + ".time";
    public int BestScore => PlayerPrefs.GetInt(ScoreKey);
    public float BestTime => PlayerPrefs.GetFloat(TimeKey);
    public static int Stars(int score) => score >= 82 ? 3 : score >= 65 ? 2 : score >= 40 ? 1 : 0;
    public static bool Unlocked(int index) => index == 0 || Stars(All[index - 1].BestScore) > 0;

    TrainingLesson(string id, string title, string task, Guide guide, bool matchColors = false)
    {
        this.id = id;
        Title = title;
        Task = task;
        Marking = guide;
        MatchColors = matchColors;
    }

    public bool Record(int score, float seconds)
    {
        if (score <= 0 || score < BestScore || (score == BestScore && seconds >= BestTime))
            return false;

        PlayerPrefs.SetInt(ScoreKey, score);
        PlayerPrefs.SetFloat(TimeKey, seconds);
        PlayerPrefs.Save();
        return true;
    }
}
