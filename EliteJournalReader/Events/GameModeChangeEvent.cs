using System;

namespace EliteJournalReader.Events
{
    //When written: when switching between the main game and an Operation (and at startup)
    //Parameters:
    //  GameMode: "MainGame" or "Operation"
    //Example: { "timestamp":"2026-12-11T13:35:26Z", "event":"GameModeChange", "GameMode":"Operation" }
    public class GameModeChangeEvent : JournalEvent<GameModeChangeEvent.GameModeChangeEventArgs>
    {
        public GameModeChangeEvent() : base("GameModeChange") { }

        public class GameModeChangeEventArgs : JournalEventArgs
        {
            public string GameMode { get; set; }
        }
    }
}
