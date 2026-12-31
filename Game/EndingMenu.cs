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
        private static void Prefix() { SessionHooks.Credits(); EndingRecovery.Credits(); }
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

        internal static bool HasFlag(StoryEvent ending)
        {
            var story = GameAccess.StoryManager;
            return story != null && story.GetEvent(ending);
        }

        internal static void Report(StoryEvent ending, string source)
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
        private static bool armed, failed, preview;
        private static int pressed;
        private static object reportedSession;
        private static bool released, collected;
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
            if (preview) Close();
            if (Active || !APClient.SendGoalAchieved("StoryEvent:" + ending)) return;
            reportedSession = APClient.Session;
            released = collected = false;
            Open();
        }

        internal static bool Reopen()
        {
            if (reportedSession == null || !object.ReferenceEquals(reportedSession, APClient.Session))
                return false;
            if (!Active) Open();
            return true;
        }

        private static void Open()
        {
            session = APClient.Session;
            var room = APClient.Session == null ? null : APClient.Session.RoomState;
            if (room != null)
                MLLog.Msg("[Ending] Release=" + room.ReleasePermissions + " Collect=" + room.CollectPermissions);
            var first = !released && Manual(Step.Release) ? Step.Release :
                !collected && Manual(Step.Collect) ? Step.Collect : Step.None;
            if (first == Step.None) { session = null; return; }
            Begin(first);
        }

        internal static void Preview()
        {
            if (Active) return;
            preview = true;
            Begin(Step.Release);
        }

        private static void Begin(Step first)
        {
            priorVisible = Cursor.visible;
            priorLock = Cursor.lockState;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            step = first;
            ResetInput();
        }

        private static void ResetInput()
        {
            failed = false;
            armed = false;
            pressed = 0;
            readyAt = Time.unscaledTime + 0.45f;
            SessionHooks.Reset(preview, step.ToString());
        }

        private static void Choose(bool accept)
        {
            if (!Active) return;
            SessionHooks.Answer(preview, step.ToString(), accept);
            if (preview)
            {
                if (step == Step.Release) { step = Step.Collect; ResetInput(); }
                else Close();
                return;
            }
            if (accept && !Manual(step)) return;
            if (accept)
            {
                string command = step == Step.Release ? "!release" : "!collect";
                bool sent = APClient.SendChat(command);
                MLLog.Msg("[Ending] confirmed " + command + " sent=" + sent);
                if (sent)
                {
                    if (step == Step.Release) released = true;
                    else collected = true;
                }
                else { ResetInput(); failed = true; return; }
            }
            if (step == Step.Release && !collected && Manual(Step.Collect))
            {
                step = Step.Collect;
                ResetInput();
                return;
            }
            Close();
        }

        private static void Close()
        {
            preview = false;
            step = Step.None;
            session = null;
            Cursor.lockState = priorLock;
            Cursor.visible = priorVisible;
        }

        internal static void Update()
        {
            if (!Active) return;
            if (preview) SessionHooks.Sample();
            if (!Application.isFocused) { armed = false; pressed = 0; return; }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            // Wait for neutral input on every new screen. Never use gameplay Submit.
            if (!armed)
            {
                armed = Time.unscaledTime >= readyAt && !Input.GetMouseButton(0) &&
                    !Input.GetKey(KeyCode.Y) && !Input.GetKey(KeyCode.N) &&
                    !Input.GetKey(KeyCode.Return) && !Input.GetKey(KeyCode.Escape);
                return;
            }

            int click = 0;
            if (Input.GetMouseButtonDown(0)) pressed = Hit();
            if (Input.GetMouseButtonUp(0))
            {
                if (pressed != 0 && pressed == Hit()) click = pressed;
                pressed = 0;
            }
            if (click == -1 || Input.GetKeyDown(KeyCode.N))
                Choose(false);
            else if (click == 1 || Input.GetKeyDown(KeyCode.Y))
                Choose(true);
        }

        private static Rect ButtonRect(bool positive)
        {
            return new Rect(positive ? -264 : 14, 40, 250, 54);
        }

        internal static int Hit()
        {
            float scale = Mathf.Min(Screen.width / 720f, Screen.height / 400f);
            if (scale <= 0f) return 0;
            var mouse = Input.mousePosition;
            var point = new Vector2((mouse.x - Screen.width / 2f) / scale,
                (Screen.height / 2f - mouse.y) / scale);
            return ButtonRect(true).Contains(point) ? 1 : ButtonRect(false).Contains(point) ? -1 : 0;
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
                GUI.Label(new Rect(-300,-107,600,26), preview ? "LOCAL TEST   /   NO COMMANDS SENT" : "ARCHIPELAGO   /   GOAL COMPLETE", label);
                label.fontSize = 27;
                GUI.Label(new Rect(-300,-76,600,44), "Send " + (release ? "!release?" : "!collect?"), label);
                label.fontSize = 17;
                bool allowed = preview || Manual(step);
                GUI.Label(new Rect(-300,-26,600,42), !allowed ?
                    "Connection or permission changed. Choose No to skip." :
                    failed ? "Could not send. Choose Yes to retry or No to skip." : release ?
                    "Send other players their remaining items from your world." :
                    "Receive your remaining items from other players’ worlds.", label);
                GUI.enabled = armed && allowed;
                GUIStyle button = new GUIStyle(GUI.skin.button);
                button.fontSize = 19;
                GUI.Label(ButtonRect(true), "Yes  (Y)", button);
                GUI.enabled = armed;
                GUI.Label(ButtonRect(false), "No  (N)", button);
            }
            finally { GUI.matrix = matrix; GUI.depth = depth; GUI.enabled = enabled; }
        }
    }

    internal static partial class SessionHooks
    {
        internal static bool AltarRequested()
        {
            bool requested = false;
            OnAltar(ref requested);
            return requested;
        }
        static partial void OnAltar(ref bool requested);
        internal static void Update() { OnUpdate(); }
        static partial void OnUpdate();
        internal static void Draw() { OnDraw(); }
        static partial void OnDraw();
        internal static void Credits() { OnCredits(); }
        static partial void OnCredits();
        internal static void Sample() { OnSample(); }
        static partial void OnSample();
        internal static void Reset(bool preview, string step) { OnReset(preview, step); }
        static partial void OnReset(bool preview, string step);
        internal static void Answer(bool preview, string step, bool accept) { OnAnswer(preview, step, accept); }
        static partial void OnAnswer(bool preview, string step, bool accept);
    }
}
