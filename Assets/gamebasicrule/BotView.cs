using UnityEngine;

// 仅挂在普通 BOT 上。Enemy 仍控制移动、朝向、血量和伤害。
[RequireComponent(typeof(Enemy))]
public sealed class BotView : MonoBehaviour
{
    // 象牙白机兵图集：前四行迈步，后四行待机，鞋底距帧底 10 像素。
    const int Columns = 12, Rows = 8;
    const int WalkCount = 48, IdleCount = 48;
    const float HeightInTiles = 1.06f;
    const float StrideInHeights = 80f / 164f;
    const float IdleSeconds = 2.4f;
    static Sprite[] poses;
    Enemy enemy;
    SpriteRenderer body;
    Transform shadow;
    Material material;
    Vector3 previous;
    float cycle, stoppedAt;

    static bool LoadPoses()
    {
        if (poses != null && poses[0]) return true;
        var atlas = Resources.Load<Texture2D>("BotIvoryMotion");
        if (!atlas) return false;
        poses = new Sprite[WalkCount + IdleCount];
        float w = atlas.width / (float)Columns, h = atlas.height / (float)Rows;
        for (int i = 0; i < poses.Length; i++)
        {
            var rect = new Rect(i % Columns * w, (Rows - 1 - i / Columns) * h, w, h);
            poses[i] = Sprite.Create(atlas, rect, new Vector2(.5f, 10f / 192f),
                h * 164f / 192f, 0, SpriteMeshType.FullRect);
            poses[i].name = i < WalkCount ? "BotWalk_" + i : "BotIdle_" + (i - WalkCount);
        }
        return true;
    }

    void Start()
    {
        enemy = GetComponent<Enemy>();
        var shader = Resources.Load<Shader>("OperatorSprite");
        if (!shader || !LoadPoses())
        {
            enabled = false;
            return;
        }

        foreach (var mesh in GetComponentsInChildren<SkinnedMeshRenderer>()) mesh.enabled = false;
        if (TryGetComponent<Animator>(out var animator)) animator.enabled = false;
        previous = transform.position;
        // 同一波的机器人错开起步脚，不改变出兵顺序或移动速度。
        cycle = Mathf.Repeat(previous.x * .17f + previous.z * .23f + Time.time * .37f, 1f);
        stoppedAt = Time.time;
        body = new GameObject("普通机器人").AddComponent<SpriteRenderer>();
        body.transform.SetParent(transform, false);
        body.sprite = poses[WalkCount];
        body.spriteSortPoint = SpriteSortPoint.Pivot;

        shadow = new GameObject("脚下阴影").transform;
        shadow.SetParent(transform, false);
        shadow.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        var shade = shadow.gameObject.AddComponent<MeshRenderer>();
        shade.sharedMaterial = body.sharedMaterial;
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color", new Color(0, 0, 0, .32f));
        shade.SetPropertyBlock(tint);
        material = new Material(shader);
        body.sharedMaterial = material;
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        var map = enemy.MovementGrid;
        if (!cam || !map) return;
        float tile = map.tileSize;
        float height = tile * HeightInTiles;
        var delta = transform.position - previous;
        previous = transform.position;
        delta.y = 0;
        // 用实际位移驱动步幅。暂停时保留抬脚姿势，纵向行走时保留上次面向。
        if (Time.deltaTime > 0)
        {
            int index;
            if (delta.sqrMagnitude > 1e-10f)
            {
                var lateral = Vector3.Dot(delta.normalized, cam.transform.right);
                if (Mathf.Abs(lateral) > .1f) body.flipX = lateral > 0;
                cycle = Mathf.Repeat(cycle + delta.magnitude / (height * StrideInHeights), 1f);
                index = (int)(cycle * WalkCount) % WalkCount;
                stoppedAt = Time.time;
            }
            else
            {
                index = WalkCount + (int)((Time.time - stoppedAt) * IdleCount / IdleSeconds) % IdleCount;
            }
            if (body.sprite != poses[index]) body.sprite = poses[index];
        }

        var foot = transform.position;
        foot.y = map.origin.y + .065f;
        body.transform.SetPositionAndRotation(foot, cam.transform.rotation);
        body.transform.localScale = Vector3.one * height;
        material.SetFloat("_DepthScale", height);
        shadow.SetPositionAndRotation(foot, Quaternion.identity);
        shadow.localScale = new Vector3(.265f, .001f, .070f) * tile;
        var bar = enemy.HealthBar;
        if (bar)
        {
            // 和精灵顶部一样沿视线前移，避免血条被后排高台挡住。
            Vector3 top = foot + cam.transform.up * (height + .08f * tile);
            Vector3 ray = cam.orthographic ? cam.transform.forward : (top - cam.transform.position).normalized;
            bar.position = top - ray * height;
            bar.localScale = new Vector3(.106f * tile, .009f * tile, 1f);
        }
    }

    void OnDestroy()
    {
        if (material) Destroy(material);
    }
}
