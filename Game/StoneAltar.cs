using ArchDandara.Archipelago;
using ArchDandara.Patches;
using UnityEngine;

namespace ArchDandara.Game
{
    internal sealed class StoneAltar
    {
        internal static readonly StoneAltar Crib = new StoneAltar(40, "A3_CribOfIntention",
            StoryEvent.PU_Stone_Intention, "Crib of Intention (4 Altar)");
        internal static readonly StoneAltar Dreams = new StoneAltar(53, "A4_DreamStone",
            StoryEvent.PU_Stone_Dreams, "Dream Lands (5 Altar)");

        private readonly long Id;
        private readonly string Scene;
        private readonly StoryEvent reward;
        private readonly string location;

        private StoneAltar(long id, string scene, StoryEvent reward, string location)
        {
            Id = id;
            Scene = scene;
            this.reward = reward;
            this.location = location;
        }

        private bool InScene(string scene)
        {
            return string.Equals(scene, Scene, System.StringComparison.OrdinalIgnoreCase);
        }

        internal static StoneAltar ForTarget(PowerupInteractable target)
        {
            if (Crib.Matches(target)) return Crib;
            return Dreams.Matches(target) ? Dreams : null;
        }

        private bool? lastChecked;
        private float nextPoll;

        internal bool Matches(PowerupInteractable target)
        {
            return InScene(GameAccess.CurrentScene) && !(target is WeaponAltar) &&
                LocationName.TryGetPowerupInteractableStoryEvent(target) == reward;
        }

        // An old local mark can outlive a failed connection. Only override it for
        // this location when the live slot explicitly reports it missing.
        private bool? ServerChecked()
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

        internal bool Used()
        {
            return ServerChecked() ?? SaveSync.HasCheckedLocation(Id);
        }

        internal void Interact()
        {
            if (!InScene(GameAccess.CurrentScene) || !GameAccess.IsReadyForApItemGrants ||
                GrantContext.IsArchipelagoGrant || ServerChecked() != false) return;
            bool sent = SaveSync.HasCheckedLocation(Id)
                ? APClient.SendLocation(Id)
                : APLocationSender.TrySend(Id, location);
            lastChecked = null;
            MLLog.Msg("[StoneAltar] location=" + Id + " sent=" + sent);
        }

        internal void Update()
        {
            if (!APClient.Connected || !SaveSync.IsGameSaveActive ||
                !InScene(GameAccess.CurrentScene) || !GameAccess.IsReadyForApItemGrants)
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
            MLLog.Msg("[StoneAltar] location=" + Id + " used=" + used);
            foreach (PowerupInteractable target in Resources.FindObjectsOfTypeAll(typeof(PowerupInteractable)))
            {
                if (target == null || !InScene(target.gameObject.scene.name) || !Matches(target)) continue;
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
