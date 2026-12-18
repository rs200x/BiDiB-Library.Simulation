using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using org.bidib.Net.Core;
using org.bidib.Net.Core.Enumerations;
using org.bidib.Net.Core.Message;
using org.bidib.Net.Core.Models.BiDiB;
using org.bidib.Net.Simulation.Models.Nodes;
using org.bidib.Net.Testing;

namespace org.bidib.Net.Simulation.Test.Models;

[TestClass]
[TestCategory(TestCategory.UnitTest)]
public class SimulationNodeTests : TestClass
{
    private sealed class TestableSimulationNode : SimulationNode
    {
        public void TriggerTenthCycle() => OnTenthCycleValueChangeTrigger();
    }

    [TestMethod]
    public void OnTenthCycleValueChangeTrigger_ShouldNotToggleFeedbackOccupancy_WhenDccIsEnabled()
    {
        // Arrange
        var responses = new List<byte[]>();
        var messageFactory = new MessageFactory(NullLogger<MessageFactory>.Instance);
        using var node = new TestableSimulationNode
        {
            Address = [4],
            Features = [new Feature { FeatureId = (byte)BiDiBFeature.FEATURE_BM_SIZE, Value = 16 }]
        };
        node.Initialize(responses.Add);
        node.Start();

        var sysEnable = messageFactory.CreateInputMessage(
            BiDiBMessageGenerator.GenerateMessage([4], BiDiBMessage.MSG_SYS_ENABLE, 1));
        var dccGo = messageFactory.CreateInputMessage(
            BiDiBMessageGenerator.GenerateMessage([4], BiDiBMessage.MSG_CS_SET_STATE, 2, (byte)CommandStationState.BIDIB_CS_STATE_GO));
        node.HandleMessage(sysEnable);
        node.HandleMessage(dccGo);
        responses.Clear();

        // Act
        for (var i = 0; i < 20; i++)
        {
            node.TriggerTenthCycle();
        }

        // Assert
        node.Stop();
        responses.Should().BeEmpty();
        node.FeedbackPorts.Should().OnlyContain(p => p.IsFree);
    }
}
