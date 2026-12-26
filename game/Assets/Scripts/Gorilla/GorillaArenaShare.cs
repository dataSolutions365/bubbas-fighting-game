using UnityEngine;

namespace Bubba.Gorilla
{
    /// The SHARE button in the top right of the home screen: on a phone it opens the share
    /// sheet (Messages, mail and so on) with the game's address; on a computer it copies the
    /// address so it can be pasted. Each copy of the game shares the address it is playing on
    /// (see Plugins/WebGL/BubbaShare.jslib), so nothing else needs to know any address.
    public partial class GorillaArena
    {
        private const string ShareTitle = "Champions of the Realm";
        private const string ShareText = "Come fight me in Champions of the Realm!";
        private const float ShareNoteSeconds = 3f;

        private string shareNote;
        private float shareNoteUntil;

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern int BubbaShare_Share(string title, string text);

        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern string BubbaShare_Url();
#else
        // Not a browser (the editor): copy a placeholder so the button can still be tried.
        private static int BubbaShare_Share(string title, string text)
        {
            GUIUtility.systemCopyBuffer = BubbaShare_Url();
            return 2;
        }

        private static string BubbaShare_Url() => "(the game's web address)";
#endif

        /// What the player sees after tapping SHARE. 1 = share sheet opened, 2 = copied, 0 = neither.
        private static string ShareResultNote(int result, string url) =>
            result == 1 ? "" : result == 2 ? "Link copied! Paste it to a friend." : "Send a friend this address: " + url;

        private void Share()
        {
            int result = BubbaShare_Share(ShareTitle, ShareText);
            shareNote = ShareResultNote(result, result == 0 ? BubbaShare_Url() : "");
            shareNoteUntil = GorillaClock.time + (result == 0 ? ShareNoteSeconds * 3f : ShareNoteSeconds);
        }

        /// The SHARE button, top right over the sky, and the note under it after a tap.
        private void ShareButton(float s)
        {
            float w = Screen.width;
            bool phone = PhoneMenus;
            float u = phone ? PhoneUnit(s) : s;
            float bw = (phone ? 150 : 190) * u, bh = (phone ? 54 : 58) * u, margin = (phone ? 8 : 18) * u;
            var r = new Rect(w - bw - margin, margin, bw, bh);
            Fill(new Rect(r.x - 4 * u, r.y - 4 * u, r.width + 8 * u, r.height + 8 * u), new Color(0f, 0f, 0f, 0.45f));
            if (BigButton(r, "SHARE", phone ? "Send the link" : "Send a friend the link", new Color(0.12f, 0.1f, 0.07f, 0.92f), Gold, Gold, 26, phone ? 14 : 13, 2.5f, u))
                Share();

            if (string.IsNullOrEmpty(shareNote) || GorillaClock.time > shareNoteUntil) return;
            float nw = Mathf.Min(w * 0.6f, 520 * u);
            var style = new GUIStyle(GUI.skin.label) { fontSize = (int)(18 * u), fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight, wordWrap = true };
            Outlined(new Rect(r.xMax - nw, r.yMax + 8 * u, nw, 60 * u), shareNote, style, Color.white, 1.5f * u);
        }
    }
}
