# BiDiB-Library.Simulation

Extension of [`org.bidib.net.core`](../Core/README.md) (`org.bidib.Net.Core`) that simulates a BiDiB interface with a complete node tree, without hardware. The simulation appears to the core as a normal connection, so applications can be developed and tested with the same `IBiDiBInterface` code that is used against real hardware.

Package `org.bidib.net.simulation`, assembly `org.bidib.Net.Simulation`, .NET 10.

## Build and test

Open `BiDiB-Library.Simulation.sln` or run from this folder:

```
dotnet build --configuration Debug
dotnet test
```

Debug builds reference the core project (`..\Core`), Release builds reference the `org.bidib.Net.Core` NuGet package.

## Getting started

### 1. Register

Register the core first, then the extension.

MS DI:

```csharp
services.AddLogging();
services.AddBiDiBCore();
services.AddBiDiBSimulation();  // file loader, node factory, simulator, connection controller factory
```

MEF: add the assemblies to the catalog as described in the core readme (`DirectoryCatalog(".", "org.bidib.*.dll")` finds `org.bidib.Net.Simulation.dll` too) and provide an `ILoggerFactory`.

### 2. Configure and connect

Implement the core interface `ISimulationConfig` (`IConnectionConfig` + `SimulationFilePath`). The simulator is selected with `InterfaceConnectionType.SerialSimulation`.

```csharp
public class SimConfig : ISimulationConfig
{
    public string Id { get; set; } = "sim";
    public string Name { get; set; } = "Simulation";
    public string ApplicationName { get; set; } = "MyBiDiBApp";
    public InterfaceConnectionType ConnectionType { get; set; } = InterfaceConnectionType.SerialSimulation;
    public ConnectionStrategyType ConnectionStrategyType { get; set; } = ConnectionStrategyType.Default;
    public string SimulationFilePath { get; set; } = @"C:\Sim\layout.xml";
}

var bidib = provider.GetRequiredService<IBiDiBInterface>();
bidib.Initialize();
bidib.NodeAdded += (_, e) => Console.WriteLine($"Node {e.Node.FullAddress} {e.Node.HexUniqueId}");
await bidib.ConnectAsync(new SimConfig());
```

From here on everything works as in the core readme: register an `IMessageReceiver`, send messages, read `bidib.Nodes`. Opening the connection starts the simulator, which is immediately `FullyConnected`.

### 3. Simulation file

`SimulationFilePath` points to a file describing the node tree:

| File | Format |
|---|---|
| `*.xml` with the simulation 3.0 namespace | `SimulationDefinition3` (`bidibSimulation` / `bidibNode`), loaded directly |
| `*.xml` legacy | Validated against `data\Schema\simulation.xsd` (relative to the application directory), then mapped to v3 |
| `*.json` | `SimulationDefinition3` as JSON |

If `SimulationFilePath` is empty, `%USERPROFILE%\.bidib\data\simulation\simulation.xml` is used. If the file is missing, invalid or has another extension, a built-in sample (`SimulationDefinition.Sample`: one master with three nodes, one behind a hub) is simulated and a warning is logged.

A definition contains the master and nested sub nodes with address, unique id, protocol and software version, features, CVs and ports (`InputPort`, `LightPort`, `SwitchPort`, `ServoPort`, `MotorPort`, `SoundPort`, `BacklightPort`, DMX channels). See `Models\Definition` and the `TestData` folder of the test project for examples.

To create a definition from real hardware, connect to it and call `ISimulationExportService.Export(nodes, filePath)`. It writes the connected nodes as a JSON simulation file.

### 4. Vehicle tracks (optional)

Next to the simulation file the loader looks for `<name>_vehicle_tracks.json` (e.g. `layout_vehicle_tracks.json` for `layout.xml`). If present, simulated vehicles run in a loop over feedback ports:

```json
{
  "Vehicles": [
    {
      "Address": 3,
      "MinDwellSeconds": 3,
      "MaxDwellSeconds": 10,
      "Track": [
        { "NodeAddress": "1",   "PortNumber": 0 },
        { "NodeAddress": "1.2", "PortNumber": 4 }
      ]
    }
  ]
}
```

`Address` is the vehicle's DCC address, `NodeAddress` the dot-separated node address and `PortNumber` the feedback port. The dwell time per port lies between the min and max seconds.

## Most important types

| Type | Role |
|---|---|
| `DependencyExtensions.AddBiDiBSimulation()` | DI registration |
| `ISimulationConfig` (core) | Connection settings, with `SimulationFilePath` |
| `ConnectionControllerFactory` / `SimulationController` | Plug the simulator in as `InterfaceConnectionType.SerialSimulation` (used by the core, not called directly) |
| `IBiDiBInterfaceSimulator` / `BiDiBInterfaceSimulator` | The simulated interface: takes message bytes, answers like hardware; `Load`, `LoadVehicleTracks`, `Start`, `Stop` |
| `ISimulationFileLoader` | Loads simulation (xml/json) and vehicle track files |
| `ISimulationNodeFactory` | Creates a `SimulationNode` per definition node |
| `SimulationNode` and subclasses (`OneHub`, `GbmBoostMaster`, `GbmBoostNode`, `ReadyBoostNode`, `S88TLENode`, `StepControl`, `RfBasisNode`, `BootLoaderNode`) | Behaviour of the simulated devices |
| `SimulationDefinition3`, `BidibSimulationNode`, `Models\Definition\*` | Simulation file model |
| `VehicleTrackConfig`, `VehicleDefinition`, `TrackSegment` | Vehicle track file model |
| `ISimulationExportService` | Export connected nodes to a simulation file |

## Notes

- `ConnectionStrategyType.ConnectOnly` only starts the simulator, without the core's node discovery.
- `InterfaceConnectionType.NetworkSimulation` is declared in the core enum, but this package registers only the `SerialSimulation` factory.
