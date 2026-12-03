using System.Xml.Serialization;
using Logging;
using Routing;

namespace SoftPlc
{
	/// <summary>
	/// A binder for the PLC execution engine
	/// </summary>
	[XmlType( "plcBinding" )]
	public class PlcBinding : BaseBinding
	{
		/// <summary>
		/// The name of the file to read PLC logic from. This file is in PLC Open TC 6 format.
		/// Note that not all of the file is read in. Only those elements that are relevant to the PlcEngine 
		/// </summary>
		[XmlElement( "plcXmlFile" )]
		public string PlcXmlFile { get; set; } = "";

		/// <summary>
		/// The name of the Pou in the PLC file that contains the logic to be executed
		/// </summary>
		[XmlElement( "pouName" )]
		public string PouName { get; set; } = "";

        /// <summary>
        /// 
        /// </summary>
        protected override void Configure()
        {
            // Deserialise the configured PLC file into the POCO file in Serialisation.cs
            if ( PlcXmlFile.Length > 0 )
            {
				if ( File.Exists( PlcXmlFile ) == true )
				{
					// Create an instance of the XmlSerializer.
					XmlSerializer serializer = new( typeof( PlcOpenModel.PlcProject ) );

					using ( Stream reader = new FileStream( PlcXmlFile, FileMode.Open ) )
					{
						// Call the Deserialize load in a PlcProject state.
						plcProject = ( PlcOpenModel.PlcProject )serializer.Deserialize( reader );
					}

					if ( plcProject != null )
					{
						// Make sure that the specified Pou unit exists
						PlcOpenModel.Pou targetPou =  plcProject.Types.Pous.FirstOrDefault( pou => pou.Name == PouName );
						if ( targetPou != null )
						{
							// Finally before compiling this PLC check that it has any logic inside it
							if ( targetPou.Body != null )
							{
								pouEngine = PlcCompiler.CreatePlcEngine( targetPou );

								if ( pouEngine != null )
								{
									scanTime = 0;

									// Check if there is a task configured for this Pou and if so, set the scan time for the engine
									PlcOpenModel.Configuration configuration = plcProject.Instances.Configurations
										.FirstOrDefault( config => config.Resource.Task.PouInstance.TypeName == PouName );

									if ( configuration != null )
									{
										scanTime = PlcCompiler.ParseLiteral( configuration.Resource.Task.Interval ).TimeTicks;
									}

									if ( scanTime == 0 )
									{
										logger.Warn( $"Pou {PouName} does not have a task configured. Using default scan time of 1000ms" );
										scanTime = 1000_000;
									}
								}
							}
							else
							{
								logger.Fatal( $"Pou {PouName} does not contain any logic" );							}
						}
						else
						{
							logger.Fatal( $"Pou {PouName} does not exists in PLC file {PlcXmlFile}" );
						}
					}
					else
					{
						logger.Fatal( $"Could not read a PLC file {PlcXmlFile}" );
					}
				}
				else
				{
					logger.Fatal( $"PLC file {PlcXmlFile} does not exist" );
				}
			}
		}

        /// <summary>
        /// 
        /// </summary>
        public override void Connect()
		{
			plcRunner = new DeterministicPlcRunner( new Action( pouEngine.ExecuteScanCycle ), TimeSpan.FromMicroseconds( scanTime ) );

			plcRunner.Start();

			// Simulate external I/O updates from main thread
			for ( int i = 0; i < 10; i++ )
			{
				Thread.Sleep( 1000 );
				Console.WriteLine(
					$"Period: {plcRunner.LastCyclePeriodMs:F3} ms | " +
					$"Exec: {plcRunner.LastScanExecutionMs:F3} ms | " +
					$"Overruns: {plcRunner.OverrunCount}"
				);
			}
		}

        /// <summary>
        /// The PlcProject being executed
        /// </summary>
        private PlcOpenModel.PlcProject plcProject;

		private PlcEngine pouEngine;

		private DeterministicPlcRunner plcRunner;

		private long scanTime = 1000;

		/// <summary>
		/// Logger for this class
		/// </summary>
		private static readonly ILog logger = LogManager.GetLogger( System.Reflection.MethodBase.GetCurrentMethod()?.DeclaringType );
	}
}
