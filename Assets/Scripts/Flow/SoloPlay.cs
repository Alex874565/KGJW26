using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Local play helpers. 1 player = full solo (all roles + 3-pane split).
/// 2 players = one Present, one Timekeeper (Past + Future, 2-pane split).
/// 3 players = one role each.
/// </summary>
public static class SoloPlay
{
    public static bool Active { get; private set; }

    public static void Begin()
    {
        Active = true;
    }

    public static void End()
    {
        Active = false;
    }

    public static bool LocalControls(byte role)
    {
        if (Active)
        {
            return true;
        }

        var nm = NetworkManager.Singleton;
        if (nm == null)
        {
            return false;
        }

        ulong local = nm.LocalClientId;
        for (int i = 0; i < PartyMember.All.Count; i++)
        {
            var member = PartyMember.All[i];
            if (member != null && member.ClientId.Value == local && member.Role.Value == role)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>This client owns Past and Future (solo or 2-player Timekeeper).</summary>
    public static bool LocalIsTimekeeper =>
        LocalControls(RoleId.Past) && LocalControls(RoleId.Future);

    /// <summary>Need Past/Future camera panes on this machine.</summary>
    public static bool SplitActive => Active || (LocalIsTimekeeper && !LocalControls(RoleId.Present));

    /// <summary>F-latch Past so the mouse stays free for Future.</summary>
    public static bool PastLatchAllowed => Active || LocalIsTimekeeper;
}
