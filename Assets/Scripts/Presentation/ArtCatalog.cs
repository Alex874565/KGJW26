using UnityEngine;

[CreateAssetMenu(menuName = "Carol/Art Catalog", fileName = "ArtCatalog")]
public class ArtCatalog : ScriptableObject
{
    [Header("Drop sprites here. Empty slots use flat placeholders.")]
    public Sprite present;
    public Sprite past;
    public Sprite future;
    public Sprite floor;
    [Tooltip("Optional. Walls are usually Collision tiles or invisible blockers; corridors use Fence.")]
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
    [Header("Role marks. Empty slots use generated placeholders.")]
    [Tooltip("Past interactable mark — rewind clock.")]
    public Sprite pastMark;
    [Tooltip("Future danger mark — X.")]
    public Sprite futureMark;
    [Header("Props. Empty slots use flat placeholders.")]
    public Sprite christmasLights;
    public Sprite presentBox;
    public Sprite snowmanBroken;
    public Sprite snowmanBuilt;
    public Sprite stones;
    public Sprite carrotBox;
    public Sprite speaker;
    public Sprite building1;
    public Sprite building2;
    public Sprite table;
    public Sprite tableCloth;
    public Sprite box1;
    public Sprite box2;
    public Sprite fence;
    public Sprite stocking;
    public Sprite petBowl;
    public Sprite petBowlFilled;
    public Sprite toy1;
    public Sprite toy2;
    public Sprite toy3;
    public Sprite npcMale;
    public Sprite npcFemale;
    public Sprite shardJoy;
    public Sprite shardGenerosity;
    public Sprite shardLove;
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
            case PieceKind.ChristmasLights: return christmasLights;
            case PieceKind.PresentBox: return presentBox;
            case PieceKind.SnowmanBroken: return snowmanBroken;
            case PieceKind.SnowmanBuilt: return snowmanBuilt;
            case PieceKind.Stones: return stones;
            case PieceKind.CarrotBox: return carrotBox;
            case PieceKind.Speaker: return speaker;
            case PieceKind.Building1: return building1;
            case PieceKind.Building2: return building2;
            case PieceKind.Table: return table;
            case PieceKind.TableCloth: return tableCloth;
            case PieceKind.Box1: return box1;
            case PieceKind.Box2: return box2;
            case PieceKind.Fence: return fence;
            case PieceKind.Stocking: return stocking;
            case PieceKind.PetBowl: return petBowl;
            case PieceKind.PetBowlFilled: return petBowlFilled;
            case PieceKind.Toy1: return toy1;
            case PieceKind.Toy2: return toy2;
            case PieceKind.Toy3: return toy3;
            case PieceKind.NpcMale: return npcMale;
            case PieceKind.NpcFemale: return npcFemale;
            case PieceKind.LostItem: return toy1;
            case PieceKind.ItemSocket: return pictureSpot;
            case PieceKind.ToolTarget: return fallenObstacle;
            case PieceKind.Assemble: return snowmanBroken;
            case PieceKind.Gate: return npcMale;
            case PieceKind.FuturePick: return carrotBox;
            case PieceKind.Shard: return shardJoy != null ? shardJoy : presentBox;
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
