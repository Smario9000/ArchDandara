using System;
using System.Collections.Generic;
namespace CampTravel {
internal sealed class Travel {
    internal readonly HashSet<string> Received = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    internal readonly HashSet<string> Known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    internal readonly string[] Camps = {
        "A1_FavelaHub",
        "A1_ForestEdge",
        "A4_DreamStone",
        "A1_BridgePath",
        "A2_BeforeWriter",
        "A2_DesertCamp",
        "A3_Camp",
        "AF_1",
        "AF_D4",
        "AF_FinalCamp",
        "AB_FieldCamp",
        "AFEAR_A_7",
        "AFEAR_Bridge",
        "AFEAR_K_Camp",
        "AFEAR_M_Camp",
        "AFEAR_T_7",
        "AFEAR_Cage_PreRoom",
    };
    internal static bool Vanilla(string id) {
        return id!=null && (id.StartsWith("AFEAR_FinalPath", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("AFEAR_Boss", StringComparison.OrdinalIgnoreCase));
    }
    // Never shuffle an edge into or out of the protected route.
    internal static bool FixedEntrance(string from, string to) {
        return Vanilla(from) || Vanilla(to);
    }
    internal readonly string[] Names = {"The Village Center", "Creation Meadow", "Dream Lands", "Village Outskirts", "Writer Approach", "Desert Camp", "Reasoning Lock", "The Breach in the Wall", "Guardhouse", "Eldarian Gates", "Capital Outskirts", "The Golden Breach", "Hidden Bridge", "The Masquerade Welcome", "Ateles' Study", "Ticket Office", "Passage of The Exiled"};
    internal int Index(string id) { return Array.FindIndex(Camps,c=>String.Equals(c,id,StringComparison.OrdinalIgnoreCase)); }
    internal string Label(string id) { int i=Index(id); return i<0?id:Names[i]; }
    internal bool Grant(string item) {
        for(int i=0;i<Names.Length;i++) if(item=="Camp - "+Names[i]) { Received.Add(Camps[i]); return true; }
        return false;
    }
    internal bool CanTravel(string target) {
        if (Vanilla(target)) return false;
        return !String.IsNullOrEmpty(target) && (Index(target)<0 || Received.Contains(target) || ArchDandara.Game.SaveSync.GetReceivedItemCount("Camp - "+Label(target))>0);
    }
    internal string Status(string id) {
        if (Vanilla(id)) return "VANILLA";
        return CanTravel(id) ? (Known.Contains(id) ? "READY" : "RECEIVED / UNVISITED")
                             : (Known.Contains(id) ? "VISITED / LOCKED" : "UNVISITED / LOCKED");
    }
    internal IList<string> Choices(IList<string> discovered, Predicate<string> valid) {
        var result = new List<string>(discovered);
        result.RemoveAll(Vanilla);
        Known.Clear();
        Known.UnionWith(result);
        for (int i=0;i<Camps.Length;i++)
            if (ArchDandara.Game.SaveSync.HasCheckedLocation(183+i) || ArchDandara.Game.Souls.Pending.Contains(183+i)) Known.Add(Camps[i]);
        foreach (var id in Camps)
            if (!result.Contains(id) && valid(id)) result.Add(id);
        return result;
    }
}
}
