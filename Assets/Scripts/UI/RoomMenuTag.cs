using UnityEngine;

public class RoomMenuTag : MonoBehaviour
{
    public enum Kind
    {
        Title,
        Home,
        Join,
        Lobby,
        RoomsContent,
        CreateRoom,
        JoinRoom,
        MainMenu,
        HomeStatus,
        JoinCode,
        Connect,
        JoinBack,
        JoinStatus,
        CodeLabel,
        CopyCode,
        CardPast,
        CardPresent,
        CardFuture,
        CardTime,
        SoloPanel,
        LobbyStatus,
        Play,
        Leave,
        RoomRow,
        RoomRowName,
        RoomRowWhen,
        RoomRowJoin,
        RoomRowDelete,
        EmptyRoom
    }

    public Kind kind;
}
