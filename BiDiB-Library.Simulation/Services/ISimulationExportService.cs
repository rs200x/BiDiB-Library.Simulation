using System.Collections.Generic;
using org.bidib.Net.Core.Models;

namespace org.bidib.Net.Simulation.Services;

public interface ISimulationExportService
{
    void Export(ICollection<BiDiBNode> nodes, string filePath);
}