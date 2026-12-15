using System.Collections.Generic;
using org.bidib.Net.Simulation.Models.VehicleData;

namespace org.bidib.Net.Simulation.Services;

/// <summary>
/// Canonical default decoder CV seeds formerly hardcoded in GbmBoostMaster.
/// Used as fallback when no vehicle data file overrides the CVs for a vehicle address.
/// </summary>
public static class DefaultVehicleData
{
    public static Dictionary<int, List<VehicleCvData>> CreateDefaultCvSeeds()
    {
        return new Dictionary<int, List<VehicleCvData>>
        {
            [3] = CreateCvList((1, 3), (8, 145), (17, 0), (18, 0), (29, 1), (250, 166)),
            [4] = CreateCvList((8, 97), (7, 115), (261, 218)),
            [5] = CreateCvList((8, 151)),
            [6] = CreateCvList((8, 151), (7, 255), (261, 71), (262, 0), (263, 0), (264, 2)),
            [128] = CreateCvList((8, 151), (7, 255), (261, 179), (262, 0), (263, 0), (264, 2)),
            [75] = CreateCvList((8, 151), (7, 255), (261, 104), (262, 0), (263, 0), (264, 2), (285, 1), (286, 2), (287, 14), (288, 4)),
            // Zimo MN180N18 5.21
            [27] = CreateCvList((1, 3), (8, 145), (250, 127), (7, 5), (65, 21)),
            // D&H PD18A
            [30] = CreateCvList((8, 97), (7, 12), (261, 134), (262, 3), (264, 12), (265, 50)),
            // RTB D16
            [85] = CreateCvList((8, 13), (107, 1), (108, 9), (97, 96), (98, 209)),
            // OpenCar V5
            [90] = CreateCvList((8, 13), (107, 1), (108, 1), (111, 50), (7, 5), (109, 27), (110, 1))
        };
    }

    private static List<VehicleCvData> CreateCvList(params (int Number, byte Value)[] entries)
    {
        var list = new List<VehicleCvData>(entries.Length);
        foreach (var (number, value) in entries)
        {
            list.Add(new VehicleCvData { Number = number, Value = value });
        }

        return list;
    }
}
