using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using org.bidib.Net.Core.Message;
using org.bidib.Net.Core.Models.BiDiB.Extensions;
using org.bidib.Net.Core.Utils;
using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Simulation.Models.Nodes;
using Node = org.bidib.Net.Simulation.Models.Definition.Node;

namespace org.bidib.Net.Simulation.Services;

public sealed class BiDiBInterfaceSimulator : IBiDiBInterfaceSimulator
{
    private readonly BlockingCollection<byte[]> outputMessageQueue;
    private readonly BlockingCollection<byte[]> inputMessageQueue;
    private bool isActive;
    private readonly IBiDiBMessageExtractor messageExtractor;
    private readonly ISimulationNodeFactory simulationNodeFactory;
    private readonly bool useMessageSecurity;
    private readonly Dictionary<int, SimulationNode> nodes;


    public BiDiBInterfaceSimulator(IBiDiBMessageExtractor messageExtractor, 
        ISimulationNodeFactory simulationNodeFactory)
        : this(messageExtractor, simulationNodeFactory, true)
    {
    }

    public BiDiBInterfaceSimulator(
        IBiDiBMessageExtractor messageExtractor,
        ISimulationNodeFactory simulationNodeFactory,
        bool useMessageSecurity)
    {
        this.messageExtractor = messageExtractor;
        this.simulationNodeFactory = simulationNodeFactory;
        this.useMessageSecurity = useMessageSecurity;

        inputMessageQueue = new BlockingCollection<byte[]>();
        outputMessageQueue = new BlockingCollection<byte[]>();
        nodes = new Dictionary<int, SimulationNode>();
    }

    public void Load(SimulationDefinition simulationDefinition)
    {
        if (simulationDefinition == null)
        {
            throw new ArgumentNullException(nameof(simulationDefinition));
        }
            
        var master = simulationNodeFactory.Create(simulationDefinition.Master, EnqueueResponse);
        nodes.Add(master.GetAddress(), master);
        AddSubNodes(master, simulationDefinition.Master.Nodes ?? Enumerable.Empty<Node>());
    }

    private void AddSubNodes(SimulationNode parent, IEnumerable<Node> subNodes)
    {
        foreach (var subNode in subNodes)
        {
            var node = simulationNodeFactory.Create(subNode, EnqueueResponse);
            if (parent.GetAddress() != 0)
            {
                var extendedAddress = new byte[parent.Address.Length + 1];
                Array.Copy(parent.Address, 0, extendedAddress, 0, parent.Address.Length);
                extendedAddress[parent.Address.Length] = node.Address[0];
                node.Address = extendedAddress;
            }
            nodes.Add(node.GetAddress(), node);
            parent.Children.Add(node);

            if (subNode is Hub hub)
            {
                AddSubNodes(node, hub.Nodes ?? Enumerable.Empty<Node>());
            }
        }
    }

    public void Start()
    {
        isActive = true;
        Task.Factory.StartNew(ProcessInputQueue, TaskCreationOptions.LongRunning);
        Task.Factory.StartNew(ProcessOutputQueue, TaskCreationOptions.LongRunning);
        
        foreach (var simulationNode in nodes.Values)
        {
            simulationNode.Start();
        }
    }

    private void ProcessInputQueue()
    {
        while (isActive)
        {
            if (!inputMessageQueue.TryTake(out var message, 100))
            {
                continue;
            }

            DataReceived?.Invoke(message);
        }
    }

    private void ProcessOutputQueue()
    {
        while (isActive)
        {
            if (!outputMessageQueue.TryTake(out var message, 100))
            {
                continue;
            }

            ProcessOutputMessage(message);
        }
    }

    public void Stop()
    {
        isActive = false;
        foreach (var simulationNode in nodes.Values)
        {
            simulationNode.Stop();
        }
        ClearQueue(inputMessageQueue);
        ClearQueue(outputMessageQueue);
    }

    private static void ClearQueue(BlockingCollection<byte[]> queue)
    {
        while (queue.Count > 0)
        {
            queue.TryTake(out var _, 10);
        }
    }

    public void ProcessMessage(byte[] messageBytes)
    {
        if(messageBytes == null)
        {
            throw new ArgumentNullException(nameof(messageBytes));
        }

        outputMessageQueue.Add(messageBytes);
    }

    private void ProcessOutputMessage(byte[] message)
    {
        var messages = messageExtractor.ExtractMessage(message, useMessageSecurity);

        foreach (var inputMessage in messages)
        {
            if (!nodes.ContainsKey(inputMessage.Address.GetArrayValue()))
            {
                continue;
            }

            var node = nodes[inputMessage.Address.GetArrayValue()];
            node.HandleMessage(inputMessage);
        }
    }

    private void EnqueueResponse(byte[] responseBytes)
    {
        inputMessageQueue.Add(responseBytes);
    }

    public Action<byte[]> DataReceived { get; set; }

    public void Dispose()
    {
        outputMessageQueue?.Dispose();
        inputMessageQueue?.Dispose();
    }
}