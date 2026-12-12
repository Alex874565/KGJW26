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
        var horizontal = LoadTile("wooden_floor_horizontal");
        if (snow == null || road == null || snowy == null || wood == null || horizontal == null
            || LoadTile("wooden_floor_rise") == null || LoadTile("wooden_floor_fall") == null
            || LoadTile("cranberry_rug") == null || LoadTile("spruce_rug") == null)
        {
            Debug.LogError("Missing tile assets under Assets/Art/Tiles.");
            return;
        }

        var returnPath = EditorSceneManager.GetActiveScene().path;
        PaintScene("Assets/Scenes/Prologue.unity", snow, road, snowy, wood, PaintPrologue);
        PaintScene("Assets/Scenes/Day1.unity", snow, road, snowy, wood, PaintDay1);
        PaintScene("Assets/Scenes/Day2.unity", snow, road, snowy, wood, PaintDay2);
        PaintScene("Assets/Scenes/Day3.unity", snow, road, snowy, horizontal, PaintDay3);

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
        BlockBuilding(blocked, 1, 4, 3, 3);
        BlockBuilding(blocked, 1, 15, 3, 3);
        BlockBuilding(blocked, 11, 6, 3, 3);
        BlockBuilding(blocked, 20, 15, 3, 3);
        BlockBuilding(blocked, 10, 9, 2, 3);

        // South choice: center wreck lane and the side lane.
        Fill(roads, 11, 1, 11, 2, road, blocked);
        Fill(roads, 8, 2, 12, 4, snowy, blocked);
        Fill(roads, 11, 2, 11, 4, road, blocked);

        // Junction, west lane, east lane, tree court.
        Fill(roads, 8, 4, 15, 8, snowy, blocked);
        Fill(roads, 4, 4, 6, 13, snowy, blocked);
        Fill(roads, 7, 5, 7, 7, road, blocked);
        Fill(roads, 17, 4, 19, 13, snowy, blocked);
        Fill(roads, 16, 4, 16, 5, road, blocked);
        Fill(roads, 16, 10, 16, 11, road, blocked);
        Fill(roads, 8, 9, 15, 13, snowy, blocked);
        Fill(roads, 12, 9, 14, 13, road, blocked);
        Fill(roads, 20, 9, 21, 11, snowy, blocked);

        // North plaza ring: snow, snowman, hat.
        Fill(roads, 1, 14, 8, 18, snowy, blocked);
        Fill(roads, 9, 14, 15, 18, road, blocked);
        Fill(roads, 16, 14, 22, 18, snowy, blocked);
    }

    // The indoor maps have a parquet entry, rug paths and snow outside the door.
    static void PaintEntry(Tilemap roads, Tile snow)
    {
        var rise = LoadTile("wooden_floor_rise");
        var fall = LoadTile("wooden_floor_fall");
        for (int x = 1; x <= 22; x++)
        {
            if (x == 7 || x == 16)
                continue;
            for (int y = 1; y <= 3; y++)
                roads.SetTile(new Vector3Int(x, y, 0), (x + y) % 2 == 0 ? rise : fall);
        }
        Fill(roads, 10, 1, 12, 1, snow);
    }

    static void PaintDay2(Tilemap ground, Tilemap roads, Tile snow, Tile road, Tile snowy, Tile wood)
    {
        var spruce = LoadTile("spruce_rug");
        var cranberry = LoadTile("cranberry_rug");
        Fill(ground, 0, 0, 23, 3, snow);
        Fill(ground, 0, 4, 23, 20, wood);
        Fill(ground, 17, 9, 23, 13, snow);
        PaintEntry(roads, snow);
        Fill(roads, 2, 3, 5, 3, cranberry);
        Fill(roads, 18, 3, 21, 3, cranberry);
        Fill(roads, 11, 2, 12, 7, spruce);
        Fill(roads, 10, 3, 13, 3, spruce);
        Fill(roads, 10, 6, 13, 6, spruce);
        Fill(roads, 11, 9, 12, 9, spruce);
        Fill(roads, 9, 10, 14, 12, spruce);
        Fill(roads, 2, 11, 5, 12, spruce);
        Fill(roads, 8, 16, 15, 16, cranberry);
        Fill(roads, 18, 16, 21, 18, spruce);
    }

    static void PaintDay3(Tilemap ground, Tilemap roads, Tile snow, Tile road, Tile snowy, Tile wood)
    {
        var spruce = LoadTile("spruce_rug");
        var cranberry = LoadTile("cranberry_rug");
        Fill(ground, 0, 0, 23, 3, snow);
        Fill(ground, 0, 4, 23, 21, wood);
        PaintEntry(roads, snow);
        Fill(roads, 10, 2, 12, 7, cranberry);
        Fill(roads, 9, 3, 13, 3, cranberry);
        Fill(roads, 9, 6, 13, 6, cranberry);
        Fill(roads, 18, 4, 21, 5, spruce);
        Fill(roads, 10, 9, 13, 12, cranberry);
        Fill(roads, 9, 10, 14, 11, cranberry);
        Fill(roads, 18, 10, 21, 11, spruce);
        Fill(roads, 2, 16, 5, 18, spruce);
        Fill(roads, 11, 15, 14, 19, cranberry);
        Fill(roads, 10, 16, 15, 18, cranberry);
        Fill(roads, 18, 16, 21, 19, spruce);
    }
}
