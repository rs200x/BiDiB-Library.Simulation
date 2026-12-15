using org.bidib.Net.Simulation.Models.VehicleData;

namespace org.bidib.Net.Simulation.Services;

public interface ISignalQualitySimulator
{
    void ConfigurePortStartQuality(string nodeAddress, int portNumber, int? signalQuality);

    void LoadVehicleData(VehicleDataConfig config);

    int ResolveInitialQuality(string nodeAddress, int portNumber, ushort vehicleAddress);

    int GetSignalQuality(string nodeAddress, int portNumber, ushort vehicleAddress);

    int GetSignalQuality(string nodeAddress, int portNumber, ushort vehicleAddress, bool advanceDegradation);

    byte GetWireSignalQuality(string nodeAddress, int portNumber, ushort vehicleAddress);

    byte GetWireSignalQuality(string nodeAddress, int portNumber, ushort vehicleAddress, bool advanceDegradation);

    void DegradePort(string nodeAddress, int portNumber, int amount);

    void DegradeVehicle(ushort vehicleAddress, int amount);

    void CleanPort(string nodeAddress, int portNumber);

    void CleanVehicle(ushort vehicleAddress);
}

/// <summary>
/// Allows external callers (e.g., Monitor UI in simulation mode) to trigger simulated
/// cleaning of a port or vehicle without coupling to persisted history deletion.
/// </summary>
public interface ISimulationSignalQualityControl
{
    void Attach(ISignalQualitySimulator simulator);

    void Detach(ISignalQualitySimulator simulator);

    bool CleanPort(string nodeAddress, int portNumber);

    bool CleanVehicle(ushort vehicleAddress);
}
