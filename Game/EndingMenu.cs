using ArchDandara.Archipelago;
using Archipelago.MultiClient.Net.Enums;
using HarmonyLib;
using UnityEngine;

namespace ArchDandara.Game
{
    // Do not stop Unity time or the AP client. Only the credits scroll waits.
    [HarmonyPatch(typeof(CreditsRoll), "Update")]
    internal static class EndingCreditsPatch
    {
        private static bool Prefix() { return !EndingMenu.Active; }
    }

    [HarmonyPatch(typeof(CreditsRoll), "Start")]
    internal static class CreditsStartPatch
    {
        private static void Prefix() { EndingRecovery.Credits(); }
    }

    internal static class EndingRecovery
    {
        private static object fightSession;
        private static bool secondPhase;
        private static float expires;

        internal static void ObserveBoss(StoryEvent kill)
        {
            if (GameAccess.CurrentScene != "AF_Boss" || !APClient.Connected) return;
            if (kill == StoryEvent.Boss_Kill_6)
            {
                fightSession = APClient.Session;
                secondPhase = false;
            }
            else if (kill == StoryEvent.None && fightSession != null &&
                     object.ReferenceEquals(fightSession, APClient.Session))
            {
                secondPhase = true;
                expires = Time.unscaledTime + 300f;
            }
        }

        internal static void Credits()
        {
            // Only a credits transition following the Eldar sequence can substitute
            // for a missing Ended event. Never count the title-screen credits.
            bool eligible = secondPhase && Time.unscaledTime <= expires &&
                fightSession != null && object.ReferenceEquals(fightSession, APClient.Session) &&
                SaveSync.IsGameSaveActive && GameAccess.CurrentScene == "AF_Boss";
            fightSession = null;
            secondPhase = false;
            if (eligible) Report(StoryEvent.Ended, "Eldar credits");
        }

        internal static void RepeatedEnding(StoryEvent ending)
        {
            if (ending == StoryEvent.Ended && GameAccess.CurrentScene != "AF_Boss") return;
            if (HasFlag(ending)) Report(ending, "repeat ending");
        }

        private static bool HasFlag(StoryEvent ending)
        {
            var story = GameAccess.StoryManager;
            return story != null && story.GetEvent(ending);
        }

        internal static void FromSave()
        {
            if (!APClient.Connected || !APSaveProfileService.HasActiveProfile ||
                !GameAccess.IsReadyForApItemGrants)
            {
                MLLog.Warning("[Ending] Connect and load your AP save before pressing F7.");
                return;
            }
            StoryEvent ending = APSlotSettings.IsFinalBossGoal ? StoryEvent.Ended : StoryEvent.DLCF_FearEnded;
            if (!HasFlag(ending))
            {
                MLLog.Warning("[Ending] Save does not contain " + ending + ". No goal sent.");
                return;
            }
            Report(ending, "F7 saved ending");
        }

        private static void Report(StoryEvent ending, string source)
        {
            if (!APClient.Connected || GrantContext.IsArchipelagoGrant ||
                !APSlotSettings.IsGoalStoryEvent(ending)) return;
            MLLog.Msg("[Ending] " + source + " | " + ending);
            StoryLocationMap.TrySendStoryLocation(ending, GameAccess.CurrentScene);
            EndingMenu.Complete(ending);
        }
    }

    internal static class EndingMenu
    {
        private enum Step { None, Release, Collect }
        private static Step step;
        private static object session;
        private static float readyAt;
        private static bool priorVisible;
        private static CursorLockMode priorLock;
        internal static bool Active { get { return step != Step.None; } }

        private static bool Manual(Step choice)
        {
            var client = APClient.Session;
            if (!APClient.Connected || client == null || !object.ReferenceEquals(client, session))
                return false;
            var room = client.RoomState;
            if (room == null) return false;
            var mode = choice == Step.Release ? room.ReleasePermissions : room.CollectPermissions;
            // Auto and AutoEnabled also include the Goal bit. Compare exact values.
            return mode == Permissions.Enabled || mode == Permissions.Goal;
        }

        internal static void Complete(StoryEvent ending)
        {
            if (Active || !APClient.SendGoalAchieved("StoryEvent:" + ending)) return;
            session = APClient.Session;
            var room = APClient.Session == null ? null : APClient.Session.RoomState;
            if (room != null)
                MLLog.Msg("[Ending] Release=" + room.ReleasePermissions + " Collect=" + room.CollectPermissions);
            var first = Manual(Step.Release) ? Step.Release :
                Manual(Step.Collect) ? Step.Collect : Step.None;
            if (first == Step.None) { session = null; return; }
            priorVisible = Cursor.visible;
            priorLock = Cursor.lockState;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            step = first;
            readyAt = Time.unscaledTime + 0.5f;
        }

        private static void Choose(bool accept)
        {
            if (!Active) return;
            if (accept && Manual(step))
            {
                string command = step == Step.Release ? "!release" : "!collect";
                MLLog.Msg("[Ending] " + command + " sent=" + APClient.SendChat(command));
            }
            if (step == Step.Release && Manual(Step.Collect))
            {
                step = Step.Collect;
                readyAt = Time.unscaledTime + 0.35f;
                return;
            }
            step = Step.None;
            session = null;
            Cursor.lockState = priorLock;
            Cursor.visible = priorVisible;
        }

        internal static void Update()
        {
            if (!Active) return;
            if (!Manual(step)) { Choose(false); return; }
            if (Time.unscaledTime < readyAt) return;
            if (Input.GetKeyDown(KeyCode.N) || Input.GetKeyDown(KeyCode.Escape) ||
                Input.GetKeyDown(KeyCode.JoystickButton1)) Choose(false);
            else if (Input.GetKeyDown(KeyCode.Y) || Input.GetKeyDown(KeyCode.JoystickButton0))
                Choose(true);
        }

        internal static void Draw()
        {
            if (!Active) return;
            bool release = step == Step.Release;
            float scale = Mathf.Min(Screen.width / 720f, Screen.height / 400f);
            if (scale <= 0f) return;
            Matrix4x4 matrix = GUI.matrix;
            int depth = GUI.depth;
            bool enabled = GUI.enabled;
            try
            {
                GUI.depth = -1000;
                GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width / 2f, Screen.height / 2f, 0),
                    Quaternion.identity, new Vector3(scale, scale, 1));
                GUI.DrawTexture(new Rect(-310,-122,620,244), Texture2D.blackTexture);
                GUIStyle label = new GUIStyle(GUI.skin.label);
                label.alignment = TextAnchor.MiddleCenter;
                label.normal.textColor = Color.white;
                label.fontSize = 16;
                GUI.Label(new Rect(-300,-107,600,26), "ARCHIPELAGO   /   GOAL COMPLETE", label);
                label.fontSize = 27;
                GUI.Label(new Rect(-300,-76,600,44), release ? "Send !release?" : "Send !collect?", label);
                label.fontSize = 17;
                GUI.Label(new Rect(-300,-26,600,42), release ?
                    "Send other players their remaining items from your world." :
                    "Receive your remaining items from other players’ worlds.", label);
                GUI.enabled = Time.unscaledTime >= readyAt;
                GUIStyle button = new GUIStyle(GUI.skin.button);
                button.fontSize = 19;
                if (GUI.Button(new Rect(-264,40,250,54), "Accept  (Y)", button)) Choose(true);
                else if (GUI.Button(new Rect(14,40,250,54), "Decline  (N)", button)) Choose(false);
            }
            finally { GUI.matrix = matrix; GUI.depth = depth; GUI.enabled = enabled; }
        }
    }
}
