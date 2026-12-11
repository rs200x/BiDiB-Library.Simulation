using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Enumerations;
using org.bidib.Net.Core.Message;
using org.bidib.Net.Core.Models.Messages.Input;
using org.bidib.Net.Core.Utils;
using org.bidib.Net.Simulation.Models.VehicleData;
using org.bidib.Net.Simulation.Services;

namespace org.bidib.Net.Simulation.Models.Nodes;

public class GbmBoostMaster : GbmBoostNode
{
    private readonly Dictionary<int, List<VehicleCvData>> locoCvData;
    private readonly Dictionary<ushort, DriveState> driveStates = [];

    public GbmBoostMaster()
    {
        locoCvData = DefaultVehicleData.CreateDefaultCvSeeds();
    }

    public void ApplyVehicleData(VehicleDataConfig vehicleDataConfig)
    {
        if (vehicleDataConfig?.Vehicles == null)
        {
            return;
        }

        foreach (var vehicle in vehicleDataConfig.Vehicles)
        {
            if (vehicle == null || vehicle.Address == 0 || vehicle.ConfigurationVariables == null || vehicle.ConfigurationVariables.Length == 0)
            {
                continue;
            }

            if (!locoCvData.TryGetValue(vehicle.Address, out var cvList))
            {
                cvList = [];
                locoCvData[vehicle.Address] = cvList;
            }

            foreach (var cv in vehicle.ConfigurationVariables)
            {
                if (cv == null || cv.Number <= 0)
                {
                    continue;
                }

                var existing = cvList.FirstOrDefault(x => x.Number == cv.Number);
                if (existing != null)
                {
                    existing.Value = cv.Value;
                }
                else
                {
                    cvList.Add(new VehicleCvData { Number = cv.Number, Value = cv.Value });
                }
            }
        }
    }

    public IReadOnlyList<VehicleCvData> GetVehicleCvs(int address)
    {
        return locoCvData.TryGetValue(address, out var cvs) ? cvs : [];
    }

    protected override void PrepareFeatures()
    {
        base.PrepareFeatures();

        AddOrUpdateFeature(BiDiBFeature.FEATURE_GEN_WATCHDOG, 20);
        AddOrUpdateFeature(BiDiBFeature.FEATURE_GEN_DRIVE_ACK, 1);
        AddOrUpdateFeature(BiDiBFeature.FEATURE_GEN_SWITCH_ACK, 1);
        AddOrUpdateFeature(BiDiBFeature.FEATURE_GEN_POM_REPEAT, 3);
        AddOrUpdateFeature(BiDiBFeature.FEATURE_GEN_DRIVE_BUS, 1);
        AddOrUpdateFeature(BiDiBFeature.FEATURE_GEN_LOK_LOST_DETECT, 1);
        AddOrUpdateFeature(BiDiBFeature.FEATURE_GEN_NOTIFY_DRIVE_MANUAL, 3);
        AddOrUpdateFeature(BiDiBFeature.FEATURE_GEN_START_STATE, 1);
        AddOrUpdateFeature(BiDiBFeature.FEATURE_GEN_EXT_AVAILABLE, 1);
    }

    protected override void OnHandleMessage(BiDiBInputMessage message)
    {
        base.OnHandleMessage(message);

        if (message == null || AddResponse == null)
        {
            return;
        }
            
        switch (message.MessageType)
        {
            case BiDiBMessage.MSG_CS_POM:
            {
                byte[] ackParameters = new byte[6];
                Array.Copy(message.MessageParameters, 0, ackParameters, 0, 5);
                ackParameters[5] = 1;
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_CS_POM_ACK, message.SequenceNumber, ackParameters));

                byte[] bmCvParameters = new byte[5];
                ushort address = ByteUtils.GetDecoderAddress(message.MessageParameters[0], message.MessageParameters[1]);

                if (address == 20)
                {
                    return; // simulate no response error
                }

                if (!locoCvData.ContainsKey(address))
                {
                    locoCvData.Add(address, []);
                }

                int cvNumber = BitConverter.ToInt16([message.MessageParameters[6], message.MessageParameters[7]], 0) + 1;
                if (locoCvData[address].All(x => x.Number != cvNumber))
                {
                    locoCvData[address].Add(new VehicleCvData { Number = cvNumber, Value = Convert.ToByte(StaticRandom.Instance.Next(255)) });
                }

                var optCode = (CommandStationProgPoMOpCode)message.MessageParameters[5];
                if (optCode == CommandStationProgPoMOpCode.BIDIB_CS_POM_WR_BYTE)
                {
                    byte value = message.MessageParameters[9];
                    locoCvData[address].First(x => x.Number == cvNumber).Value = value;
                }

                Array.Copy(message.MessageParameters, 0, bmCvParameters, 0, 2);
                Array.Copy(message.MessageParameters, 6, bmCvParameters, 2, 2);

                if (cvNumber is > 90 and < 100)
                {
                    Task.Delay(50).Wait();
                    bmCvParameters[4] = 0;
                    AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage([2, 1], BiDiBMessage.MSG_BM_CV,
                        message.SequenceNumber, bmCvParameters));
                    Task.Delay(50).Wait();
                    bmCvParameters[4] = 50;
                    AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage([2, 2], BiDiBMessage.MSG_BM_CV,
                        message.SequenceNumber, bmCvParameters));
                    Task.Delay(50).Wait();
                    bmCvParameters[4] = 0;
                    AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage([2, 1], BiDiBMessage.MSG_BM_CV,
                        message.SequenceNumber, bmCvParameters));
                }

                Task.Delay(50).Wait();
                bmCvParameters[4] = locoCvData[address].First(x => x.Number == cvNumber).Value;
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_BM_CV, message.SequenceNumber, bmCvParameters));
                //Task.Delay(50).Wait();
                //bmCvParameters[4] += 1;
                //addResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_BM_CV, message.SequenceNumber, bmCvParameters));

                break;
            }
            case BiDiBMessage.MSG_CS_DCCA:
            {
                HandleDccAMessage(message);
                break;
            }
            case BiDiBMessage.MSG_CS_DRIVE:
            {
                HandleCsDriveMessage(message);
                break;
            }
        }
    }

    private void HandleDccAMessage(BiDiBInputMessage message)
    {
        var optCode = (DccaOptCode) message.MessageParameters[0];

        switch (optCode)
        {
            case DccaOptCode.LogonEnableAll:
            case DccaOptCode.LogonEnableAcc:
            case DccaOptCode.LogonEnableNow:
            case DccaOptCode.LogonEnableLoco:
            {
                HandleLogonEnable(message);
                break;
            }
            case DccaOptCode.LogonAssign:
            {
                HandleLogonAssign(message);
                break;
            }
            case DccaOptCode.Select:
            {
                HandleSelect(message);
                break;
            }
        }
    }

    private void HandleLogonEnable(BiDiBInputMessage message)
    {
        byte[] parameters =
        [
            0,
            (byte)DccaOptCode.LogonNewDid,
            0xAA,
            0xAA,
            0xAA,
            0xAA,
            0x91,
            0x00,
        ];
        var responseMessage = BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_BM_DCCA,
            message.SequenceNumber, parameters);
        AddResponse.Invoke(responseMessage);
    }

    private void HandleLogonAssign(BiDiBInputMessage message)
    {
        byte[] parameters =
        [
            (byte)DccaOptCode.LogonAssign,
            0x01,
        ];
        var responseMessage = BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_CS_DCCA_ACK,
            message.SequenceNumber, parameters);
        AddResponse.Invoke(responseMessage);
    }

    private void HandleSelect(BiDiBInputMessage message)
    {
        var selectCommand = (DccaOptCode) message.MessageParameters[7];
        
        if(selectCommand != DccaOptCode.SelectReadShortInfo)
        {
            return;
        }
        
        // request layout: 1..4:addr/did, 5,6:mid, 7:namespace, 8..11:cv
        var decUid = new byte[6];
        Array.Copy(message.MessageParameters, 1, decUid, 0, 4);
        Array.Copy(message.MessageParameters, 5, decUid, 4, 2);

        var shortInfo = new byte[5];
        StaticRandom.Instance.NextBytes(shortInfo);

        var parameters = new byte[8 + shortInfo.Length];
        parameters[0] = 0;
        parameters[1] = (byte)DccaOptCode.ShortInfo;
        Array.Copy(decUid, 0, parameters, 2, decUid.Length);
        Array.Copy(shortInfo, 0, parameters, 2 + decUid.Length, shortInfo.Length);

        var responseMessage = BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_BM_DCCA,
            message.SequenceNumber, parameters);
        AddResponse.Invoke(responseMessage);
    }

    private void HandleCsDriveMessage(BiDiBInputMessage message)
    {
        var addrLow = message.MessageParameters[0];
        var addrHigh = message.MessageParameters[1];
        var speedByte = message.MessageParameters[4];       // bits 6:0 = speed, bit 7 = direction
        var speedValue = (byte)(speedByte & 0x7F);          // strip direction bit

        byte[] ackParams =
        [
            addrLow,
            addrHigh,
            1
        ];
        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(
            Address, BiDiBMessage.MSG_CS_DRIVE_ACK, LastSequenceNumber++, ackParams));
        
        var address = ByteUtils.GetDecoderAddress(addrLow, addrHigh);

        if (speedValue <= 1)
        {
            driveStates.Remove(address);
            byte[] stopParams =
            [
                addrLow,
                addrHigh,
                0,
                0x00
            ];
            AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(
                Address, BiDiBMessage.MSG_BM_SPEED, LastSequenceNumber++, stopParams));
            return;
        }

        if (!driveStates.TryGetValue(address, out var state))
        {
            state = new DriveState { CurrentSpeed = speedValue, AddressLow = addrLow, AddressHigh = addrHigh };
            driveStates[address] = state;
        }
        else
        {
            state.CurrentSpeed = speedValue;
            state.AddressLow = addrLow;
            state.AddressHigh = addrHigh;
        }
        
        byte[] bmSpeedParameters =
        [
            addrLow,
            addrHigh,
            state.CurrentSpeed,
            0x00
        ];
        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(
            Address, BiDiBMessage.MSG_BM_SPEED, LastSequenceNumber++, bmSpeedParameters));
    }

    protected override void OnFifthCycleValueChangeTrigger()
    {
        base.OnFifthCycleValueChangeTrigger();

        if (!IsBoosterOn)
        {
            return;
        }

        foreach (var address in driveStates.Keys)
        {
            var state = driveStates[address];
            var variation = (byte)Math.Max(1, state.CurrentSpeed * 0.1);
            var newSpeed = StaticRandom.Instance.Next(2) == 0
                ? (byte)Math.Min(127, state.CurrentSpeed + variation)
                : (byte)Math.Max(2, state.CurrentSpeed - variation);
            
            byte[] bmSpeedParameters =
            [
                state.AddressLow,
                state.AddressHigh,
                newSpeed,
                0x00
            ];
            AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(
                Address, BiDiBMessage.MSG_BM_SPEED, LastSequenceNumber++, bmSpeedParameters));
        }
    }

    private sealed class DriveState
    {
        public byte CurrentSpeed { get; set; }
        public byte AddressLow { get; set; }
        public byte AddressHigh { get; set; }
    }
}