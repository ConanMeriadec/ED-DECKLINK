using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace EliteJournalReader.Events
{
    //When written: deploying a vessel other than an SRV from the ship (e.g. the Nomad, VesselType "lander01")
    //Parameters:
    //VesselType, Loadout, ID, PlayerControlled
    public class LaunchVesselEvent : JournalEvent<LaunchVesselEvent.LaunchVesselEventArgs>
    {
        public LaunchVesselEvent() : base("LaunchVessel") { }

        public class LaunchVesselEventArgs : JournalEventArgs
        {
            public string VesselType { get; set; }
            public string Loadout { get; set; }
            public long ID { get; set; }
            public bool PlayerControlled { get; set; }
        }
    }
}
