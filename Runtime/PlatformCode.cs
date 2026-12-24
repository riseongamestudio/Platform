namespace RiseOn.Platform {
    public enum PlatformCode {
        /// <summary>The page opened, and the player is back in the game.</summary>
        Closed,
        /// <summary>Nothing opened: no connection, no browser, or a game that the store does not list yet.</summary>
        Unavailable,
        /// <summary>Only Android, iOS and the Editor can open it.</summary>
        Unsupported
    }
}