using UnityEngine;

// 命中动画使用游戏时间，以地格为尺寸单位。
public sealed class CombatImpact : MonoBehaviour
{
    const int Frames = 16;
    static Sprite[] sprites;
    static Material ink;
    SpriteRenderer image;
    float started, duration;
    int first;

    public static void Show(Vector3 center, float tileSize, bool explosion)
    {
        var cam = Camera.main;
        if (!cam) return;
        if (sprites == null || !sprites[0])
        {
            var atlas = Resources.Load<Texture2D>("CombatImpacts");
            var shader = Resources.Load<Shader>("OperatorSprite");
            if (!atlas || !shader) return;
            ink = new Material(shader) { renderQueue = 3021 };
            sprites = new Sprite[Frames * 2];
            float size = atlas.width / (float)Frames;
            for (int i = 0; i < sprites.Length; i++)
            {
                var rect = new Rect(i % Frames * size, i < Frames ? size : 0, size, size);
                sprites[i] = Sprite.Create(atlas, rect, new Vector2(.5f,.5f), size, 0, SpriteMeshType.FullRect);
            }
        }
        var effect = new GameObject(explosion ? "炮弹爆焰" : "弩箭火星").AddComponent<CombatImpact>();
        effect.image = effect.gameObject.AddComponent<SpriteRenderer>();
        effect.image.sharedMaterial = ink;
        effect.image.sortingOrder = 2;
        effect.first = explosion ? Frames : 0;
        effect.image.sprite = sprites[effect.first];
        effect.started = Time.time;
        effect.duration = explosion ? .36f : .15f;
        Vector3 ray = cam.orthographic ? cam.transform.forward : (center - cam.transform.position).normalized;
        effect.transform.SetPositionAndRotation(center - ray * tileSize * .65f, cam.transform.rotation);
        effect.transform.localScale = Vector3.one * tileSize * (explosion ? 1.12f : .46f);
    }

    void Update()
    {
        int frame = (int)((Time.time - started) * Frames / duration);
        if (frame >= Frames) Destroy(gameObject);
        else image.sprite = sprites[first + frame];
    }
}
