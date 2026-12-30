using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 一个可复用网格，不创建碰撞器。塔本身提供实际射程。
internal sealed class PlacementRange
{
    readonly GameObject root = new GameObject("放置攻击范围");
    readonly Mesh mesh = new Mesh { name = "攻击范围网格" };
    readonly Material material = new Material(Resources.Load<Shader>("PlacementRange"));
    readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<Vector4> uv = new List<Vector4>();
    readonly List<Vector4> edges = new List<Vector4>();
    readonly List<int> indices = new List<int>();
    Tower lastTower;
    MapTile lastTile;
    int lastFacing;

    public PlacementRange()
    {
        root.layer = LayerMask.NameToLayer("Ignore Raycast");
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = root.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        mesh.MarkDynamic();
    }

    public void Show(GridMap grid, Tower tower)
    {
        var tile = tower.currentTile;
        int facing = Mathf.RoundToInt(tower.yRotation / 90f);
        if (tower == lastTower && tile == lastTile && facing == lastFacing) return;
        lastTower = tower;
        lastTile = tile;
        lastFacing = facing;
        var origin = new Vector2Int(tile.gridX, tile.gridY);
        cells.Clear();
        foreach (var p in tower.GetAttackRangeTiles())
            if (grid.InBounds(p.x,p.y)) cells.Add(p);
        cells.Add(origin);
        vertices.Clear();
        uv.Clear();
        edges.Clear();
        indices.Clear();
        float half = grid.tileSize * .5f;
        float platform = Mathf.Max(.1f,grid.platformSlotHeight-grid.groundSlotHeight);
        foreach (var p in cells)
        {
            bool raised = tile.tileType == TileMap.PlatformSlot ||
                          grid.GetTile(p.x,p.y).tileType == TileMap.PlatformSlot;
            var center = grid.GridToWorld(p.x,p.y);
            center.y += raised ? platform + .14f : .05f;
            var bounds = new Vector4(
                cells.Contains(p+Vector2Int.left) ? 0 : 1,
                cells.Contains(p+Vector2Int.down) ? 0 : 1,
                cells.Contains(p+Vector2Int.right) ? 0 : 1,
                cells.Contains(p+Vector2Int.up) ? 0 : 1);
            int offset = vertices.Count;
            float phase = ((p.x-p.y)*256)%40;
            for (int i=0;i<4;i++)
            {
                int x=i&1, y=i>>1;
                vertices.Add(center + new Vector3((2*x-1)*half,0,(2*y-1)*half));
                uv.Add(new Vector4(x,y,phase,p==origin ? 1 : 0));
                edges.Add(bounds);
            }
            indices.Add(offset); indices.Add(offset+2); indices.Add(offset+1);
            indices.Add(offset+1); indices.Add(offset+2); indices.Add(offset+3);
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0,uv);
        mesh.SetUVs(1,edges);
        mesh.SetTriangles(indices,0);
        root.SetActive(true);
    }

    public void Hide()
    {
        lastTower = null;
        lastTile = null;
        if (root) root.SetActive(false);
    }

    public void Dispose()
    {
        Object.Destroy(root);
        Object.Destroy(mesh);
        Object.Destroy(material);
    }
}
