using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

public sealed class ExerciseProgress
{
    const float Threshold = 0.2f;
    readonly Color32[] target;
    readonly float[] coverage;
    readonly float[] matching;
    readonly int resolution;
    readonly RectInt drawing;
    readonly RectInt sample;
    public TrainingLesson Lesson { get; }
    readonly Dictionary<Color32, int> areas = new();
    int total;
    int filled;
    int outside;
    int correct;

    public float Fill => 100f * filled / Mathf.Max(1, total);
    public float Spill => 100f * outside / Mathf.Max(1, outside + filled);
    public float ColorAccuracy => 100f * correct / Mathf.Max(1, filled);
    public int Score { get; private set; }
    public bool IsSample(int x, int y) => sample.Contains(new Vector2Int(x, y));

    public ExerciseProgress(TrainingLesson lesson, int resolution, Vector2 size)
    {
        Lesson = lesson;
        this.resolution = resolution;
        target = new Color32[resolution * resolution];
        coverage = new float[target.Length];
        if (lesson.MatchColors) matching = new float[target.Length];

        // Map the 2:1 artwork in metres so it stays proportional on the rectangular wall.
        drawing = Region(0.40f, 3.1f, size);
        sample = Region(0.876f, 1.04f, size);
    }

    RectInt Region(float center, float width, Vector2 size)
    {
        int w = Mathf.RoundToInt(resolution * width / size.x);
        int h = Mathf.RoundToInt(resolution * width / (2 * size.y));
        return new RectInt(Mathf.RoundToInt(center * resolution) - w / 2, (resolution - h) / 2, w, h);
    }

    public void Prepare(NativeArray<Color32> pixels)
    {
        Score = total = filled = outside = correct = 0;
        areas.Clear();
        System.Array.Clear(coverage, 0, coverage.Length);
        if (matching != null) System.Array.Clear(matching, 0, matching.Length);
        var image = Lesson.Reference;
        var source = image.GetPixels32();
        Color32 Sample(RectInt rect, int x, int y)
        {
            int u = (x - rect.x) * image.width / rect.width;
            int v = (y - rect.y) * image.height / rect.height;
            return source[v * image.width + u];
        }

        for (int y = drawing.yMin; y < drawing.yMax; y++)
        for (int x = drawing.xMin; x < drawing.xMax; x++)
        {
            int index = y * resolution + x;
            target[index] = Sample(drawing, x, y);
            var color = target[index];
            if (color.a == 0) continue;
            total++;
            if (Lesson.MatchColors)
            {
                areas.TryGetValue(color, out int area);
                areas[color] = area + 1;
            }
        }

        for (int y = drawing.yMin; y < drawing.yMax; y++)
        for (int x = drawing.xMin; x < drawing.xMax; x++)
        {
            int i = y * resolution + x;
            bool frame = x == drawing.xMin || x == drawing.xMax - 1 ||
                         y == drawing.yMin || y == drawing.yMax - 1;
            if (Lesson.Marking == TrainingLesson.Guide.Frame)
            {
                if (frame) pixels[i] = new Color32(246, 245, 220, 255);
                continue;
            }

            if (target[i].a == 0) continue;
            if (Lesson.Marking == TrainingLesson.Guide.Dashes)
            {
                if ((x - drawing.x) % 18 < 11 && Mathf.Abs(y - resolution / 2) <= 3)
                    pixels[i] = new Color32(255, 246, 212, 255);
                continue;
            }

            bool edge = !target[i].Equals(target[i - 1]) || !target[i].Equals(target[i + 1]) ||
                        !target[i].Equals(target[i - resolution]) || !target[i].Equals(target[i + resolution]);
            pixels[i] = edge ? new Color32(248, 249, 235, 255) :
                Color32.Lerp(pixels[i], new Color32(24, 28, 37, 255), 0.38f);
        }

        for (int y = sample.yMin; y < sample.yMax; y++)
        for (int x = sample.xMin; x < sample.xMax; x++)
        {
            var color = Sample(sample, x, y);
            pixels[y * resolution + x] = color.a == 0 ? new Color32(76, 80, 95, 255) : color;
        }
    }

    public void Add(int index, float opacity, Color32 color)
    {
        float previous = coverage[index];
        coverage[index] = previous + (1f - previous) * opacity;
        if (target[index].a == 0)
        {
            if (previous < Threshold && coverage[index] >= Threshold) outside++;
            return;
        }

        // Track the share of the requested pigment, independent of concrete and guides.
        if (matching != null)
        {
            var expected = target[index];
            bool same = color.r == expected.r && color.g == expected.g && color.b == expected.b;
            matching[index] = Mathf.Lerp(matching[index], same ? 1f : 0f, opacity);
        }

        if (previous < Threshold && coverage[index] >= Threshold) filled++;
    }

    bool Matches(int index) => matching == null || matching[index] >= coverage[index] * 0.5f;

    public void WriteReview(NativeArray<Color32> pixels)
    {
        correct = 0;
        double colorCoverage = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            if (coverage[i] < Threshold)
                pixels[i] = target[i].a == 0 ? new Color32(30, 36, 47, 255) : Missing;
            else if (target[i].a == 0)
                pixels[i] = Excess;
            else if (!Matches(i))
                pixels[i] = Wrong;
            else
            {
                pixels[i] = Hit;
                correct++;
                if (Lesson.MatchColors) colorCoverage += 1.0 / areas[target[i]];
            }
        }

        // Give each ink an equal vote in half the score, including small highlights.
        double credited = correct;
        if (areas.Count > 0) credited = (correct + total * colorCoverage / areas.Count) / 2;
        Score = Mathf.RoundToInt((float)(100 * credited / Mathf.Max(1, total + outside)));
    }

    public static readonly Color32 Missing = new(255, 207, 42, 255);
    public static readonly Color32 Excess = new(255, 87, 81, 255);
    public static readonly Color32 Wrong = new(192, 122, 255, 255);
    public static readonly Color32 Hit = new(65, 216, 175, 255);
}
