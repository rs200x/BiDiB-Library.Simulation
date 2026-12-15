using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using org.bidib.Net.Core.Models.Xml;
using org.bidib.Net.Core.Services.Interfaces;
using org.bidib.Net.Simulation.Models.Definition;
using org.bidib.Net.Simulation.Services;
using org.bidib.Net.Testing;

namespace org.bidib.Net.Simulation.Test.Services;

[TestClass]
[TestCategory(TestCategory.UnitTest)]
public class SimulationFileLoaderTests : TestClass<SimulationFileLoader>
{
    private Mock<IXmlService> xmlService = null!;
    private Mock<IIoService> ioService = null!;
    private Mock<IJsonService> jsonService = null!;

    protected override void OnTestInitialize()
    {
        base.OnTestInitialize();

        xmlService = new Mock<IXmlService>();
        ioService = new Mock<IIoService>();
        jsonService = new Mock<IJsonService>();

        Target = new SimulationFileLoader(ioService.Object, xmlService.Object, jsonService.Object, NullLogger<SimulationFileLoader>.Instance);
    }

    [TestMethod]
    public void Load_ShouldLoadJson()
    {
        // Arrange
        ioService.Setup(x => x.GetFileExtension(It.IsAny<string>())).Returns(".json");

        var simDef = new SimulationDefinition3
        {
            BidibNode = new BidibSimulationNode()
        };
        jsonService.Setup(x => x.LoadFromFile<SimulationDefinition3>(It.IsAny<string>())).Returns(simDef);

        // Act
        var result = Target.Load("sim.json");

        // Assert
        result.Should().Be(simDef);
    }

    [TestMethod]
    public void Load_ShouldReturnDefaultSim_WhenJsonNotLoaded()
    {
        // Arrange
        ioService.Setup(x => x.GetFileExtension(It.IsAny<string>())).Returns(".json");

        jsonService.Setup(x => x.LoadFromFile<SimulationDefinition>(It.IsAny<string>())).Returns((SimulationDefinition)null!);

        // Act
        var result = Target.Load("sim.json");

        // Assert
        result.Should().Be(SimulationDefinition3.Sample);
    }

    [TestMethod]
    public void Load_ShouldLoadXml()
    {
        // Arrange
        ioService.Setup(x => x.GetFileExtension(It.IsAny<string>())).Returns(".xml");

        xmlService.Setup(x => x.ValidateFile(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(new XmlValidationInfo(XmlValidationResult.Valid, string.Empty));

        var simDef = new SimulationDefinition
        {
            Master = new Master
            {
                ProtocolVersion = "0.5",
                SoftwareVersion = "0.0.1"
            }
        };
        xmlService.Setup(x => x.LoadFromFile<SimulationDefinition>(It.IsAny<string>())).Returns(simDef);

        // Act
        var result = Target.Load("simulation.xml");

        // Assert
        var expected = new SimulationDefinition3
        {
            BidibNode = new BidibSimulationNode
            {
                Protocol = "0.5",
                FirmwareRelease = "0.0.1"
            }
        };
        result.Should().BeEquivalentTo(expected);
    }

    [TestMethod]
    public void Load_ShouldReturnDefaultSim_WhenXmlNotValid()
    {
        // Arrange
        ioService.Setup(x => x.GetFileExtension(It.IsAny<string>())).Returns(".xml");

        xmlService.Setup(x => x.ValidateFile(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(new XmlValidationInfo(XmlValidationResult.ValidationError, string.Empty));

        var simDef = new SimulationDefinition3();
        xmlService.Setup(x => x.LoadFromFile<SimulationDefinition3>(It.IsAny<string>())).Returns(simDef);

        // Act
        var result = Target.Load("sim.xml");

        // Assert
        result.Should().Be(SimulationDefinition3.Sample);
    }


    [TestMethod]
    public void Load_ShouldReturnDefaultSim_WhenXmlNotLoaded()
    {
        // Arrange
        ioService.Setup(x => x.GetFileExtension(It.IsAny<string>())).Returns(".xml");

        xmlService.Setup(x => x.ValidateFile(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(new XmlValidationInfo(XmlValidationResult.ValidationError, string.Empty));

        xmlService.Setup(x => x.LoadFromFile<SimulationDefinition3>(It.IsAny<string>())).Returns((SimulationDefinition3)null!);

        // Act
        var result = Target.Load("sim.xml");

        // Assert
        result.Should().Be(SimulationDefinition3.Sample);
    }
}