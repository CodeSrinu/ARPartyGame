using System;

namespace ARParty.Core.UI
{
    /// <summary>
    /// Builds and parses the room invitation text/link shared from the lobby.
    /// The link is a real Android custom-scheme deep link (registered in the app manifest)
    /// that reopens the app on the Join flow with the code pre-filled; no web service is involved.
    /// </summary>
    public static class ShareInvite
    {
        public const string Scheme = "arpartygame";
        public const string JoinHost = "join";

        /// <summary>Deep link for a room code, e.g. arpartygame://join?code=ABCDE.</summary>
        public static string BuildJoinLink(string roomCode)
        {
            string code = NormalizeRoomCode(roomCode);
            return string.IsNullOrEmpty(code) ? string.Empty : $"{Scheme}://{JoinHost}?code={code}";
        }

        /// <summary>
        /// Human-readable invitation. Room-code only on purpose: the custom-scheme deep link is not
        /// registered in the Android manifest yet, so sending one would be a dead link.
        /// </summary>
        public static string BuildShareMessage(string roomCode)
        {
            string code = NormalizeRoomCode(roomCode);
            if (string.IsNullOrEmpty(code)) return "Join my AR Party room!";
            return $"Join my AR Party room!\nOpen AR Party and tap Join Room.\nRoom code: {code}";
        }

        /// <summary>Extracts the room code from a deep link. Returns false for malformed links.</summary>
        public static bool TryParseRoomCode(string url, out string roomCode)
        {
            roomCode = string.Empty;
            if (string.IsNullOrWhiteSpace(url)) return false;

            Uri uri;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri)) return false;
            if (!string.Equals(uri.Scheme, Scheme, StringComparison.OrdinalIgnoreCase)) return false;
            if (!string.Equals(uri.Host, JoinHost, StringComparison.OrdinalIgnoreCase)) return false;

            string query = uri.Query ?? string.Empty;
            if (query.StartsWith("?")) query = query.Substring(1);

            string[] pairs = query.Split('&');
            for (int i = 0; i < pairs.Length; i++)
            {
                string pair = pairs[i];
                int equals = pair.IndexOf('=');
                if (equals <= 0) continue;
                string key = pair.Substring(0, equals);
                if (!string.Equals(key, "code", StringComparison.OrdinalIgnoreCase)) continue;

                string value = Uri.UnescapeDataString(pair.Substring(equals + 1));
                string code = NormalizeRoomCode(value);
                if (code.Length == 0) return false;
                roomCode = code;
                return true;
            }

            return false;
        }

        public static string NormalizeRoomCode(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            return raw.Trim().ToUpperInvariant();
        }
    }
}
