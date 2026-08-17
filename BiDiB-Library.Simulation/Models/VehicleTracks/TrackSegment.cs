namespace org.bidib.Net.Simulation.Models.VehicleTracks;

public class TrackSegment
{
    /// <summary>Node address as dot-separated string, e.g. "1" or "1.2".</summary>
    public string NodeAddress { get; set; }

    /// <summary>Feedback port number on the node.</summary>
    public int PortNumber { get; set; }
}
