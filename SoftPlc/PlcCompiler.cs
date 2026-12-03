using Logging;
using static SoftPlc.PlcOpenModel;

namespace SoftPlc
{
	public class PlcCompiler
	{
		public static PlcEngine CreatePlcEngine( Pou fromPou ) => new PlcCompiler().CompilePou( fromPou );

		public PlcEngine CompilePou( Pou pouToCompile )
		{
			PlcEngine compiledEngine = null;

			// Populate the tag list and timer list with all the variables and timers in the POU
			if ( PopulateTagAndTimerLists( pouToCompile.Interface ) == true )
			{
				LadderDiagram ld = pouToCompile.Body.Ld;

				// Map each node's LocalId to a unique index in the compiledNodes array
				MapLocalIdsToNodes( ld );

				// Allocate the compiled node and block arrays, and a sortable list of rung outputs
				CompiledNode[] compiledNodes = new CompiledNode[ localIdToNodeIndex.Count ];
				CompiledTimer[] compiledTimers = new CompiledTimer[ timerList.Count ];
				List<(int Y, int X, CompiledRungOutput Output)> sortableOutputs = [];

				// Add a node for each LeftPowerRail
				foreach ( LeftPowerRail rail in ld.LeftPowerRails )
				{
					compiledNodes[ localIdToNodeIndex[ rail.LocalId ] ] =
						new CompiledNode( NodeOp.PowerRail, 0, 0, false, default, [] );
				}

				// Add a node for each Contact, resolving its input connections and determining if it's a timer block member access
				foreach ( LdContact contact in ld.Contacts )
				{
					int[] upstream = ResolveConnections( contact.ConnectionPointIn );

					// Check if the contact variable is a timer block member access (e.g., "DelayTimer.Q")
					int dotIndex = contact.Variable.IndexOf( '.' );
					if ( dotIndex > 0 )
					{
						string instName = contact.Variable[ ..dotIndex ];

						compiledNodes[ localIdToNodeIndex[ contact.LocalId ] ] =
							new CompiledNode( NodeOp.BlockMember, timerNameToIndex[ instName ], 0, contact.Negated, default, upstream );
					}
					else
					{
						compiledNodes[ localIdToNodeIndex[ contact.LocalId ] ] =
							new CompiledNode( NodeOp.Contact, tagIndexMap[ contact.Variable ], 0, contact.Negated, default, upstream );
					}
				}

				// Add a node for each InVariable, parsing its literal expression and resolving its input connections
				foreach ( LdInVariable inVar in ld.InVariables )
				{
					compiledNodes[ localIdToNodeIndex[ inVar.LocalId ] ] =
						new CompiledNode( NodeOp.Literal, 0, 0, false, ParseLiteral( inVar.Expression.Trim() ), [] );
				}

				// Add a node for each Timer block, resolving its input connections and creating a CompiledTimer instance
				foreach ( LdBlock timerBlock in ld.Blocks )
				{
					int blockIndex = timerNameToIndex[ timerBlock.InstanceName ];

					// Resolve the input connections for each input pin of the timer block
					int[][] pinInputs = new int[ timerBlock.InputVariables.Count ][];
					foreach ( BlockPinVariable pin in timerBlock.InputVariables )
					{
						int pinIdx = MapTimerInputPin( pin.FormalParameter );
						pinInputs[ pinIdx ] = ResolveConnections( pin.ConnectionPointIn );
					}

					// Create a CompiledTimer instance for this timer block, storing its input node indices
					compiledTimers[ blockIndex ] = new CompiledTimer( timerList[ blockIndex ], pinInputs );

					compiledNodes[ localIdToNodeIndex[ timerBlock.LocalId ] ] =
						new CompiledNode( NodeOp.BlockOutput, blockIndex, 0, false, default, [] );

					// A timer block may have no downstream coil, so add this as a rung output that needs to be evaluated
					sortableOutputs.Add( (timerBlock.Position.Y, timerBlock.Position.X,
						new CompiledRungOutput( RungOutputOp.StandaloneBlock, blockIndex, [] )) );
				}

				// Add a node for each Coil, resolving its input connections and creating a CompiledRungOutput instance
				foreach ( LdCoil coil in ld.Coils )
				{
					compiledNodes[ localIdToNodeIndex[ coil.LocalId ] ] =
						new CompiledNode( NodeOp.CoilPassThrough, tagIndexMap[ coil.Variable ], 0, coil.Negated, default,
							ResolveConnections( coil.ConnectionPointIn ) );

					// Add this coil as a rung output that needs to be evaluated
					sortableOutputs.Add( (coil.Position.Y, coil.Position.X,
						new CompiledRungOutput( RungOutputOp.Coil, localIdToNodeIndex[ coil.LocalId ], [] )) );
				}

				// Sort the rung outputs by their Y and X positions to ensure they are evaluated in the correct order
				CompiledRungOutput[] rungOutputs = [ .. sortableOutputs.OrderBy( item => item.Y ).ThenBy( item => item.X ).Select( item => item.Output ) ];

				TraceCompilationProducts( compiledNodes, compiledTimers, rungOutputs );

				// Create the PlcEngine instance with the compiled nodes, timers, and rung outputs
				compiledEngine = new PlcEngine( rungOutputs, [ .. tagList ], compiledNodes, compiledTimers );
			}
			
			return compiledEngine;
		}

		/// <summary>
		/// Populate the tag and timer block lists
		/// </summary>
		/// <param name="pouInterface"></param>
		/// <returns></returns>
		private bool PopulateTagAndTimerLists( PouInterface pouInterface )
		{
			bool succeded = true;

			IEnumerable<InterfaceVariable> allVariables = pouInterface.InputVars.Concat( pouInterface.LocalVars )
				.Concat( pouInterface.OutputVars );

			foreach ( InterfaceVariable variable in allVariables )
			{
				// The current PlcEngine only supports boolean variables and timer "TON" blocks
				if ( variable.Type.Bool != null )
				{
					logger.Debug( $"Compiling variable no {tagList.Count} : {variable.Name}" );

					tagIndexMap[ variable.Name ] = tagList.Count;
					tagList.Add( PlcValue.FromBool( false ) );
				}
				else if ( ( variable.Type.Derived != null ) && ( variable.Type.Derived.Name == "TON" ) )
				{
					logger.Debug( $"Compiling timer block no {timerList.Count} : {variable.Name}" );

					timerNameToIndex[ variable.Name ] = timerList.Count;
					timerList.Add( new TimerBlock() );
				}
				else
				{
					logger.Fatal( $"Variable {variable.Name} is not a Bool or a Timer block" );
					succeded = false;
				}
			}

			return succeded;
		}

		private void MapLocalIdsToNodes( LadderDiagram ld )
		{
			int nextNodeIdx = 0;

			foreach ( LeftPowerRail rail in ld.LeftPowerRails )
			{
				localIdToNodeIndex[ rail.LocalId ] = nextNodeIdx++;
			}

			foreach ( LdContact contact in ld.Contacts )
			{
				localIdToNodeIndex[ contact.LocalId ] = nextNodeIdx++;
			}

			foreach ( LdInVariable inVar in ld.InVariables )
			{
				localIdToNodeIndex[ inVar.LocalId ] = nextNodeIdx++;
			}

			foreach ( LdBlock block in ld.Blocks )
			{
				localIdToNodeIndex[ block.LocalId ] = nextNodeIdx++;
			}

			foreach ( LdCoil coil in ld.Coils )
			{
				localIdToNodeIndex[ coil.LocalId ] = nextNodeIdx++;
			}
		}

		/// <summary>
		/// Resolves the connections associated with the specified input connection point and returns their corresponding node
		/// indices.
		/// </summary>
		/// <param name="connIn">The input connection point whose connections are to be resolved.  This parameter cannot be null/>.</param>
		/// <returns>An array of integers representing the node indices corresponding to the resolved connections.  If 
		/// connIn is null or has no connections, an empty array is returned.</returns>
		private int[] ResolveConnections( ConnectionPointIn connIn ) =>
			connIn?.Connections.Select( c => localIdToNodeIndex[ c.RefLocalId ] ).ToArray() ?? [];

		private static void TraceCompilationProducts( CompiledNode[] nodes, CompiledTimer[] timers, CompiledRungOutput[] rungs )
		{
			int nodeIndex = 0;
			foreach ( CompiledNode node in nodes )
			{
				logger.Debug( $"Node {nodeIndex++}, Type: {node.Op} Tag#: {node.TagOrBlockIndex} O/P#: {node.OutputPinIndex} Negated: {node.Negated} Value: {node.LiteralValue} Input nodes: {string.Join( ", ", node.InputNodeIndices )}" );
			}

			int timerIndex = 0;
			foreach ( CompiledTimer timer in timers )
			{
				logger.Debug( $"Timer {timerIndex++}, Input node[0] : {string.Join( ", ", timer.PinInputNodeIndices[ 0 ] )}, [1] : {string.Join( ", ", timer.PinInputNodeIndices[ 1 ] )}" );
			}

			int rungIndex = 0;
			foreach ( CompiledRungOutput output in rungs )
			{
				logger.Debug( $"Rung Output {rungIndex++}, TargetTag#: {output.TargetIndex} Op: {output.Op} Input nodes: {string.Join( ", ", output.InputNodeIndices )}" );
			}
		}

		private static int MapTimerInputPin( string pin ) => pin.ToUpperInvariant() switch
		{
			"IN" => 0,
			"PT" => 1,
			_ => 0
		};

		public static PlcValue ParseLiteral( string expr )
		{
			PlcValue val = PlcValue.FromTime( TimeSpan.Zero );

			if ( expr.StartsWith( "T#", StringComparison.OrdinalIgnoreCase ) )
			{
				string timeStr = expr[ 2.. ].ToLowerInvariant();
				if ( timeStr.EndsWith( "ms" ) == true )
				{
					val = PlcValue.FromTime( TimeSpan.FromMilliseconds( double.Parse( timeStr[ ..^2 ] ) ) );
				}
				else if ( timeStr.EndsWith( 's' ) == true )
				{
					val = PlcValue.FromTime( TimeSpan.FromSeconds( double.Parse( timeStr[ ..^1 ] ) ) );
				}
			}

			return val;
		}

		/// <summary>
		/// Represents a dictionary that maps timer names to their corresponding indices.
		/// </summary>
		private readonly Dictionary<string, int> timerNameToIndex = new( StringComparer.OrdinalIgnoreCase );

		/// <summary>
		/// Represents a collection of TimerBlock objects.
		/// </summary>
		private readonly List<TimerBlock> timerList = [];

		/// <summary>
		/// Represents a dictionary that maps tag names to their corresponding indices,  using a case-insensitive string
		/// comparer.
		/// </summary>
		private readonly Dictionary<string, int> tagIndexMap = new( StringComparer.OrdinalIgnoreCase );

		/// <summary>
		/// Represents a list of PLC (Programmable Logic Controller) values.
		/// </summary>
		private readonly List<PlcValue> tagList = [];

		/// <summary>
		/// A dictionary that maps local IDs to node indices, used for tracking the relationship between local IDs and their 
		/// corresponding node indices in a PLC (Programmable Logic Controller) compilation context.
		/// </summary>
		private readonly Dictionary<int, int> localIdToNodeIndex = [];

		/// <summary>
		/// Logger for this class
		/// </summary>
		private static readonly ILog logger = LogManager.GetLogger( System.Reflection.MethodBase.GetCurrentMethod()?.DeclaringType );
	}
}
