using org.bidib.Net.Core;
using org.bidib.Net.Core.Enumerations;
using org.bidib.Net.Core.Message;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Core.Models.BiDiB.Base;
using org.bidib.Net.Core.Models.BiDiB.Extensions;
using org.bidib.Net.Core.Models.Messages.Input;
using org.bidib.Net.Core.Models.Messages.Output;
using org.bidib.Net.Core.Utils;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Timers;
using ConfigXGetAllMessage = org.bidib.Net.Core.Models.Messages.Input.ConfigXGetAllMessage;
using LcConfigXOutMessage = org.bidib.Net.Core.Models.Messages.Output.LcConfigXMessage;
using Timer = System.Timers.Timer;

namespace org.bidib.Net.Simulation.Models.Nodes;

public class SimulationNode : Node, IDisposable
{
    private Queue<SimulationNode> nodeTabNodes;
    private int nodeTabVersion;
    private int featureIndex;
    private readonly Timer valueChangeTimer;
    private const int MessageDelay = 50;
    private readonly HashSet<int> vehicleControlledPorts = [];

    public SimulationNode()
    {
        Children = [];
        CvValues = [];
        Features = [];

        nodeTabVersion = 0;

        valueChangeTimer = new Timer(1000) { AutoReset = true };
        valueChangeTimer.Elapsed += HandleValueChangeTimerOnElapsed;
    }

    public ICollection<SimulationNode> Children { get; }
    protected Dictionary<string, string> CvValues { get; }

    public string SoftwareVersion { get; set; }
    public string ProtocolVersion { get; set; }
    public string ProductName { get; set; }

    public Services.ISignalQualitySimulator SignalQualitySimulator { get; set; }

    protected Action<byte[]> AddResponse { get; private set; }

    protected byte LastSequenceNumber { get; set; }
    protected byte LastValueChangedCycle { get; set; }
    protected bool SysEnabled { get; private set; }

    private CommandStationState DccState { get; set; }

    protected bool IsDccOn =>
        DccState is CommandStationState.BIDIB_CS_STATE_GO or CommandStationState.BIDIB_CS_STATE_GO_IGN_WD;

    internal bool IsDccEnabled => IsDccOn;

    protected bool HasDynStateIntervalFeature =>
        this.GetFeature(BiDiBFeature.FEATURE_BM_DYN_STATE_INTERVAL) != null;

    public void Initialize(Action<byte[]> addResponse)
    {
        AddResponse = addResponse;
        PrepareFeatures();
    }

    public virtual void SetAccessories()
    {
    }

    public void Start()
    {
        var feature = this.GetFeature(BiDiBFeature.FEATURE_BM_SIZE);
        if (feature?.Value > 0)
        {
            var existingByNumber = FeedbackPorts?.ToDictionary(p => p.Number) ?? new Dictionary<int, FeedbackPort>();
            var feedbackPorts = new List<FeedbackPort>();
            for (var i = 0; i < feature.Value; i++)
            {
                if (existingByNumber.TryGetValue(i, out var existing))
                {
                    existing.IsFree = true;
                    feedbackPorts.Add(existing);
                }
                else
                {
                    feedbackPorts.Add(new FeedbackPort { Number = i, IsFree = true });
                }
            }

            FeedbackPorts = [..feedbackPorts];
        }

        valueChangeTimer.Start();
    }

    public void Stop()
    {
        SysEnabled = false;
        valueChangeTimer.Stop();
    }

    protected virtual void PrepareFeatures()
    {
        AddOrUpdateFeature(BiDiBFeature.FEATURE_STRING_SIZE, 24);
        AddOrUpdateFeature(BiDiBFeature.FEATURE_RELEVANT_PID_BITS, 16);
        AddOrUpdateFeature(BiDiBFeature.FEATURE_FW_UPDATE_MODE, 1);
    }

    protected void AddOrUpdateFeature(BiDiBFeature featureType, byte value)
    {
        var feature = Array.Find(Features, x => x.FeatureType == featureType);
        if (feature == null)
        {
            feature = new Feature { FeatureId = (byte)featureType };
            var featuresList = Features.ToList();
            featuresList.Add(feature);
            Features = featuresList.ToArray();
        }

        feature.Value = value;
    }

    public void HandleMessage(BiDiBInputMessage message)
    {
        OnHandleMessage(message);
    }

    protected virtual void OnHandleMessage(BiDiBInputMessage message)
    {
        if (message == null || AddResponse == null)
        {
            return;
        }

        switch (message.MessageType)
        {
            case BiDiBMessage.MSG_SYS_ENABLE:
            {
                SysEnabled = true;
                ForwardToChildren(message);
                break;
            }

            case BiDiBMessage.MSG_SYS_DISABLE:
            {
                SysEnabled = false;
                ForwardToChildren(message);
                break;
            }
            case BiDiBMessage.MSG_SYS_GET_MAGIC:
            {
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_SYS_MAGIC,
                    message.SequenceNumber, 0xFE, 0xAF));
                break;
            }
            case BiDiBMessage.MSG_SYS_PING:
            {
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_SYS_PONG,
                    message.SequenceNumber));
                break;
            }
            case BiDiBMessage.MSG_LOCAL_PING:
            {
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_LOCAL_PONG,
                    message.SequenceNumber));
                break;
            }
            case BiDiBMessage.MSG_SYS_GET_P_VERSION:
            {
                var protocol = GetBytesFromDotted(ProtocolVersion);
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address,
                    BiDiBMessage.MSG_SYS_P_VERSION, message.SequenceNumber, protocol));
                break;
            }
            case BiDiBMessage.MSG_SYS_GET_SW_VERSION:
            {
                var software = GetBytesFromDotted(SoftwareVersion);
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address,
                    BiDiBMessage.MSG_SYS_SW_VERSION, message.SequenceNumber, software));
                break;
            }
            case BiDiBMessage.MSG_SYS_GET_UNIQUE_ID:
            {
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address,
                    BiDiBMessage.MSG_SYS_UNIQUE_ID, message.SequenceNumber, UniqueIdBytes));
                break;
            }
            case BiDiBMessage.MSG_NODETAB_GETALL:
                {
                    HandleNodeTabGetAll(message);
                    break;
                }
            case BiDiBMessage.MSG_NODETAB_GETNEXT:
                {
                    HandleNodeTabGetNext(message);
                    break;
                }
            case BiDiBMessage.MSG_VENDOR_ENABLE:
            {
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_VENDOR_ACK,
                    message.SequenceNumber, 1));
                break;
            }
            case BiDiBMessage.MSG_VENDOR_DISABLE:
            {
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_VENDOR_ACK,
                    message.SequenceNumber, 0));
                break;
            }
            case BiDiBMessage.MSG_VENDOR_GET:
            {
                HandleVendorGet(message).ConfigureAwait(false);
                break;
            }
            case BiDiBMessage.MSG_VENDOR_SET:
            {
                HandleVendorSetAsync(message).ConfigureAwait(false);
                break;
            }
            case BiDiBMessage.MSG_ACCESSORY_SET:
            {
                HandleAccessorySet(message);
                break;
            }
            case BiDiBMessage.MSG_ACCESSORY_GET:
            {
                HandleAccessoryGet(message);
                break;
            }
            case BiDiBMessage.MSG_ACCESSORY_PARA_GET:
            {
                HandleAccessoryPara(message);
                break;
            }
            case BiDiBMessage.MSG_ACCESSORY_PARA_SET:
            {
                HandleAccessoryParaSet(message);
                break;
            }
            case BiDiBMessage.MSG_CS_SET_STATE:
                {
                    HandleSetCommandStationState(message);
                    break;
                }
            case BiDiBMessage.MSG_FEATURE_GETALL:
            {
                featureIndex = 0;
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address,
                    BiDiBMessage.MSG_FEATURE_COUNT, message.SequenceNumber,
                    Convert.ToByte(Features?.Length, CultureInfo.CurrentCulture)));
                break;
            }
            case BiDiBMessage.MSG_FEATURE_GETNEXT:
                {
                    HandleFeatureGetNext(message);

                    break;
                }
            case BiDiBMessage.MSG_FEATURE_GET:
            {
                var feature = Array.Find(Features, x => x.FeatureId == message.MessageParameters[0]);
                AddResponse.Invoke(feature != null
                    ? BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_FEATURE,
                        message.SequenceNumber, feature.FeatureId, feature.Value)
                    : BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_FEATURE_NA,
                        message.SequenceNumber, message.MessageParameters[0]));
                break;
            }
            case BiDiBMessage.MSG_FEATURE_SET:
                {
                    HandleFeatureSet(message);
                    break;
                }
            case BiDiBMessage.MSG_STRING_GET:
            {
                HandleStringGet(message);
                break;
            }
            case BiDiBMessage.MSG_STRING_SET:
                {
                    HandleFeatureStringSet(message);
                    break;
                }
            case BiDiBMessage.MSG_BM_GET_RANGE:
            {
                HandleBmGetRange(message);
                break;
            }
            case BiDiBMessage.MSG_SYS_IDENTIFY:
            {
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address,
                    BiDiBMessage.MSG_SYS_IDENTIFY_STATE, message.SequenceNumber, message.MessageParameters));
                break;
            }
            case BiDiBMessage.MSG_FW_UPDATE_OP:
            {
                HandleFirmwareUpdateOperation(message);
                break;
            }
            case BiDiBMessage.MSG_LC_CONFIGX_GET_ALL:
            {
                HandleConfigXGetAll(message as ConfigXGetAllMessage);
                break;
            }
            case BiDiBMessage.MSG_LC_MACRO_PARA_GET:
            {
                HandleMacroParaGet(message as LcMacroParaGetMessage);
                break;
            }
            case BiDiBMessage.MSG_BM_GET_CONFIDENCE:
            {
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(Address, BiDiBMessage.MSG_BM_CONFIDENCE,
                    message.SequenceNumber, 0, 0, 0));
                break;
            }
        }
    }

    private void HandleFeatureStringSet(BiDiBInputMessage message)
    {
        var stringValue = message.MessageParameters.Skip(3).ToArray().GetStringValue();
        if (message.MessageParameters[1] == 0)
        {
            ProductName = stringValue;
        }

        if (message.MessageParameters[1] == 1)
        {
            UserName = stringValue;
        }

        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_STRING,
            message.SequenceNumber, message.MessageParameters));
    }

    private void HandleFeatureSet(BiDiBInputMessage message)
    {
        var feature = Array.Find(Features, x => x.FeatureId == message.MessageParameters[0]);
        if (feature != null)
        {
            feature.Value = feature.FeatureType == BiDiBFeature.FEATURE_GEN_WATCHDOG
                ? (byte)20
                : message.MessageParameters[1];
            AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_FEATURE,
                message.SequenceNumber, feature.FeatureId, feature.Value));
        }
        else
        {
            AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address,
                BiDiBMessage.MSG_FEATURE_NA, message.SequenceNumber, message.MessageParameters[0]));
        }
    }

    private void HandleFeatureGetNext(BiDiBInputMessage message)
    {
        if (featureIndex < Features.Length)
        {
            AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address,
                BiDiBMessage.MSG_FEATURE, message.SequenceNumber, Features[featureIndex].FeatureId,
                Features[featureIndex].Value));
            featureIndex++;
        }
    }

    private void HandleSetCommandStationState(BiDiBInputMessage message)
    {
        var state = (CommandStationState)message.MessageParameters[0];
        DccState = state == CommandStationState.BIDIB_CS_STATE_QUERY
            ? CommandStationState.BIDIB_CS_STATE_OFF
            : state;
        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_CS_STATE,
            message.SequenceNumber, (byte)DccState));
        NotifyDccStateToChildren(DccState);
    }

    private void HandleNodeTabGetNext(BiDiBInputMessage message)
    {
        if (!(nodeTabNodes?.Count > 0))
        {
            return;
        }

        var node = nodeTabNodes.Dequeue();
        var nodeIndex = node == this ? 0 : node.Address[^1];
        var parameters = new List<byte> { Convert.ToByte(nodeTabVersion), Convert.ToByte(nodeIndex) };
        parameters.AddRange(node.UniqueIdBytes);
        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_NODETAB,
            message.SequenceNumber, parameters.ToArray()));
    }

    private void HandleNodeTabGetAll(BiDiBInputMessage message)
    {
        if (!HasSubNodesFunctions)
        {
            return;
        }

        nodeTabNodes = new Queue<SimulationNode>();
        nodeTabNodes.Enqueue(this);
        foreach (var child in Children)
        {
            nodeTabNodes.Enqueue(child);
        }

        nodeTabVersion++;
        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address,
            BiDiBMessage.MSG_NODETAB_COUNT, message.SequenceNumber, Convert.ToByte(Children.Count + 1)));
    }

    private void HandleMacroParaGet(LcMacroParaGetMessage message)
    {
        if (message == null || Macros.Length == 0)
        {
            return;
        }

        var macro = Array.Find(Macros, x => x.Number == message.MacroNumber);

        if (macro == null)
        {
            return;
        }

        var parameter = Array.Find(macro.MacroParameters, p => p.Type == message.MacroParameter);
        if (parameter == null)
        {
            return;
        }

        var lcMessage =
            new LcMacroParaMessage(message.Address, (byte)macro.Number, parameter.Type, parameter.Value)
            {
                SequenceNumber = LastSequenceNumber++
            };
        AddResponse.Invoke(lcMessage.GetMessageBytes());
    }

    private void HandleConfigXGetAll(ConfigXGetAllMessage message)
    {
        if (message == null)
        {
            return;
        }

        if (message.StartPort > PortType.Light || Ports is not { Length: > 0 })
        {
            return;
        }
        
        foreach (var port in Ports)
        {
            if (port is not OutputLight lightPort)
            {
                continue;
            }
            
            var lcMessage =
                new LcConfigXOutMessage(message.Address, PortType.Light, (byte)lightPort.Number, 0x01,
                        (byte)lightPort.Number, 01, 00, 02, 00, 03, 00, 04, 00)
                    { SequenceNumber = LastSequenceNumber++ };
            AddResponse.Invoke(lcMessage.GetMessageBytes());
        }
    }

    private void HandleStringGet(BiDiBInputMessage message)
    {
        var strNamespace = (StringNamespace) message.MessageParameters[0];

        switch (strNamespace)
        {
            case StringNamespace.NodeInfo:
                {
                    HandleNodeInfoStringGet(message);
                    break;
                }
            case StringNamespace.ObjectNames:
                {
                    HandleNodeNameStringGet(message);
                    break;
                }
        }              
    }

    private void HandleNodeNameStringGet(BiDiBInputMessage message)
    {
        var strTarget = (StringIdTarget) message.MessageParameters[1];

        switch (strTarget) {
            case StringIdTarget.Accessory:
                {
                    if(Accessories.Length == 0)
                    {
                        break;
                    }

                    if(message.MessageParameters.Length > 2)
                    {
                        var accessory = Accessories.FirstOrDefault(x => x.Number == message.MessageParameters[2]);

                        if(accessory != null)
                        {
                            var parameters = new List<byte> { 4, 1, message.MessageParameters[2] };
                            parameters.AddRange(GetNameBytes(accessory.Name));
                            AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_STRING, message.SequenceNumber, parameters.ToArray()));
                        }                       
                    }
                    else
                    {
                        foreach (var acc in Accessories)
                        {
                            if(string.IsNullOrEmpty(acc.Name)) {  continue; }
                            var parameters = new List<byte> { (byte) StringNamespace.ObjectNames, (byte)strTarget,  acc.Number, 0 };
                            parameters.AddRange(GetNameBytes(acc.Name));
                            AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_STRING, message.SequenceNumber, parameters.ToArray()));
                        }

                        var listEndParams = new List<byte> { (byte)StringNamespace.ObjectNames, (byte)strTarget, 0xFF, 0xFF, 0x00 };
                        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_STRING, message.SequenceNumber, listEndParams.ToArray()));
                    }

                    break;
                }
        }
    }

    private void HandleNodeInfoStringGet(BiDiBInputMessage message)
    {
        var parameters = new List<byte> { 0 };
        if (message.MessageParameters[1] == 0)
        {
            parameters.Add(0);
            parameters.AddRange(GetNameBytes(ProductName));
        }

        if (message.MessageParameters[1] == 1)
        {
            parameters.Add(1);
            parameters.AddRange(GetNameBytes(UserName));
        }

        if (parameters.Count > 1)
        {
            AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_STRING,
                message.SequenceNumber, parameters.ToArray()));
        }
    }

    private void HandleBmGetRange(BiDiBInputMessage message)
    {
        var feature = Array.Find(Features, x => x.FeatureType == BiDiBFeature.FEATURE_BM_SIZE);
        if (!(feature?.Value > 0))
        {
            return;
        }

        var feedbackStates = FeedbackPorts.Select(port => !port.IsFree).ToList();
        var array = new BitArray(feedbackStates.ToArray());
        var parameters = new byte[2 + feature.Value / 8];
        parameters[0] = message.MessageParameters[0];
        parameters[1] = message.MessageParameters[1];
        array.CopyTo(parameters, 2);
        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_BM_MULTIPLE,
            message.SequenceNumber, parameters));
    }

    private void HandleFirmwareUpdateOperation(BiDiBInputMessage message)
    {
        var operation = (FirmwareUpdateOperation)message.MessageParameters[0];
        switch (operation)
        {
            case FirmwareUpdateOperation.BIDIB_MSG_FW_UPDATE_OP_ENTER:
            {
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address,
                    BiDiBMessage.MSG_FW_UPDATE_STAT, message.SequenceNumber,
                    (byte)FirmwareUpdateStatus.BIDIB_MSG_FW_UPDATE_STAT_READY, 0));
                break;
            }
            case FirmwareUpdateOperation.BIDIB_MSG_FW_UPDATE_OP_SETDEST:
            {
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address,
                    BiDiBMessage.MSG_FW_UPDATE_STAT, message.SequenceNumber,
                    (byte)FirmwareUpdateStatus.BIDIB_MSG_FW_UPDATE_STAT_DATA, message.MessageParameters[1]));
                break;
            }
            case FirmwareUpdateOperation.BIDIB_MSG_FW_UPDATE_OP_DATA:
            {
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address,
                    BiDiBMessage.MSG_FW_UPDATE_STAT, message.SequenceNumber,
                    (byte)FirmwareUpdateStatus.BIDIB_MSG_FW_UPDATE_STAT_DATA, 1));
                break;
            }
            case FirmwareUpdateOperation.BIDIB_MSG_FW_UPDATE_OP_DONE:
            {
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address,
                    BiDiBMessage.MSG_FW_UPDATE_STAT, message.SequenceNumber,
                    (byte)FirmwareUpdateStatus.BIDIB_MSG_FW_UPDATE_STAT_READY, 0));
                break;
            }
            case FirmwareUpdateOperation.BIDIB_MSG_FW_UPDATE_OP_EXIT:
            {
                AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address,
                    BiDiBMessage.MSG_FW_UPDATE_STAT, message.SequenceNumber,
                    (byte)FirmwareUpdateStatus.BIDIB_MSG_FW_UPDATE_STAT_EXIT, 0));
                break;
            }
        }
    }

    private void HandleAccessoryGet(BiDiBInputMessage message)
    {
        var accessory = Array.Find(Accessories, x => x.Number == message.MessageParameters[0]);

        if (accessory == null)
        {
            AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_ACCESSORY_STATE,
                message.SequenceNumber, 255, 0, 0, 0, 0));
            return;
        }

        var aspectCount = accessory.Aspects?.Length ?? 0;
        var parameters = new List<byte>
            { accessory.Number, accessory.ActiveAspect, (byte)aspectCount, 0, 0 }; // max limit is 127

        OnAccessoryGet(accessory, parameters);

        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_ACCESSORY_STATE,
            message.SequenceNumber, [..parameters]));
    }

    protected virtual void OnAccessoryGet(Accessory accessory, ICollection<byte> parameters)
    {
    }

    private void HandleAccessoryPara(BiDiBInputMessage message)
    {
        var accessory = Array.Find(Accessories, x => x.Number == message.MessageParameters[0]);

        if (accessory == null)
        {
            AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_ACCESSORY_PARA,
                message.SequenceNumber, message.MessageParameters[0], 255, 0));

            return;
        }

        var paraNum = (AccessoryParameter)message.MessageParameters[1];
        if (accessory.Parameters.TryGetValue(paraNum, out var data))
        {
            AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_ACCESSORY_PARA,
                message.SequenceNumber, [accessory.Number, (byte)paraNum, .. data]));
            return;
        }

        var paramValue = (byte)StaticRandom.Instance.Next(1, 255);
        accessory.Parameters[paraNum] = [paramValue];
        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_ACCESSORY_PARA,
            message.SequenceNumber, accessory.Number, (byte)paraNum, paramValue));
    }

    private void HandleAccessoryParaSet(BiDiBInputMessage message)
    {
        var accessory = Array.Find(Accessories, x => x.Number == message.MessageParameters[0]);

        if (accessory == null)
        {
            AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_ACCESSORY_PARA,
                message.SequenceNumber, message.MessageParameters[0], 255, 0));

            return;
        }

        var parameter = (AccessoryParameter)message.MessageParameters[1];
        var data = message.MessageParameters.Skip(2).ToArray();
        accessory.Parameters[parameter] = data;

        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_ACCESSORY_PARA,
            message.SequenceNumber, [accessory.Number, (byte)parameter, .. data]));
    }

    private void HandleAccessorySet(BiDiBInputMessage message)
    {
        var accessory = Array.Find(Accessories, x => x.Number == message.MessageParameters[0]);

        if (accessory == null)
        {
            AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_ACCESSORY_STATE,
                message.SequenceNumber, 255, 0, 0, 0, 0));
            return;
        }

        accessory.ActiveAspect = message.MessageParameters[1];


        var parameters = new List<byte>
            { accessory.Number, accessory.ActiveAspect, (byte)accessory.Aspects.Length, 0, 0 }; // max limit is 127

        OnAccessorySet(accessory, accessory.ActiveAspect, parameters);

        if (accessory.ActiveAspect == 3)
        {
            return;
        }

        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_ACCESSORY_STATE,
            message.SequenceNumber, parameters.ToArray()));
    }

    protected virtual void OnAccessorySet(Accessory accessory, byte aspect, ICollection<byte> parameters)
    {
    }

    private async Task HandleVendorGet(BiDiBInputMessage message)
    {
        var nameLength = message.MessageParameters[0];
        var cvNameBytes = new byte[nameLength];
        Array.Copy(message.MessageParameters, 1, cvNameBytes, 0, nameLength);
        var cvName = cvNameBytes.GetStringValue();

        var parameters = new List<byte> { nameLength };
        parameters.AddRange(cvNameBytes);

        OnHandleVendorGet(cvName);

        parameters.AddRange(GetBytes(CvValues[cvName]));
        await Task.Delay(MessageDelay);
        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_VENDOR,
            message.SequenceNumber, parameters.ToArray()));
    }

    protected virtual void OnHandleVendorGet(string cvName)
    {
        var cvValue = CvValues.TryGetValue(cvName, out var value)
            ? value
            : StaticRandom.Instance.Next(1, 255).ToString(CultureInfo.CurrentCulture);

        CvValues[cvName] = cvValue;
    }

    private async Task HandleVendorSetAsync(BiDiBInputMessage message)
    {
        var nameLength = message.MessageParameters[0];
        var cvNameBytes = new byte[nameLength];
        Array.Copy(message.MessageParameters, 1, cvNameBytes, 0, nameLength);
        var cvName = cvNameBytes.GetStringValue();

        var valueLength = message.MessageParameters[nameLength + 1];
        var cvValueBytes = new byte[valueLength];
        Array.Copy(message.MessageParameters, nameLength + 2, cvValueBytes, 0, valueLength);
        var cvValue = cvValueBytes.GetStringValue();

        OnHandleVendorSet(cvName, cvValue);

        if (cvName == "45")
        {
            // force timeout issue
            return;
        }

        await Task.Delay(MessageDelay).ConfigureAwait(false);
        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(message.Address, BiDiBMessage.MSG_VENDOR,
            message.SequenceNumber, message.MessageParameters));
    }

    protected virtual void OnHandleVendorSet(string cvName, string cvValue)
    {
        CvValues[cvName] = cvValue;
    }


    protected void ForwardToChildren(BiDiBInputMessage message)
    {
        foreach (var node in Children)
        {
            node.HandleMessage(message);
        }
    }

    private void NotifyDccStateToChildren(CommandStationState state)
    {
        foreach (var node in Children)
        {
            node.SetDccState(state);
        }
    }

    private void SetDccState(CommandStationState state)
    {
        DccState = state;
        NotifyDccStateToChildren(state);
    }

    private static IEnumerable<byte> GetBytes(string value)
    {
        var parameters = new List<byte> { Convert.ToByte(value.Length) };
        parameters.AddRange(value.Select(Convert.ToByte));
        return parameters.ToArray();
    }

    private static byte[] GetBytesFromDotted(string value)
    {
        var parts = value.Split('.');
        var bytes = parts.Select(x => Convert.ToByte(x, CultureInfo.CurrentCulture)).ToArray();
        Array.Reverse(bytes);
        return bytes;
    }

    private static byte[] GetNameBytes(string name)
    {
        var bytes = new List<byte>();
        if (!string.IsNullOrEmpty(name))
        {
            bytes.Add((byte)name.Length);
            bytes.AddRange(name.Select(Convert.ToByte));
        }
        else
        {
            bytes.Add(0);
        }

        return bytes.ToArray();
    }

    private void HandleValueChangeTimerOnElapsed(object sender, ElapsedEventArgs e)
    {
        LastValueChangedCycle++;
        if (!SysEnabled)
        {
            return;
        }

        OnTriggerValueChange();

        if (LastValueChangedCycle % 10 == 0)
        {
            OnTenthCycleValueChangeTrigger();
        }

        if (LastValueChangedCycle % 5 == 0)
        {
            OnFifthCycleValueChangeTrigger();
        }

        if (LastValueChangedCycle % 4 == 0)
        {
            OnFourthCycleValueChangeTrigger();
        }

        if (LastValueChangedCycle % 3 == 0)
        {
            OnThirdCycleValueChangeTrigger();
        }

        if (LastValueChangedCycle % 2 == 0)
        {
            OnSecondCycleValueChangeTrigger();
        }
    }

    protected virtual void OnTenthCycleValueChangeTrigger()
    {
        if (!(FeedbackPorts?.Length > 0) || !IsDccOn)
        {
            return;
        }

        var feedbackIndex = StaticRandom.Instance.Next(0, FeedbackPorts.Length - 1);
        var port = FeedbackPorts[feedbackIndex];

        if (vehicleControlledPorts.Contains(port.Number))
        {
            return;
        }

        port.IsFree = !port.IsFree;

        var message = port.IsFree
            ? BiDiBMessage.MSG_BM_FREE
            : BiDiBMessage.MSG_BM_OCC;

        AddResponse.Invoke(
            BiDiBMessageGenerator.GenerateMessage(Address, message, LastSequenceNumber++, (byte)port.Number));

        if (port.IsFree)
        {
            port.ClearOccupancies();
        }
        else
        {
            var occInfo = new OccupancyInfo { Address = (ushort)StaticRandom.Instance.Next(1, 10) };
            port.AddOccupancy(occInfo);
            SendAddresses(port.Number, port.Occupancies.Select(x => x.Address));
        }
    }

    protected virtual void OnFifthCycleValueChangeTrigger()
    {
        if (!(FeedbackPorts?.Length > 0) || !IsDccOn)
        {
            return;
        }

        var feedbackIndex = StaticRandom.Instance.Next(0, FeedbackPorts.Length);
        var port = FeedbackPorts[feedbackIndex];
        if (port.IsFree)
        {
            return;
        }

        if (vehicleControlledPorts.Contains(port.Number))
        {
            return;
        }

        var parameters = new List<byte>
        {
            (byte)port.Number,
            0x03,
            0x80,
            (byte)DynState.Distance
        };


        parameters.AddRange(BitConverter.GetBytes(Convert.ToInt16(StaticRandom.Instance.Next(0, short.MaxValue))));
        parameters.AddRange(BitConverter.GetBytes(Convert.ToInt16(StaticRandom.Instance.Next(0, short.MaxValue))));

        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(Address, BiDiBMessage.MSG_BM_DYN_STATE,
            LastSequenceNumber++, [.. parameters]));

        if (HasDynStateIntervalFeature)
        {
            var vehicleAddress = port.Occupancies?.FirstOrDefault()?.Address
                ?? (ushort)StaticRandom.Instance.Next(1, 10);
            SendVehicleSignalQuality(port.Number, vehicleAddress);
        }

        var currentValue = (byte)StaticRandom.Instance.Next(0, 255);
        var currParams = new List<byte>
        {
            (byte)port.Number,
            currentValue
        };
        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(Address, BiDiBMessage.MSG_BM_CURRENT,
            LastSequenceNumber++, [.. currParams]));
    }

    protected virtual void OnFourthCycleValueChangeTrigger()
    {
        if (!(FeedbackPorts?.Length > 0) || !IsDccOn)
        {
            return;
        }

        var feedbackIndex = StaticRandom.Instance.Next(0, FeedbackPorts.Length - 1);
        var port = FeedbackPorts[feedbackIndex];

        if (port.IsFree)
        {
            return;
        }

        if (vehicleControlledPorts.Contains(port.Number))
        {
            return;
        }

        var address = (ushort)StaticRandom.Instance.Next(1, 10);

        if (Array.TrueForAll(port.Occupancies, x => x.Address != address))
        {
            var occInfo = new OccupancyInfo { Address = address };
            port.AddOccupancy(occInfo);

            SendAddresses(port.Number, port.Occupancies.Select(x => x.Address));
            return;
        }

        if (port.Occupancies.Length <= 2)
        {
            return;
        }

        var occupancyInfos = port.Occupancies.ToList();
        occupancyInfos.RemoveAt(1);
        SendAddresses(port.Number, occupancyInfos.Select(x => x.Address));
    }

    protected virtual void OnThirdCycleValueChangeTrigger()
    {
    }

    protected virtual void OnSecondCycleValueChangeTrigger()
    {
    }

    protected virtual void OnTriggerValueChange()
    {
    }

    protected void SendAddresses(int portNumber, IEnumerable<ushort> addresses)
    {
        if (addresses == null)
        {
            return;
        }

        var parameters = new List<byte> { (byte)portNumber };
        foreach (var address in addresses)
        {
            var adr = BitConverter.GetBytes(address);
            parameters.AddRange(adr);
        }

        AddResponse(BiDiBMessageGenerator.GenerateMessage(Address, BiDiBMessage.MSG_BM_ADDRESS, LastSequenceNumber++,
            parameters.ToArray()));
    }

    internal void RegisterVehiclePort(int portNumber) => vehicleControlledPorts.Add(portNumber);

    internal void UnregisterVehiclePort(int portNumber) => vehicleControlledPorts.Remove(portNumber);

    internal void ApplyVehicleOccupied(int portNumber, ushort vehicleAddress)
    {
        var port = FeedbackPorts?.FirstOrDefault(p => p.Number == portNumber);
        if (port == null || AddResponse == null)
        {
            return;
        }

        port.IsFree = false;
        port.ClearOccupancies();
        port.AddOccupancy(new OccupancyInfo { Address = vehicleAddress });

        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(Address, BiDiBMessage.MSG_BM_OCC, LastSequenceNumber++,
            (byte)portNumber));
        SendAddresses(portNumber, port.Occupancies.Select(x => x.Address));
    }

    internal void ApplyVehicleFree(int portNumber)
    {
        var port = FeedbackPorts?.FirstOrDefault(p => p.Number == portNumber);
        if (port == null || AddResponse == null)
        {
            return;
        }

        port.IsFree = true;
        port.ClearOccupancies();

        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(Address, BiDiBMessage.MSG_BM_FREE,
            LastSequenceNumber++, (byte)portNumber));
    }

    internal void SendVehicleDynState(int portNumber, ushort vehicleAddress, short speed)
    {
        if (AddResponse == null)
        {
            return;
        }

        var addrBytes = BitConverter.GetBytes(vehicleAddress);
        var parameters = new List<byte>
        {
            (byte)portNumber,
            addrBytes[0],
            (byte)(addrBytes[1] | 0x80), // high bit = forward direction
            (byte)DynState.Distance
        };
        parameters.AddRange(BitConverter.GetBytes(speed));
        parameters.AddRange(BitConverter.GetBytes((short)0));

        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(Address, BiDiBMessage.MSG_BM_DYN_STATE,
            LastSequenceNumber++, [.. parameters]));
    }

    public void SendVehicleSignalQuality(int portNumber, ushort vehicleAddress)
    {
        if (AddResponse == null || vehicleAddress == 0 || !HasDynStateIntervalFeature)
        {
            return;
        }

        var nodeAddress = string.Join('.', Address ?? [0]);
        var wireValue = SignalQualitySimulator != null
            ? SignalQualitySimulator.GetWireSignalQuality(nodeAddress, portNumber, vehicleAddress)
            : (byte)0;

        var addrBytes = BitConverter.GetBytes(vehicleAddress);
        var parameters = new byte[]
        {
            (byte)portNumber,
            addrBytes[0],
            addrBytes[1],
            (byte)DynState.SignalQuality,
            wireValue
        };

        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(Address, BiDiBMessage.MSG_BM_DYN_STATE,
            LastSequenceNumber++, parameters));
    }

    internal void SendVehicleSpeed(ushort vehicleAddress, byte speed)
    {
        if (AddResponse == null)
        {
            return;
        }

        var addrBytes = BitConverter.GetBytes(vehicleAddress);
        AddResponse.Invoke(BiDiBMessageGenerator.GenerateMessage(Address, BiDiBMessage.MSG_BM_SPEED,
            LastSequenceNumber++,
            addrBytes[0], addrBytes[1], speed, 0x00));
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            valueChangeTimer?.Dispose();
        }
    }
}