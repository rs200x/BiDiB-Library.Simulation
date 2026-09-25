using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Enumerations;
using org.bidib.Net.Core.Message;
using org.bidib.Net.Core.Models.Messages.Input;
using org.bidib.Net.Core.Utils;

namespace org.bidib.Net.Simulation.Models.Nodes;

public class GbmBoostMaster : GbmBoostNode
{
    private readonly Dictionary<int, List<CvValue>> locoCvData = [];
    private readonly Dictionary<ushort, DriveState> driveStates = [];

    public GbmBoostMaster()
    {
        locoCvData.Add(3, [
            new CvValue(1) { Value = 3 },
            new CvValue(8) { Value = 145 },
            new CvValue(17) { Value = 0 },
            new CvValue(18) { Value = 0 },
            new CvValue(29) { Value = 1 },
            new CvValue(250) { Value = 166 }]);

        locoCvData.Add(4, [
            new CvValue(8) { Value = 97 },
            new CvValue(7) { Value = 115 },
            new CvValue(261) { Value = 218 }
        ]);
        locoCvData.Add(5, [new CvValue(8) { Value = 151 }]);
        locoCvData.Add(6, [
            new CvValue(8) { Value = 151 },
            new CvValue(7) { Value = 255 },
            new CvValue(261) { Value = 71 },
            new CvValue(262) { Value = 0 },
            new CvValue(263) { Value = 0 },
            new CvValue(264) { Value = 2 }
        ]);
        locoCvData.Add(128, [
            new CvValue(8) { Value = 151 },
            new CvValue(7) { Value = 255 },
            new CvValue(261) { Value = 179 },
            new CvValue(262) { Value = 0 },
            new CvValue(263) { Value = 0 },
            new CvValue(264) { Value = 2 }
        ]);
        locoCvData.Add(75, [
            new CvValue(8) { Value = 151 },
            new CvValue(7) { Value = 255 },
            new CvValue(261) { Value = 104 },
            new CvValue(262) { Value = 0 },
            new CvValue(263) { Value = 0 },
            new CvValue(264) { Value = 2 },
            new CvValue(285) { Value = 1 },
            new CvValue(286) { Value = 2 },
            new CvValue(287) { Value = 14 },
            new CvValue(288) { Value = 4 }
        ]);
        
        // Zimo MN180N18 5.21
        locoCvData.Add(27, [
            new CvValue(1) { Value = 3 },
            new CvValue(8) { Value = 145 },
            new CvValue(250) { Value = 127 },
            new CvValue(7) { Value = 5 },
            new CvValue(65) { Value = 21 }]);
        
        // D&H PD18A
        locoCvData.Add(30, [
            new CvValue(8) { Value = 97 },
            new CvValue(7) { Value = 12 },
            new CvValue(261) { Value = 134 },
            new CvValue(262) { Value = 3 },
            new CvValue(264) { Value = 12 },
            new CvValue(265) { Value = 50 }
        ]);
        
        // RTB D16
        locoCvData.Add(85, [
            new CvValue(8) { Value = 13 },
            new CvValue(107) { Value = 1 },
            new CvValue(108) { Value = 9 },
            new CvValue(97) { Value = 96 },
            new CvValue(98) { Value = 209 },
        ]);
        
        // OpenCar V5
        locoCvData.Add(90, [
            new CvValue(8) { Value = 13 },
            new CvValue(107) { Value = 1 },
            new CvValue(108) { Value = 1 },
            new CvValue(111) { Value = 50 },
            new CvValue(7) { Value = 5 },
            new CvValue(109) { Value = 27 },
            new CvValue(110) { Value = 1 }
        ]);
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
                    locoCvData[address].Add(new CvValue(cvNumber) { Value = Convert.ToByte(StaticRandom.Instance.Next(255)) });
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

    private sealed class CvValue(int number)
    {
        public int Number { get; } = number;

        public byte Value { get; set; }
    }
}