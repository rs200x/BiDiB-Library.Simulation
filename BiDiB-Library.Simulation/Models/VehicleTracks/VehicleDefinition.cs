namespace org.bidib.Net.Simulation.Models.VehicleTracks;

public class VehicleDefinition
{
    /// <summary>DCC address of the vehicle.</summary>
    public ushort Address { get; set; }

    /// <summary>Ordered list of track segments the vehicle traverses in a loop.</summary>
    public TrackSegment[] Track { get; set; } = [];

    /// <summary>Minimum time the vehicle dwells on a port, in seconds.</summary>
    public int MinDwellSeconds { get; set; } = 3;

    /// <summary>Maximum time the vehicle dwells on a port, in seconds.</summary>
    public int MaxDwellSeconds { get; set; } = 10;
}
