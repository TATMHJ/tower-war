using UnityEngine;

// 塔根节点保留战斗坐标和朝向。精灵以两脚之间的鞋底为原点。
public sealed class OperatorView : MonoBehaviour
{
    const float SolePosition = .72f;
    const float HeightInTiles = 1.23f;
    GridMap grid;
    Transform unit;
    Quaternion prefabRotation;
    SpriteRenderer body;
    Transform shadow;
    float lastShot = float.NegativeInfinity;
    float interval;
    Sprite[] frames, idleFrames;
    float idleStart, idlePeriod;
    const int FrameCount = 120, Fps = 50;
    const float Pixels = 190f;
    static Sprite[] bowFrames, cannonFrames, bowIdle, cannonIdle;

    // 攻击和待机都从左上角开始切帧，共用同一个鞋底锚点。
    static Sprite[] LoadFrames(string name, int columns, int rows, ref Sprite[] cache)
    {
        if (cache != null && cache[0]) return cache;
        var texture = Resources.Load<Texture2D>(name);
        if (!texture) return null;
        cache = new Sprite[columns * rows];
        float w = texture.width / (float)columns, h = texture.height / (float)rows;
        var pivot = new Vector2(88f, 8f) / 216f;
        for (int i = 0; i < cache.Length; ++i)
        {
            var rect = new Rect(i % columns * w, (rows - 1 - i / columns) * h, w, h);
            cache[i] = Sprite.Create(texture, rect, pivot, 25f * h / 216f, 0, SpriteMeshType.FullRect);
            cache[i].name = name + "_" + i;
        }
        return cache;
    }
    bool gunner;
    float spriteHeight;
    Material spriteMaterial;

    void OnDestroy()
    {
        if (spriteMaterial) Destroy(spriteMaterial);
    }

    public static bool Attach(GameObject root, GridMap map, bool ghost)
    {
        bool artillery = root.GetComponent<Ground_artillery>();
        if (!artillery && !root.GetComponent<Mechanical_crossbow>()) return false;
        string spriteName = artillery ? "Howitzer" : "Crossbow";
        var sequence = artillery ? LoadFrames("HowitzerAttack", 10, 12, ref cannonFrames)
                                 : LoadFrames("CrossbowAttack", 10, 12, ref bowFrames);
        if (sequence == null) return false;

        foreach (var renderer in root.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
        foreach (var collider in root.GetComponentsInChildren<Collider>()) collider.enabled = false;

        // 抵消导入的模型缩放，让朝向相机的精灵保持等比。
        var anchor = new GameObject("角色锚点").transform;
        anchor.SetParent(root.transform, false);
        Vector3 scale = root.transform.lossyScale;
        anchor.localScale = new Vector3(1 / scale.x, 1 / scale.y, 1 / scale.z);
        var view = root.AddComponent<OperatorView>();
        view.unit = root.transform;
        view.grid = map;
        view.gunner = artillery;
        var tower = root.GetComponent<Tower>();
        view.prefabRotation = ghost ? root.transform.rotation : tower.towerType.towerPrefab.transform.rotation;
        view.body = new GameObject(spriteName).AddComponent<SpriteRenderer>();
        view.body.transform.SetParent(anchor, false);
        view.frames = sequence;
        view.body.sprite = sequence[view.ReleaseFrame - 1];
        if (!ghost)
        {
            view.idleFrames = artillery ? LoadFrames("HowitzerIdle", 9, 9, ref cannonIdle)
                                        : LoadFrames("CrossbowIdle", 9, 9, ref bowIdle);
            // 按格子错开呼吸和眨眼，不消耗战斗随机数。Time.time 随游戏暂停。
            map.WorldToGrid(root.transform.position, out int x, out int y);
            float phase = Mathf.Repeat(x * .382f + y * .788f, 1f);
            view.idlePeriod = (artillery ? 3.6f : 3.24f) + .24f * (phase - .5f);
            view.idleStart = Time.time - phase * view.idlePeriod;
        }
        view.body.spriteSortPoint = SpriteSortPoint.Pivot;
        view.body.color = new Color(1, 1, 1, ghost ? .58f : 1);
        view.spriteHeight = Pixels / 25f;
        if (!ghost)
        {
            var hit = view.body.gameObject.AddComponent<BoxCollider>();
            hit.center = new Vector3(0, 3.65f, 0);
            hit.size = new Vector3(4.3f, 7.3f, .12f);
        }
        view.shadow = new GameObject("脚下阴影").transform;
        view.shadow.SetParent(anchor, false);
        view.shadow.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        var shade = view.shadow.gameObject.AddComponent<MeshRenderer>();
        shade.sharedMaterial = view.body.sharedMaterial;
        view.spriteMaterial = new Material(Resources.Load<Shader>("OperatorSprite"));
        view.spriteMaterial.SetFloat("_DepthScale", map.tileSize * HeightInTiles / view.spriteHeight);
        view.body.sharedMaterial = view.spriteMaterial;
        var props = new MaterialPropertyBlock();
        props.SetColor("_Color", new Color(0, 0, 0, ghost ? .16f : .34f));
        shade.SetPropertyBlock(props);
        view.shadow.localScale = new Vector3(.33f, .001f, .062f) * map.tileSize;
        view.LateUpdate();
        return true;
    }

    int ReleaseFrame => gunner ? 54 : 34;

    public void Shot(Enemy enemy, ArtilleryShell shell = null)
    {
        lastShot = Time.time;
        float speed = GetComponent<Tower>().towerType.towerAttackSpeed;
        interval = speed > 0 ? 1f / speed : 1f;
        // 待机首帧与瞄准末帧相同，回位后从这里接入呼吸。
        idleStart = lastShot + interval;
        // 瞄准方向可能在本次 Update 中刚改变，先同步镜像和脚底坐标。
        LateUpdate();
        if (!enemy || !Camera.main) return;
        var muzzle = gunner ? new Vector2(101, 116) : new Vector2(117, 87);
        if (body.flipX) muzzle.x = -muzzle.x;
        var start = body.transform.position + body.transform.rotation * (Vector3)muzzle
                    * (grid.tileSize * HeightInTiles / Pixels);
        OperatorProjectile.Launch(start, enemy, shell, gunner, grid.tileSize);
    }

    void Animate()
    {
        float age = Time.time - lastShot;
        if (age >= interval)
        {
            if (idleFrames != null)
            {
                float phase = Mathf.Repeat((Time.time - idleStart) / idlePeriod, 1f);
                int idleIndex = Mathf.Min((int)(phase * idleFrames.Length), idleFrames.Length - 1);
                SetFrame(idleFrames[idleIndex]);
            }
            return;
        }
        // 开火后优先保留后坐节奏，短冷却只压缩回位与下一次抬手。
        const float clip = (float)FrameCount / Fps;
        float cycle = Mathf.Min(interval, clip);
        float recoil = Mathf.Min(gunner ? .22f : .10f, cycle * .35f);
        // 冷却长于动作时在第 0 帧停留，直到该开始下一次瞄准。
        float rest = (FrameCount - ReleaseFrame) / (float)Fps;
        float playTime = age - Mathf.Clamp(age - rest, 0, interval - cycle);
        if (playTime > recoil)
            playTime = Mathf.Lerp(recoil, clip, (playTime - recoil) / (cycle - recoil));
        int index = (ReleaseFrame + Mathf.FloorToInt(playTime * Fps)) % FrameCount;
        SetFrame(frames[index]);
    }

    void SetFrame(Sprite sprite)
    {
        if (body.sprite != sprite) body.sprite = sprite;
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (!cam || !grid) return;
        var foot = unit.position;
        foot.y = grid.origin.y + .065f;
        var right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
        var forward = Vector3.Cross(right, Vector3.up);
        float rise = Mathf.Max(.1f, grid.platformSlotHeight - grid.groundSlotHeight) + .1f;
        if (grid.WorldToGrid(unit.position, out int x, out int y))
        {
            if (grid.GetTile(x, y).tileType == TileMap.PlatformSlot)
                foot.y += rise;
            else if (grid.WorldToGrid(foot - forward * grid.tileSize, out int nearX, out int nearY)
                && grid.GetTile(nearX, nearY).tileType == TileMap.PlatformSlot)
            {
                // 以前排高台顶边投影到路面的位置为可见格子的近端。
                Vector3 edge = foot - forward * (.5f * grid.tileSize) + Vector3.up * rise;
                Vector3 ray = cam.orthographic ? cam.transform.forward : edge - cam.transform.position;
                if (ray.y < -.001f)
                {
                    float hidden = Vector3.Dot(ray, forward) * rise / -ray.y;
                    foot += forward * (SolePosition * Mathf.Clamp(hidden, 0, grid.tileSize * .5f));
                }
            }
        }
        foot -= forward * ((SolePosition - .5f) * grid.tileSize);
        shadow.SetPositionAndRotation(foot, Quaternion.LookRotation(forward));
        float size = grid.tileSize * HeightInTiles / spriteHeight;
        var aim = unit.rotation * Quaternion.Inverse(prefabRotation) * Vector3.right;
        float horizontal = Vector3.Dot(aim, right);
        body.flipX = horizontal < -.01f;
        Animate();
        body.transform.localScale = Vector3.one * size;
        body.transform.SetPositionAndRotation(foot, cam.transform.rotation);
    }
}
