using Unity.Collections;
using UnityEngine;

[RequireComponent(typeof(MeshCollider), typeof(MeshRenderer))]
public sealed class PaintSurface : MonoBehaviour
{
    const int Resolution = 512;
    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    [SerializeField] Vector2 sizeInMetres = new(4.96f, 2.96f);

    Texture2D canvas;
    Texture2D review;
    Material runtimeMaterial;

    Color32[] original;
    public bool HasPaint { get; private set; }
    public ExerciseProgress Exercise { get; private set; }
    public event System.Action FirstStroke;

    public void Clear(TrainingLesson lesson)
    {
        HasPaint = false;
        if (canvas == null && lesson == null) return;
        if (canvas == null) InitializeCanvas();
        var pixels = canvas.GetRawTextureData<Color32>();
        pixels.CopyFrom(original);
        if (lesson == null)
            Exercise = null;
        else
        {
            if (Exercise?.Lesson != lesson)
                Exercise = new ExerciseProgress(lesson, Resolution, sizeInMetres);
            Exercise.Prepare(pixels);
        }
        canvas.Apply(false);
    }

    public void Paint(Vector2 start, Vector2 end, float radiusInMetres, Color color, bool continuous, bool thin = false)
    {
        if (canvas == null)
            InitializeCanvas();

        var radius = new Vector2(
            Mathf.Max(1f, Resolution * radiusInMetres / sizeInMetres.x),
            Mathf.Max(1f, Resolution * radiusInMetres / sizeInMetres.y));
        var from = start * (Resolution - 1);
        var to = end * (Resolution - 1);
        var distance = Vector2.Distance(from, to);
        var spacing = Mathf.Max(1f, Mathf.Min(radius.x, radius.y) * 0.6f);
        int samples = continuous ? Mathf.Clamp(Mathf.CeilToInt(distance / spacing), 1, 96) : 1;
        var pixels = canvas.GetRawTextureData<Color32>();
        bool painted = false;
        for (int index = 1; index <= samples; index++)
            painted |= Stamp(pixels, Vector2.Lerp(from, to, index / (float)samples), radius, color, thin ? 4f : 2.4f);

        if (!painted) return;
        canvas.Apply(false);
        if (!HasPaint)
        {
            HasPaint = true;
            FirstStroke?.Invoke();
        }
    }

    void InitializeCanvas()
    {
        var surfaceRenderer = GetComponent<MeshRenderer>();
        runtimeMaterial = new Material(surfaceRenderer.sharedMaterial);
        var baseTexture = runtimeMaterial.GetTexture(BaseMap);
        var baseTint = runtimeMaterial.GetColor(BaseColor);
        canvas = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false)
        {
            name = "Runtime Graffiti Canvas",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        if (baseTexture != null)
        {
            var readback = RenderTexture.GetTemporary(Resolution, Resolution, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(baseTexture, readback);
                RenderTexture.active = readback;
                canvas.ReadPixels(new Rect(0, 0, Resolution, Resolution), 0, 0, false);
                if (baseTint != Color.white)
                {
                    var pixels = canvas.GetRawTextureData<Color32>();
                    for (int index = 0; index < pixels.Length; index++)
                        pixels[index] = (Color)pixels[index] * baseTint;
                }
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(readback);
            }
        }
        else
        {
            var pixels = canvas.GetRawTextureData<Color32>();
            for (int index = 0; index < pixels.Length; index++)
                pixels[index] = baseTint;
        }

        original = canvas.GetRawTextureData<Color32>().ToArray();
        runtimeMaterial.SetTexture(BaseMap, canvas);
        runtimeMaterial.SetColor(BaseColor, Color.white);
        surfaceRenderer.sharedMaterial = runtimeMaterial;
    }

    bool Stamp(NativeArray<Color32> pixels, Vector2 center, Vector2 radius, Color32 color, float falloff)
    {
        bool painted = false;
        int minX = Mathf.Clamp(Mathf.FloorToInt(center.x - radius.x), 0, Resolution - 1);
        int maxX = Mathf.Clamp(Mathf.CeilToInt(center.x + radius.x), 0, Resolution - 1);
        int minY = Mathf.Clamp(Mathf.FloorToInt(center.y - radius.y), 0, Resolution - 1);
        int maxY = Mathf.Clamp(Mathf.CeilToInt(center.y + radius.y), 0, Resolution - 1);

        for (int y = minY; y <= maxY; y++)
        {
            float dy = (y - center.y) / radius.y;
            for (int x = minX; x <= maxX; x++)
            {
                float dx = (x - center.x) / radius.x;
                float distanceSquared = dx * dx + dy * dy;
                if (distanceSquared < 1f && (Exercise == null || !Exercise.IsSample(x, y)))
                {
                    painted = true;
                    int index = y * Resolution + x;
                    float opacity = Mathf.Clamp01((1f - distanceSquared) * falloff) * 0.38f;
                    Exercise?.Add(index, opacity, color);
                    pixels[index] = Color32.Lerp(pixels[index], color, opacity);
                }
            }
        }
        return painted;
    }

    public Texture2D Review()
    {
        if (review == null)
            review = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false);
        Exercise.WriteReview(review.GetRawTextureData<Color32>());
        review.Apply(false);
        return review;
    }

    void OnDestroy()
    {
        Destroy(review);
        Destroy(canvas);
        Destroy(runtimeMaterial);
    }
}
