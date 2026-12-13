using UnityEngine;

[CreateAssetMenu(menuName = "Carol/Art Catalog", fileName = "ArtCatalog")]
public class ArtCatalog : ScriptableObject
{
    [Header("Characters and scenery")]
    public Sprite present;
    public Sprite past;
    public Sprite future;
    [Tooltip("Present flee sheet: [0]=idle, [1],[2]=walk. Empty = use present only.")]
    public Sprite[] presentFrames;
    [Tooltip("Past flee sheet: [0]=idle, [1],[2]=walk.")]
    public Sprite[] pastFrames;
    [Tooltip("Future flee sheet: [0]=idle, [1],[2]=walk.")]
    public Sprite[] futureFrames;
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
    [Tooltip("Lit / decorated tree (Act complete look).")]
    public Sprite treeLit;
    [Tooltip("Snow-capped yard tree from fruitsnow.png.")]
    public Sprite treeSnowy;
    [Tooltip("Apple tree for the Day 2 orchard pick.")]
    public Sprite treeApple;
    public Sprite house;
    public Sprite pictureSpot;
    public Sprite interactable;
    [Tooltip("Map ping arrow from VFX/whitewhites.png. Tinted with the role color.")]
    public Sprite ping;
    [Header("Role marks")]
    [Tooltip("Past interactable mark — rewind clock from interactives.png.")]
    public Sprite pastMark;
    [Tooltip("White bang from VFX/whitewhites.png. Only on objects Future can materialize (cream tint).")]
    public Sprite futureMark;
    [Tooltip("Crossed candy canes. The X on dangers and on objects Future should not bring in.")]
    public Sprite candyCross;
    [Header("Props")]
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
    [Tooltip("Stool from chairtable.png.")]
    public Sprite chair;
    public Sprite tableCloth;
    public Sprite box1;
    public Sprite box2;
    [Tooltip("East-west rail from fence.png.")]
    public Sprite fence;
    [Tooltip("North-south post. Same height as the rail fence.")]
    public Sprite fenceNorthSouth;
    [Tooltip("Taller post for a corner, where a rail would not turn.")]
    public Sprite fenceCorner;
    public Sprite stocking;
    public Sprite petBowl;
    public Sprite petBowlFilled;
    public Sprite toy1;
    public Sprite toy2;
    public Sprite toy3;
    public Sprite npcMale;
    public Sprite npcFemale;
    public Sprite shardJoy;
    public Sprite shardKindness;
    public Sprite shardLove;
    [Header("Minor prop sheet extras")]
    public Sprite shovel;
    public Sprite scarf;
    public Sprite hat;
    public Sprite snowMound;
    public Sprite crate;
    public Sprite wreath;
    public Sprite petFood;
    public Sprite packet;
    public Sprite ornament;
    public Sprite bowl;
    public Sprite smallStone;
    [Header("Incoming prop art")]
    public Sprite bed;
    public Sprite fireplace;
    public Sprite fireplaceLit;
    public Sprite nose;
    [Tooltip("Bookcase from walls.png (wall_bookcase).")]
    public Sprite library;
    [Tooltip("Wooden end cap from walls.png (wall_cap). Drawn on pressure plates.")]
    public Sprite pressurePlate;
    public Material spriteMaterial;

    public Sprite ForKind(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.Floor: return floor;
            case PieceKind.Wall: return wall;
            case PieceKind.FallenObstacle: return fallenObstacle != null ? fallenObstacle : snowMound;
            case PieceKind.FallenPath: return fallenPath != null ? fallenPath : snowMound;
            case PieceKind.FutureFall: return futureFall;
            case PieceKind.Crumble: return crumble;
            case PieceKind.Entrance: return entrance != null ? entrance : wreath;
            case PieceKind.Bell: return bell;
            case PieceKind.Door: return door;
            case PieceKind.Feast: return feast;
            case PieceKind.Tree: return tree;
            case PieceKind.TreeSnowy: return treeSnowy != null ? treeSnowy : tree;
            case PieceKind.TreeApple: return treeApple != null ? treeApple : tree;
            case PieceKind.House: return house;
            case PieceKind.PictureSpot: return pictureSpot;
            case PieceKind.Interactable: return interactable;
            case PieceKind.ChristmasLights: return christmasLights;
            case PieceKind.PresentBox: return presentBox;
            case PieceKind.SnowmanBroken: return snowmanBroken != null ? snowmanBroken : snowMound;
            case PieceKind.SnowmanBuilt: return snowmanBuilt != null ? snowmanBuilt : ForKind(PieceKind.SnowmanBroken);
            case PieceKind.Stones: return stones;
            case PieceKind.CarrotBox: return carrotBox;
            case PieceKind.Speaker: return speaker != null ? speaker : crate;
            case PieceKind.Building1: return building1;
            case PieceKind.Building2: return building2;
            case PieceKind.Table: return table;
            case PieceKind.Chair: return chair;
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
            case PieceKind.ToolTarget: return snowMound != null ? snowMound : fallenObstacle;
            case PieceKind.Assemble: return snowmanBroken != null ? snowmanBroken : snowMound;
            case PieceKind.Gate: return npcMale;
            case PieceKind.FuturePick: return feast;
            case PieceKind.Shard: return ForShard(null);
            case PieceKind.Shovel: return shovel != null ? shovel : interactable;
            case PieceKind.Scarf: return scarf != null ? scarf : stocking;
            case PieceKind.Hat: return hat != null ? hat : presentBox;
            case PieceKind.SnowMound: return snowMound != null ? snowMound : snowmanBroken;
            case PieceKind.Crate: return crate != null ? crate : box2;
            case PieceKind.Wreath: return wreath;
            case PieceKind.Ornament: return ornament;
            case PieceKind.SmallStone: return smallStone;
            case PieceKind.Bowl: return bowl;
            case PieceKind.PetFood: return petFood;
            case PieceKind.Packet: return packet;
            case PieceKind.Post: return fenceCorner;
            // Keep the drop points visible with existing drawings while the art is in production.
            case PieceKind.Nose: return nose != null ? nose : ornament;
            case PieceKind.Bed: return bed != null ? bed : scarf;
            case PieceKind.Fireplace: return fireplace != null ? fireplace : crate;
            case PieceKind.FireplaceLit: return fireplaceLit != null ? fireplaceLit : ForKind(PieceKind.Fireplace);
            case PieceKind.Library: return library;
            default: return null;
        }
    }

    /// <summary>
    /// Day 1 Joy = yellow, Day 2 Kindness = blue, Day 3 Love = red (Props/shards.png).
    /// </summary>
    public Sprite ForShard(string taskId)
    {
        if (!string.IsNullOrEmpty(taskId))
        {
            if (taskId.Equals("kindness", System.StringComparison.OrdinalIgnoreCase)
                && shardKindness != null)
            {
                return shardKindness;
            }

            if (taskId.Equals("love", System.StringComparison.OrdinalIgnoreCase)
                && shardLove != null)
            {
                return shardLove;
            }
        }

        if (shardJoy != null)
        {
            return shardJoy;
        }

        if (shardKindness != null)
        {
            return shardKindness;
        }

        if (shardLove != null)
        {
            return shardLove;
        }

        return ornament;
    }

    public Sprite ForRole(byte role)
    {
        var frames = ForRoleFrames(role);
        if (frames != null && frames.Length > 0 && frames[0] != null)
        {
            return frames[0];
        }

        switch (role)
        {
            case RoleId.Past: return past;
            case RoleId.Future: return future;
            default: return present;
        }
    }

    public Sprite[] ForRoleFrames(byte role)
    {
        switch (role)
        {
            case RoleId.Past: return pastFrames;
            case RoleId.Future: return futureFrames;
            default: return presentFrames;
        }
    }
}
