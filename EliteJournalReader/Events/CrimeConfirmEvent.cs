using System;

namespace EliteJournalReader.Events
{
    //When written: when the authorities confirm a crime (Law & Disorder, 4.5)
    //Example: { "timestamp":"2026-12-11T16:31:24Z", "event":"CrimeConfirm", "Jurisdictions":[ { "Type":"Faction", "Name":"Empire Corsairs", "FactionID":144115546940412626, "ConfirmedBounty":105000, "ConfirmedFine":0 } ] }
    //The jurisdictions are read from OriginalEvent.
    public class CrimeConfirmEvent : JournalEvent<CrimeConfirmEvent.CrimeConfirmEventArgs>
    {
        public CrimeConfirmEvent() : base("CrimeConfirm") { }

        public class CrimeConfirmEventArgs : JournalEventArgs
        {
        }
    }
}
