using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Paints Ground (snow / wood) and Roads (road / snowy road) to match each day's layout.
/// </summary>
public static class PaintLevelTilemaps
{
    [MenuItem("Tools/Christmas/Paint Level Tilemaps")]
    public static void PaintAll()
    {
        TileArtWiring.Wire();
        var snow = LoadTile("ground");
        var road = LoadTile("road");
        var snowy = LoadTile("snowy_road");
        var wood = LoadTile("wooden_floor");
        if (snow == null || road == null || snowy == null || wood == null)
        {
            Debug.LogError("Missing tile assets under Assets/Art/Tiles.");
            return;
        }

        var returnPath = EditorSceneManager.GetActiveScene().path;
        PaintScene("Assets/Scenes/Prologue.unity", snow, road, snowy, wood, PaintPrologue);
        PaintScene("Assets/Scenes/Day1.unity", snow, road, snowy, wood, PaintDay1);
        PaintScene("Assets/Scenes/Day2.unity", snow, road, snowy, wood, PaintDay2);
        PaintScene("Assets/Scenes/Day3.unity", snow, road, snowy, wood, PaintDay3);

        if (!string.IsNullOrEmpty(returnPath) && System.IO.File.Exists(returnPath))
        {
            EditorSceneManager.OpenScene(returnPath, OpenSceneMode.Single);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Level tilemaps painted (snow, roads, snowy roads, wood floors).");
    }

    delegate void Painter(Tilemap ground, Tilemap roads, Tile snow, Tile road, Tile snowy, Tile wood);

    static Tile LoadTile(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Tile>("Assets/Art/Tiles/" + name + ".asset");
    }

    static void PaintScene(string path, Tile snow, Tile road, Tile snowy, Tile wood, Painter paint)
    {
        if (!System.IO.File.Exists(path))
        {
            return;
        }

        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        var world = Object.FindFirstObjectByType<LevelWorld>();
        if (world == null || world.ground == null || world.roads == null)
        {
            Debug.LogWarning("No LevelWorld tilemaps in " + path);
            return;
        }

        world.ground.ClearAllTiles();
        world.roads.ClearAllTiles();
        paint(world.ground, world.roads, snow, road, snowy, wood);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void Fill(Tilemap map, int x0, int y0, int x1, int y1, Tile tile, HashSet<Vector3Int> blocked = null)
    {
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                var cell = new Vector3Int(x, y, 0);
                if (blocked != null && blocked.Contains(cell))
                {
                    continue;
                }

                map.SetTile(cell, tile);
            }
        }
    }

    static void BlockBuilding(HashSet<Vector3Int> blocked, int x, int y, int spanX, int spanY)
    {
        for (int yy = y; yy < y + spanY; yy++)
        {
            for (int xx = x; xx < x + spanX; xx++)
            {
                blocked.Add(new Vector3Int(xx, yy, 0));
            }
        }
    }

    static void PaintPrologue(Tilemap ground, Tilemap roads, Tile snow, Tile road, Tile snowy, Tile wood)
    {
        Fill(ground, 0, 0, 13, 9, snow);
        Fill(roads, 6, 1, 8, 8, road);
        for (int y = 1; y <= 8; y++)
        {
            roads.SetTile(new Vector3Int(5, y, 0), snowy);
            roads.SetTile(new Vector3Int(9, y, 0), snowy);
        }

        Fill(roads, 1, 4, 12, 4, snowy);
        roads.SetTile(new Vector3Int(7, 4, 0), road);
    }

    static void PaintDay1(Tilemap ground, Tilemap roads, Tile snow, Tile road, Tile snowy, Tile wood)
    {
        Fill(ground, 0, 0, 23, 19, snow);
        var blocked = new HashSet<Vector3Int>();
        BlockBuilding(blocked, 2, 5, 3, 3);
        BlockBuilding(blocked, 18, 5, 3, 3);
        BlockBuilding(blocked, 2, 11, 4, 3);
        BlockBuilding(blocked, 17, 11, 4, 3);
        BlockBuilding(blocked, 9, 16, 2, 3);

        // Spine from the entrance through every Past gap to the shard.
        Fill(roads, 10, 1, 12, 17, road, blocked);

        // Lower market: front of stalls, then west to rocks and east to the dig.
        Fill(roads, 2, 4, 21, 4, snowy, blocked);
        Fill(roads, 5, 5, 5, 8, snowy, blocked);   // west stall approach
        Fill(roads, 5, 8, 10, 8, snowy, blocked);   // to rocks (7,8)
        Fill(roads, 12, 5, 16, 5, snowy, blocked);
        Fill(roads, 16, 5, 16, 8, snowy, blocked);  // to dig / crumble (16,7-8)
        Fill(roads, 15, 7, 16, 7, road, blocked);

        // Mid choke street — keeps the lane readable at the bridge.
        Fill(roads, 1, 9, 22, 9, snowy, blocked);
        Fill(roads, 10, 9, 12, 9, road, blocked);

        // Market square around the snowman, with spurs to clue props.
        Fill(roads, 8, 11, 14, 13, snowy, blocked);
        Fill(roads, 10, 11, 12, 13, road, blocked);
        Fill(roads, 5, 12, 9, 12, snowy, blocked);  // hat / speaker west
        Fill(roads, 6, 12, 7, 14, snowy, blocked);  // scarf
        Fill(roads, 13, 12, 16, 12, snowy, blocked); // carrot east
        Fill(roads, 16, 12, 16, 14, snowy, blocked); // lights

        // Front of upper stalls + path up to the tree / shard.
        Fill(roads, 2, 10, 6, 10, snowy, blocked);
        Fill(roads, 16, 10, 21, 10, snowy, blocked);
        Fill(roads, 1, 15, 22, 15, snowy, blocked);
        Fill(roads, 10, 15, 12, 15, road, blocked);
        Fill(roads, 11, 16, 12, 17, road, blocked); // shard approach
        Fill(roads, 8, 16, 8, 17, snowy, blocked);  // beside the tree
    }

    static void PaintDay2(Tilemap ground, Tilemap roads, Tile snow, Tile road, Tile snowy, Tile wood)
    {
        Fill(ground, 0, 0, 23, 3, snow);
        Fill(ground, 0, 4, 23, 19, wood);
        var blocked = new HashSet<Vector3Int>();
        BlockBuilding(blocked, 2, 5, 3, 3);
        BlockBuilding(blocked, 18, 5, 3, 3);
        BlockBuilding(blocked, 2, 13, 4, 3);
        BlockBuilding(blocked, 17, 13, 4, 3);

        Fill(roads, 10, 1, 12, 3, road);
        Fill(roads, 10, 4, 12, 18, road, blocked);
        foreach (int y in new[] { 3, 7, 11, 16 })
        {
            Fill(roads, 1, y, 22, y, y == 3 ? snowy : road, blocked);
            for (int x = 10; x <= 12; x++)
            {
                var cell = new Vector3Int(x, y, 0);
                if (!blocked.Contains(cell))
                {
                    roads.SetTile(cell, road);
                }
            }
        }

        Fill(roads, 4, 5, 9, 10, road, blocked);
        Fill(roads, 14, 5, 21, 10, road, blocked);
        Fill(roads, 4, 13, 9, 17, road, blocked);
        Fill(roads, 14, 13, 21, 17, road, blocked);
        Fill(roads, 5, 17, 18, 18, road, blocked);
    }

    static void PaintDay3(Tilemap ground, Tilemap roads, Tile snow, Tile road, Tile snowy, Tile wood)
    {
        Fill(ground, 0, 0, 17, 3, snow);
        Fill(ground, 0, 4, 17, 15, wood);
        var blocked = new HashSet<Vector3Int>();
        BlockBuilding(blocked, 2, 5, 3, 3);
        BlockBuilding(blocked, 13, 5, 3, 3);
        BlockBuilding(blocked, 2, 11, 4, 3);

        Fill(roads, 8, 1, 10, 3, road);
        Fill(roads, 8, 4, 10, 14, road, blocked);
        foreach (int y in new[] { 3, 8, 11 })
        {
            Fill(roads, 1, y, 16, y, y == 3 ? snowy : road, blocked);
            for (int x = 8; x <= 10; x++)
            {
                var cell = new Vector3Int(x, y, 0);
                if (!blocked.Contains(cell))
                {
                    roads.SetTile(cell, road);
                }
            }
        }

        Fill(roads, 4, 5, 7, 10, road, blocked);
        Fill(roads, 11, 5, 15, 10, road, blocked);
        Fill(roads, 5, 12, 12, 14, road, blocked);
    }
}
