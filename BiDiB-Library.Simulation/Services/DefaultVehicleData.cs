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
            [3] =
            [
                new VehicleCvData { Number = 1, Value = 3 },
                new VehicleCvData { Number = 8, Value = 145 },
                new VehicleCvData { Number = 17, Value = 0 },
                new VehicleCvData { Number = 18, Value = 0 },
                new VehicleCvData { Number = 29, Value = 1 },
                new VehicleCvData { Number = 250, Value = 166 }
            ],
            [4] =
            [
                new VehicleCvData { Number = 8, Value = 97 },
                new VehicleCvData { Number = 7, Value = 115 },
                new VehicleCvData { Number = 261, Value = 218 }
            ],
            [5] = [new VehicleCvData { Number = 8, Value = 151 }],
            [6] =
            [
                new VehicleCvData { Number = 8, Value = 151 },
                new VehicleCvData { Number = 7, Value = 255 },
                new VehicleCvData { Number = 261, Value = 71 },
                new VehicleCvData { Number = 262, Value = 0 },
                new VehicleCvData { Number = 263, Value = 0 },
                new VehicleCvData { Number = 264, Value = 2 }
            ],
            [128] =
            [
                new VehicleCvData { Number = 8, Value = 151 },
                new VehicleCvData { Number = 7, Value = 255 },
                new VehicleCvData { Number = 261, Value = 179 },
                new VehicleCvData { Number = 262, Value = 0 },
                new VehicleCvData { Number = 263, Value = 0 },
                new VehicleCvData { Number = 264, Value = 2 }
            ],
            [75] =
            [
                new VehicleCvData { Number = 8, Value = 151 },
                new VehicleCvData { Number = 7, Value = 255 },
                new VehicleCvData { Number = 261, Value = 104 },
                new VehicleCvData { Number = 262, Value = 0 },
                new VehicleCvData { Number = 263, Value = 0 },
                new VehicleCvData { Number = 264, Value = 2 },
                new VehicleCvData { Number = 285, Value = 1 },
                new VehicleCvData { Number = 286, Value = 2 },
                new VehicleCvData { Number = 287, Value = 14 },
                new VehicleCvData { Number = 288, Value = 4 }
            ],
            // Zimo MN180N18 5.21
            [27] =
            [
                new VehicleCvData { Number = 1, Value = 3 },
                new VehicleCvData { Number = 8, Value = 145 },
                new VehicleCvData { Number = 250, Value = 127 },
                new VehicleCvData { Number = 7, Value = 5 },
                new VehicleCvData { Number = 65, Value = 21 }
            ],
            // D&H PD18A
            [30] =
            [
                new VehicleCvData { Number = 8, Value = 97 },
                new VehicleCvData { Number = 7, Value = 12 },
                new VehicleCvData { Number = 261, Value = 134 },
                new VehicleCvData { Number = 262, Value = 3 },
                new VehicleCvData { Number = 264, Value = 12 },
                new VehicleCvData { Number = 265, Value = 50 }
            ],
            // RTB D16
            [85] =
            [
                new VehicleCvData { Number = 8, Value = 13 },
                new VehicleCvData { Number = 107, Value = 1 },
                new VehicleCvData { Number = 108, Value = 9 },
                new VehicleCvData { Number = 97, Value = 96 },
                new VehicleCvData { Number = 98, Value = 209 }
            ],
            // OpenCar V5
            [90] =
            [
                new VehicleCvData { Number = 8, Value = 13 },
                new VehicleCvData { Number = 107, Value = 1 },
                new VehicleCvData { Number = 108, Value = 1 },
                new VehicleCvData { Number = 111, Value = 50 },
                new VehicleCvData { Number = 7, Value = 5 },
                new VehicleCvData { Number = 109, Value = 27 },
                new VehicleCvData { Number = 110, Value = 1 }
            ]
        };
    }
}
