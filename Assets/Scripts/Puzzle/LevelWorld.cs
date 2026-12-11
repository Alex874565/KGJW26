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
    public bool HasCollision => collision != null;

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
                if (ground.GetTile(new Vector3Int(x, y, 0)) != null)
                {
                    return;
                }
            }
        }

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                ground.SetTile(new Vector3Int(x, y, 0), defaultGroundTile);
            }
        }
    }
}
