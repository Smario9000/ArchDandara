using System.Collections.Generic;
using System.Linq;
using ArchDandara.Archipelago;
using UnityEngine;

namespace ArchDandara.Game
{
    internal sealed class Souls
    {
        internal static volatile bool Enabled;
        internal static readonly HashSet<long> Pending = new HashSet<long>();
        internal readonly long Id;
        internal readonly string Room, ObjectName, Location, Item;
        internal readonly int Amount;
        private static float nextRetry;

        private Souls(long id, string room, string obj, string location, string item, int amount)
        {
            Id=id; Room=room; ObjectName=obj; Location=location; Item=item; Amount=amount;
        }
        internal static readonly Souls[] All = {
            new Souls(166, "A1_PainterPathB", "Salt Ghost Small", "Library (Soul - Rose)", "Soul of Rose (180 Salt)", 180),
            new Souls(167, "A1_GD9", "Salt Ghost Small", "House of Sadness (Soul - Dolores)", "Soul of Dolores (180 Salt)", 180),
            new Souls(168, "A1_GreatRuins", "Salt Ghost Giant", "Great Ruins (Soul - Agenor)", "Soul of Agenor (4000 Salt)", 4000),
            new Souls(169, "A1_GreatRuins", "Salt Ghost Giant Medium", "Great Ruins (Soul - Leandro)", "Soul of Leandro (900 Salt)", 900),
            new Souls(170, "AB_FirstTrack2", "Salt Ghost Small", "Pleasure Woods (Soul - Milton)", "Soul of Milton (180 Salt)", 180),
            new Souls(171, "AB_ToDesert2", "Salt Ghost Small", "Hoarders Woods (Soul - Carlos)", "Soul of Carlos (180 Salt)", 180),
            new Souls(172, "A2_BeforeWriter", "Salt Ghost Big", "Tower Stairway (Soul - Raider)", "Soul of Raider (450 Salt)", 450),
            new Souls(173, "A3_Back6", "Salt Ghost Small", "Euler's Pass (Soul - Cecília)", "Soul of Cecília (180 Salt)", 180),
            new Souls(174, "A3_BackSecret1", "Salt Ghost Big", "A Good Bargain (Soul - Herch)", "Soul of Herch (450 Salt)", 450),
            new Souls(175, "A3_BackSecret2", "Salt Ghost Big", "Calculus Path (Soul - Duilia)", "Soul of Duilia (450 Salt)", 450),
            new Souls(176, "A3_CribOfIntention", "Salt Ghost Big", "Crib of Intention (Soul - Rufio)", "Soul of Rufio (450 Salt)", 450),
            new Souls(177, "AFEAR_A_1", "Salt Ghost Fear Generic Medium", "Overcast Hidden Entrance (Soul - Victoria)", "Soul of Victoria (66 Salt)", 66),
            new Souls(178, "AFEAR_A_15", "Salt Ghost Fear Generic Medium", "Self Reflection Ways (Soul - Dulce)", "Soul of Dulce (66 Salt)", 66),
            new Souls(179, "AFEAR_K_Maze", "Salt Ghost Fear K Area Medium", "Friendly Gathering (Soul - Pedro)", "Soul of Pedro (420 Salt)", 420),
            new Souls(180, "AFEAR_K_PathB1", "Salt Ghost K Area Medium", "The Example (Soul - Olga)", "Soul of Olga (420 Salt)", 420),
            new Souls(181, "AFEAR_M_Explorer4", "Salt Ghost Fear M Area Medium", "Wrecked Nakaturen Bridge (Soul - Felipe)", "Soul of Felipe (86 Salt)", 86),
            new Souls(182, "AFEAR_T_6", "Salt Ghost Fear T Area Medium", "Waiter's Room (Soul - Ernesto)", "Soul of Ernesto (128 Salt)", 128),
        };
        internal static bool Valid(long id) { return (id>=183 && id<=199) || All.Any(s => s.Id == id); }
        internal static bool Intercept(MoneyDrop drop)
        {
            if (!Enabled || !drop || !SaveSync.IsGameSaveActive || !APSaveProfileService.HasActiveProfile) return false;
            string name=drop.gameObject.name;
            if (!name.StartsWith("Salt Ghost", System.StringComparison.Ordinal)) return false;
            string scene=GameAccess.CurrentScene;
            foreach (var s in All)
            {
                if (s.Room != scene || s.ObjectName != name) continue;
                if (!SaveSync.HasCheckedLocation(s.Id) && Pending.Add(s.Id))
                {
                    SaveSync.Save();
                    MLLog.Msg("[Soul] Queued " + s.Location);
                    nextRetry=0;
                }
                return true;
            }
            return false;
        }
        // Persist each discovery until the server reports it checked, even across reconnects.
        internal static void Flush()
        {
            if ((!Enabled && !CampTravel.Plugin.Enabled) || Pending.Count==0 || !APClient.Connected || !SaveSync.IsGameSaveActive ||
                !APSaveProfileService.HasActiveProfile || Time.realtimeSinceStartup < nextRetry) return;
            nextRetry=Time.realtimeSinceStartup+5f;
            var session=APClient.Session;
            if (session==null || session.Locations==null) return;
            foreach (long id in Pending.ToArray())
            {
                if (id>=183 ? !CampTravel.Plugin.Enabled : !Enabled) continue;
                if (session.Locations.AllLocationsChecked.Contains(id))
                {
                    SaveSync.MarkCheckedLocation(id);
                    Pending.Remove(id);
                    SaveSync.Save();
                    MLLog.Msg("[AP] Confirmed " + id);
                }
                else if (!APClient.SendLocation(id)) break;
            }
        }
    }
}
