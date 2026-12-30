using UnityEngine;

// 只负责显示。炮弹的碰撞、追踪和销毁仍由 ArtilleryShell 控制。
public sealed class OperatorProjectile : MonoBehaviour
{
    static Sprite bolt, grenade;
    Vector3 start, end;
    Enemy target;
    ArtilleryShell shell;
    bool tracksShell;
    bool isGrenade;
    float distance, launched, duration, arc, tile;

    public static void Launch(Vector3 origin, Enemy enemy, ArtilleryShell source, bool gunner, float tileSize)
    {
        if (!bolt || !grenade)
        {
            var atlas = Resources.Load<Texture2D>("OperatorAmmo");
            if (!atlas) return;
            bolt = Sprite.Create(atlas, new Rect(0, 48, 160, 48), new Vector2(.95f, .5f), 160);
            grenade = Sprite.Create(atlas, new Rect(48, 0, 64, 48), new Vector2(.5f, .5f), 64);
        }
        var visual = new GameObject(gunner ? "榴弹" : "弩箭").AddComponent<OperatorProjectile>();
        var image = visual.gameObject.AddComponent<SpriteRenderer>();
        image.sprite = gunner ? grenade : bolt;
        image.sortingOrder = 1;
        visual.transform.localScale = Vector3.one * (tileSize * (gunner ? .21f : .5f));
        visual.start = origin;
        visual.tile = tileSize;
        visual.end = enemy.transform.position;
        visual.target = enemy;
        visual.shell = source;
        visual.isGrenade = gunner;
        visual.tracksShell = source != null;
        visual.launched = Time.time;
        visual.duration = Mathf.Clamp(Vector3.Distance(origin, visual.end) / (tileSize * 16), .06f, .24f);
        visual.arc = tileSize * (gunner ? .36f : .025f);
        if (source)
        {
            visual.distance = Mathf.Max(.001f, PlanarDistance(source.transform.position, visual.end));
            foreach (var renderer in source.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
        }
        visual.LateUpdate();
    }

    static float PlanarDistance(Vector3 a, Vector3 b)
    {
        Vector3 delta = a - b;
        delta.y = 0;
        return delta.magnitude;
    }

    void LateUpdate()
    {
        if (target) end = target.transform.position;
        if (tracksShell && !shell) { Destroy(gameObject); return; }
        float t = tracksShell
            ? 1 - Mathf.Clamp01(PlanarDistance(shell.transform.position, end) / distance)
            : (Time.time - launched) / duration;
        var cam = Camera.main;
        if (!cam) return;
        Vector3 destination = end + cam.transform.up * (tile * (isGrenade ? .22f : .46f));
        if (t >= 1)
        {
            if (!tracksShell) CombatImpact.Show(destination, tile, isGrenade);
            Destroy(gameObject);
            return;
        }
        Vector3 lift = cam.transform.up * (4 * arc);
        Vector3 tangent = destination - start + lift * (1 - 2 * t);
        Vector3 local = cam.transform.InverseTransformDirection(tangent);
        float angle = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
        Vector3 position = Vector3.Lerp(start, destination, t) + lift * (t * (1 - t));
        // 炮口和角色一样画在朝向相机的平面上。沿视线补回高度，防止后排高台吞掉前半段弹道。
        float depth = (tile * .75f + 4 * arc * t) * (1 - t);
        Vector3 ray = cam.orthographic ? cam.transform.forward : (position - cam.transform.position).normalized;
        transform.SetPositionAndRotation(position - ray * depth,
            cam.transform.rotation * Quaternion.Euler(0, 0, angle));
    }
}
