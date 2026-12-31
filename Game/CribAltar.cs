using ArchDandara.Archipelago;
using ArchDandara.Patches;
using UnityEngine;

namespace ArchDandara.Game
{
    internal static class CribAltar
    {
        private const long Id = 40;
        private const string Scene = "A3_CribOfIntention";
        private static bool? lastChecked;
        private static float nextPoll;

        internal static bool Matches(PowerupInteractable target)
        {
            return GameAccess.CurrentScene == Scene && !(target is WeaponAltar) &&
                LocationName.TryGetPowerupInteractableStoryEvent(target) == StoryEvent.PU_Stone_Intention;
        }

        // An old local mark can outlive a failed connection. Only override it for
        // this one location when the live slot explicitly reports it missing.
        private static bool? ServerChecked()
        {
            var session = APClient.Session;
            if (!APClient.Connected || session == null || session.Locations == null)
                return null;
            var locations = session.Locations;
            var checkedIds = locations.AllLocationsChecked;
            var missingIds = locations.AllMissingLocations;
            if (checkedIds != null && checkedIds.Contains(Id)) return true;
            if (missingIds != null && missingIds.Contains(Id)) return false;
            return null;
        }

        internal static bool Used()
        {
            return ServerChecked() ?? SaveSync.HasCheckedLocation(Id);
        }

        internal static void Interact()
        {
            if (GameAccess.CurrentScene != Scene || !GameAccess.IsReadyForApItemGrants ||
                GrantContext.IsArchipelagoGrant || ServerChecked() != false) return;
            bool sent = SaveSync.HasCheckedLocation(Id)
                ? APClient.SendLocation(Id)
                : APLocationSender.TrySend(Id, "Crib of Intention (4 Altar)");
            lastChecked = null;
            MLLog.Msg("[CribAltar] location=40 sent=" + sent);
        }

        internal static void Update()
        {
            if (!APClient.Connected || !SaveSync.IsGameSaveActive ||
                GameAccess.CurrentScene != Scene || !GameAccess.IsReadyForApItemGrants)
            {
                lastChecked = null;
                return;
            }
            // A saved cutscene may have removed the interaction object entirely.
            if (Input.GetKeyDown(KeyCode.F6)) Interact();
            if (lastChecked.HasValue && Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + 1f;
            bool? state = ServerChecked();
            if (!state.HasValue) { lastChecked = null; return; }
            bool used = state.Value;
            if (lastChecked == used) return;
            lastChecked = used;
            MLLog.Msg("[CribAltar] location=40 used=" + used);
            foreach (PowerupInteractable target in Resources.FindObjectsOfTypeAll(typeof(PowerupInteractable)))
            {
                if (target == null || target.gameObject.scene.name != Scene || !Matches(target)) continue;
                if (!used)
                {
                    target.gameObject.SetActive(true);
                    target.enabled = true;
                }
                Animator animator = target.GetComponent<Animator>();
                if (animator != null) animator.SetBool("On", !used);
            }
        }
    }
}
