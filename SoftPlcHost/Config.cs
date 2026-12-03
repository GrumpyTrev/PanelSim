using MqttInterface;
using Routing;
using SoftPlc;
using System.Xml.Serialization;

namespace SoftPlcHost
{
    /// <summary>
    /// The format of the items read from the configuration file
    /// </summary>
    [XmlRoot( "config" )]
    public class Config : BaseConfig
    {
        [XmlElement(typeof(MqttBinding), ElementName = "mqttBinding")]
        [XmlElement(typeof(PlcBinding), ElementName = "plcBinding")]
        public override BaseBinding[] InterfaceBindings { get; set; } = [];
    }
}
