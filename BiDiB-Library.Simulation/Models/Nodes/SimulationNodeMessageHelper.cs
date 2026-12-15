using System;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Enumerations;
using org.bidib.Net.Core.Message;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Core.Models.BiDiB.Base;
using org.bidib.Net.Core.Models.Messages.Input;
using org.bidib.Net.Core.Models.Messages.Output;
using ConfigXGetAllMessage = org.bidib.Net.Core.Models.Messages.Input.ConfigXGetAllMessage;
using LcConfigXOutMessage = org.bidib.Net.Core.Models.Messages.Output.LcConfigXMessage;

namespace org.bidib.Net.Simulation.Models.Nodes;

internal static class SimulationNodeMessageHelper
{
    internal static void HandleMacroParaGet(
        BiDiBInputMessage inputMessage,
        Macro[] macros,
        Func<byte> getNextSequenceNumber,
        Action<byte[]> addResponse)
    {
        if (inputMessage is not LcMacroParaGetMessage message || macros.Length == 0)
        {
            return;
        }

        var macro = Array.Find(macros, x => x.Number == message.MacroNumber);
        if (macro == null)
        {
            return;
        }

        var parameter = Array.Find(macro.MacroParameters, p => p.Type == message.MacroParameter);
        if (parameter == null)
        {
            return;
        }

        var lcMessage = new LcMacroParaMessage(message.Address, (byte)macro.Number, parameter.Type, parameter.Value)
        {
            SequenceNumber = getNextSequenceNumber()
        };
        addResponse.Invoke(lcMessage.GetMessageBytes());
    }

    internal static void HandleConfigXGetAll(
        BiDiBInputMessage inputMessage,
        Port[] ports,
        Func<byte> getNextSequenceNumber,
        Action<byte[]> addResponse)
    {
        if (inputMessage is not ConfigXGetAllMessage message || message.StartPort > PortType.Light || ports is not { Length: > 0 })
        {
            return;
        }

        foreach (var port in ports)
        {
            if (port is not OutputLight lightPort)
            {
                continue;
            }

            var lcMessage = new LcConfigXOutMessage(
                message.Address,
                PortType.Light,
                (byte)lightPort.Number,
                0x01,
                (byte)lightPort.Number,
                01, 00, 02, 00, 03, 00, 04, 00)
            {
                SequenceNumber = getNextSequenceNumber()
            };
            addResponse.Invoke(lcMessage.GetMessageBytes());
        }
    }

    internal static void HandleFirmwareUpdateOperation(BiDiBInputMessage message, Action<byte[]> addResponse)
    {
        var operation = (FirmwareUpdateOperation)message.MessageParameters[0];
        (FirmwareUpdateStatus Status, byte Timeout)? response = operation switch
        {
            FirmwareUpdateOperation.BIDIB_MSG_FW_UPDATE_OP_ENTER => (FirmwareUpdateStatus.BIDIB_MSG_FW_UPDATE_STAT_READY, 0),
            FirmwareUpdateOperation.BIDIB_MSG_FW_UPDATE_OP_SETDEST => (FirmwareUpdateStatus.BIDIB_MSG_FW_UPDATE_STAT_DATA, message.MessageParameters[1]),
            FirmwareUpdateOperation.BIDIB_MSG_FW_UPDATE_OP_DATA => (FirmwareUpdateStatus.BIDIB_MSG_FW_UPDATE_STAT_DATA, 1),
            FirmwareUpdateOperation.BIDIB_MSG_FW_UPDATE_OP_DONE => (FirmwareUpdateStatus.BIDIB_MSG_FW_UPDATE_STAT_READY, 0),
            FirmwareUpdateOperation.BIDIB_MSG_FW_UPDATE_OP_EXIT => (FirmwareUpdateStatus.BIDIB_MSG_FW_UPDATE_STAT_EXIT, 0),
            _ => null
        };

        if (response.HasValue)
        {
            addResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(
                message.Address,
                BiDiBMessage.MSG_FW_UPDATE_STAT,
                message.SequenceNumber,
                (byte)response.Value.Status,
                response.Value.Timeout));
        }
    }
}
