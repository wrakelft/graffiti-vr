using Unity.Collections;
using UnityEngine;

public sealed class ExerciseProgress
{
    readonly bool[] inside;
    readonly bool[] outline;
    readonly float[] coverage;
    readonly int target;
    int filled;
    int outside;

    public float Fill => 100f * filled / Mathf.Max(1, target);
    public float Spill => 100f * outside / Mathf.Max(1, outside + filled);

    public ExerciseProgress(int resolution, Vector2 size)
    {
        int count = resolution * resolution;
        inside = new bool[count];
        outline = new bool[count];
        coverage = new float[count];
        for (int i = 0; i < count; i++)
        {
            float x = (i % resolution / (resolution - 1f) - 0.5f) * size.x;
            float y = (i / resolution / (resolution - 1f) - 0.5f) * size.y;
            float distance = x * x + y * y;
            inside[i] = distance <= 0.75f * 0.75f;
            outline[i] = !inside[i] && distance <= 0.775f * 0.775f;
            if (inside[i]) target++;
        }
    }

    public void Reset(NativeArray<Color32> pixels)
    {
        filled = outside = 0;
        System.Array.Clear(coverage, 0, coverage.Length);
        for (int i = 0; i < outline.Length; i++)
            if (outline[i]) pixels[i] = new Color32(24, 27, 38, 255);
    }

    public void Add(int index, float opacity)
    {
        if (coverage[index] >= 0.2f) return;
        coverage[index] += (1f - coverage[index]) * opacity;
        if (coverage[index] < 0.2f) return;
        if (inside[index]) filled++;
        else outside++;
    }
}
