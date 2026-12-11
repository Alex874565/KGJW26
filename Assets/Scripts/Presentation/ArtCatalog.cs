using UnityEngine;

[CreateAssetMenu(menuName = "Carol/Art Catalog", fileName = "ArtCatalog")]
public class ArtCatalog : ScriptableObject
{
    [Header("Drop sprites here. Empty slots use flat placeholders.")]
    public Sprite present;
    public Sprite past;
    public Sprite future;
    public Sprite floor;
    public Sprite wall;
    public Sprite fallenObstacle;
    public Sprite fallenPath;
    public Sprite futureFall;
    public Sprite crumble;
    public Sprite entrance;
    public Sprite bell;
    public Sprite door;
    public Sprite feast;
    public Sprite tree;
    public Sprite house;
    public Sprite pictureSpot;
    public Sprite interactable;
    public Sprite ping;
    public Material spriteMaterial;

    public Sprite ForKind(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.Floor: return floor;
            case PieceKind.Wall: return wall;
            case PieceKind.FallenObstacle: return fallenObstacle;
            case PieceKind.FallenPath: return fallenPath;
            case PieceKind.FutureFall: return futureFall;
            case PieceKind.Crumble: return crumble;
            case PieceKind.Entrance: return entrance;
            case PieceKind.Bell: return bell;
            case PieceKind.Door: return door;
            case PieceKind.Feast: return feast;
            case PieceKind.Tree: return tree;
            case PieceKind.House: return house;
            case PieceKind.PictureSpot: return pictureSpot;
            case PieceKind.Interactable: return interactable;
            default: return floor;
        }
    }

    public Sprite ForRole(byte role)
    {
        switch (role)
        {
            case RoleId.Past: return past;
            case RoleId.Future: return future;
            default: return present;
        }
    }
}
