using UnityEngine;
using UnityEngine.Tilemaps;

public class LevelWorld : MonoBehaviour
{
    public Grid grid;
    public Tilemap ground;
    public Tilemap roads;
    public Tilemap background;
    public Tilemap collision;
    public TileBase defaultGroundTile;

    public bool HasEnvironment => ground != null || roads != null || background != null || collision != null;

    /// <summary>True only when the Collision tilemap has painted tiles. An empty layer must not suppress recipe walls.</summary>
    public bool HasPaintedCollision => TilemapHasTiles(collision);

    public bool HasPaintedGround => TilemapHasTiles(ground);

    static bool TilemapHasTiles(Tilemap map)
    {
        if (map == null)
        {
            return false;
        }

        map.CompressBounds();
        var bounds = map.cellBounds;
        if (bounds.size.x <= 0 || bounds.size.y <= 0)
        {
            return false;
        }

        foreach (var cell in bounds.allPositionsWithin)
        {
            if (map.GetTile(cell) != null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Ensures every cell in the level rect has ground. Painted tiles are kept;
    /// only empty cells get <see cref="defaultGroundTile"/>. Partial paint used to
    /// skip this entirely and left the map spilling past the tilemap.
    /// </summary>
    public void FillDefaultGroundIfEmpty(int width, int height)
    {
        if (ground == null || defaultGroundTile == null || width <= 0 || height <= 0)
        {
            return;
        }

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var cell = new Vector3Int(x, y, 0);
                if (ground.GetTile(cell) == null)
                {
                    ground.SetTile(cell, defaultGroundTile);
                }
            }
        }
    }

    public void ApplyGradeMaterial(Material source)
    {
        if (source == null)
        {
            return;
        }

        Assign(ground, source);
        Assign(roads, source);
        Assign(background, source);
    }

    static void Assign(Tilemap map, Material source)
    {
        if (map == null)
        {
            return;
        }

        var renderer = map.GetComponent<TilemapRenderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = source;
        }
    }

    /// <summary>Build tilemap collision now, instead of on the first step into it.</summary>
    public void BakeCollision()
    {
        if (collision == null)
            return;

        var tiles = collision.GetComponent<TilemapCollider2D>();
        if (tiles != null)
            tiles.ProcessTilemapChanges();

        var composite = collision.GetComponent<CompositeCollider2D>();
        if (composite != null)
            composite.GenerateGeometry();
    }
}
