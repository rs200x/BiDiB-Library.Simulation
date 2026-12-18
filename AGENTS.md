# BiDiB-Library.Simulation

## Build & Test

- Final gate (CI parity, zero new warnings in modified files):
  `dotnet build BiDiB-Library.Simulation.sln -c Release --no-incremental`
  `dotnet test BiDiB-Library.Simulation.sln -c Release --no-build --filter "TestCategory=UnitTest|TestCategory=IntegrationTest"`
- Local SonarCloud parity is configured via `Directory.Build.props`, `SonarLint.xml`, and `.editorconfig`.
- Consumed by `BiDiBMonitor` via sibling `<ProjectReference>` in `Debug` and NuGet (`org.bidib.Net.Simulation`) in `Release`.
