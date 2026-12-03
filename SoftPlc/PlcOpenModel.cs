using System.Xml.Serialization;

namespace SoftPlc
{
    public class PlcOpenModel
    {
		[XmlRoot( "project", Namespace = "http://www.plcopen.org/xml/tc6_0201" )]
		public class PlcProject
        {
            [XmlElement("types")]
            public ProjectTypes Types { get; set; }

			[XmlElement("instances")]
			public ProjectInstances Instances { get; set; }
		}

        public class ProjectTypes
        {
            [XmlArray("pous")]
            [XmlArrayItem("pou")]
            public List<Pou> Pous { get; set; }
        }

		public class ProjectInstances
		{
			[XmlArray( "configurations" )]
			[XmlArrayItem( "configuration" )]
			public List<Configuration> Configurations { get; set; }
		}

		public class Configuration
		{
			[XmlAttribute( "name" )]
			public string Name { get; set; }

			[XmlElement( "resource" )]
			public Resource Resource { get; set; }
		}

		public class Resource
		{
			[XmlAttribute( "name" )]
			public string Name { get; set; }

			[XmlElement( "task" )]
			public PlcTask Task { get; set; }
		}

		public class PlcTask
		{
			[XmlAttribute( "name" )]
			public string Name { get; set; }

			[XmlAttribute( "interval" )]
			public string Interval { get; set; }

			[XmlElement( "pouInstance" )]
			public PouInstance PouInstance { get; set; }
		}

		public class PouInstance
		{
			[XmlAttribute( "name" )]
			public string Name { get; set; }

			[XmlAttribute( "typeName" )]
			public string TypeName { get; set; }
		}

		public class Pou
        {
            [XmlAttribute("name")]
            public string Name { get; set; } 

            [XmlAttribute("pouType")]
            public string PouType { get; set; } 

            [XmlElement("interface")]
            public PouInterface Interface { get; set; } 

            [XmlElement("body")]
            public PouBody Body { get; set; }
        }

        public class PouInterface
        {
            [XmlArray("inputVars")]
            [XmlArrayItem("variable")]
            public List<InterfaceVariable> InputVars { get; set; }

            [XmlArray("outputVars")]
            [XmlArrayItem("variable")]
            public List<InterfaceVariable> OutputVars { get; set; }

            [XmlArray("localVars")]
            [XmlArrayItem("variable")]
            public List<InterfaceVariable> LocalVars { get; set; }
        }

        public class InterfaceVariable
        {
            [XmlAttribute("name")]
            public string Name { get; set; }

            [XmlElement("type")]
            public VariableType Type { get; set; }
        }

        public class VariableType
        {
            [XmlElement("BOOL")]
            public BoolType Bool { get; set; }

            [XmlElement("derived")]
            public DerivedType Derived { get; set; }
        }

        public class BoolType { }
        public class IntType { }
        public class TimeType { }

        public class DerivedType
        {
            [XmlAttribute("name")]
            public string Name { get; set; }
        }

        public class PouBody
        {
            [XmlElement("LD")]
            public LadderDiagram Ld { get; set; }
        }

        public class LadderDiagram
        {
            [XmlElement("leftPowerRail")]
            public List<LeftPowerRail> LeftPowerRails { get; set; }

            [XmlElement("contact")]
            public List<LdContact> Contacts { get; set; }

            [XmlElement("coil")]
            public List<LdCoil> Coils { get; set; }

            [XmlElement("inVariable")]
            public List<LdInVariable> InVariables { get; set; }

            [XmlElement("block")]
            public List<LdBlock> Blocks { get; set; }
        }

        public abstract class LdElement
        {
            [XmlAttribute("localId")]
            public int LocalId { get; set; }

            [XmlElement("position")]
            public LdPosition Position { get; set; }
        }

        public class LdPosition
        {
            [XmlAttribute("x")]
            public int X { get; set; }

            [XmlAttribute("y")]
            public int Y { get; set; }
        }

        public class ConnectionPointIn
        {
            [XmlElement("connection")]
            public List<LdConnection> Connections { get; set; }
        }

        public class LdConnection
        {
            [XmlAttribute("refLocalId")]
            public int RefLocalId { get; set; }

            [XmlAttribute("formalParameter")]
            public string FormalParameter { get; set; }
        }

        public class LeftPowerRail : LdElement { }

        public class LdContact : LdElement
        {
            [XmlAttribute("negated")]
            public bool Negated { get; set; }

            [XmlElement("connectionPointIn")]
            public ConnectionPointIn ConnectionPointIn { get; set; }

            [XmlElement("variable")]
            public string Variable { get; set; }
        }

        public class LdCoil : LdElement
        {
            [XmlAttribute("negated")]
            public bool Negated { get; set; }

            [XmlAttribute("storage")]
            public string Storage { get; set; }

            [XmlElement("connectionPointIn")]
            public ConnectionPointIn ConnectionPointIn { get; set; }

            [XmlElement("variable")]
            public string Variable { get; set; }
        }

        public class LdInVariable : LdElement
        {
            [XmlElement("expression")]
            public string Expression { get; set; }
        }

        public class LdBlock : LdElement
        {
            [XmlAttribute("typeName")]
            public string TypeName { get; set; }

            [XmlAttribute("instanceName")]
            public string InstanceName { get; set; }

            [XmlArray("inputVariables")]
            [XmlArrayItem("variable")]
            public List<BlockPinVariable> InputVariables { get; set; }

            [XmlArray("outputVariables")]
            [XmlArrayItem("variable")]
            public List<BlockPinVariable> OutputVariables { get; set; }
        }

        public class BlockPinVariable
        {
            [XmlAttribute("formalParameter")]
            public string FormalParameter { get; set; }

            [XmlElement("connectionPointIn")]
            public ConnectionPointIn ConnectionPointIn { get; set; }
        }
    }
}
