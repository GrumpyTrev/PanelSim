
namespace SoftPlc
{
	public class PlcEngine( CompiledRungOutput[] rungs, PlcValue[] tagMemory, CompiledNode[] nodes, CompiledTimer[] timerBlocks  )
	{
		public void ExecuteScanCycle()
		{
			scanCounter++;
			for ( int i = 0; i < rungs.Length; i++ )
			{
				ref readonly CompiledRungOutput output = ref rungs[ i ];
				switch ( output.Op )
				{
					case RungOutputOp.Coil:
					{
						_ = EvaluateNode( output.TargetIndex );
						break;
					}

					case RungOutputOp.StandaloneBlock:
					{
						EnsureTimerEvaluated( output.TargetIndex );
						break;
					}
				}
			}
		}

		private PlcValue EvaluateNode( int nodeIndex )
		{
			PlcValue result;

			if ( nodeScanStamp[ nodeIndex ] == scanCounter )
			{
				result = nodeCachedValues[ nodeIndex ];
			}
			else
			{
				ref readonly CompiledNode node = ref nodes[ nodeIndex ];
				switch ( node.Op )
				{
					case NodeOp.PowerRail:
					{
						result = PlcValue.FromBool( true );
						break;
					}

					case NodeOp.Literal:
					{
						result = node.LiteralValue;
						break;
					}

					case NodeOp.Contact:
					{
						if ( EvaluateBranchArray( node.InputNodeIndices ).AsBool() == false )
						{
							result = PlcValue.FromBool( false );
						}
						else
						{
							bool val = tagMemory[ node.TagOrBlockIndex ].AsBool();
							result = PlcValue.FromBool( node.Negated ? !val : val );
						}

						break;
					}
					
					case NodeOp.BlockOutput:
					{
						EnsureTimerEvaluated( node.TagOrBlockIndex );
						result = timerBlocks[ node.TagOrBlockIndex ].Instance.GetOutput( node.OutputPinIndex );
						break;
					}

					case NodeOp.BlockMember:
					{
						if ( EvaluateBranchArray( node.InputNodeIndices ).AsBool() == false )
						{
							result = PlcValue.FromBool( false );
						}
						else
						{
							bool memberVal = timerBlocks[ node.TagOrBlockIndex ].Instance.GetOutput( node.OutputPinIndex ).AsBool();
							result = PlcValue.FromBool( node.Negated ? !memberVal : memberVal );
						}

						break;
					}

					case NodeOp.CoilPassThrough:
					{
						bool powerIn = EvaluateBranchArray( node.InputNodeIndices ).AsBool();
						tagMemory[ node.TagOrBlockIndex ] = PlcValue.FromBool( node.Negated ? !powerIn : powerIn );
						result = PlcValue.FromBool( powerIn );
						break;
					}

					default:
					{
						result = default;
						break;
					}
				}

				nodeScanStamp[ nodeIndex ] = scanCounter;
				nodeCachedValues[ nodeIndex ] = result;
			}

			return result;
		}

		private void EnsureTimerEvaluated( int timerIndex )
		{
			if ( blockScanStamp[ timerIndex ] != scanCounter )
			{
				blockScanStamp[ timerIndex ] = scanCounter;

				CompiledTimer timer = timerBlocks[ timerIndex ];
				for ( int p = 0; p < timer.PinInputNodeIndices.Length; p++ )
				{
					timer.PinInputBuffer[ p ] = EvaluateBranchArray( timer.PinInputNodeIndices[ p ] );
				}

				timer.Instance.Execute( timer.PinInputBuffer );
			}
		}

		private PlcValue EvaluateBranchArray( int[] nodeIndices )
		{
			PlcValue result;

			if ( nodeIndices.Length == 0 )
			{
				result = PlcValue.FromBool( false );
			}
			else if ( nodeIndices.Length == 1 )
			{
				result = EvaluateNode( nodeIndices[ 0 ] );
			}
			else
			{
				bool orResult = false;
				for ( int i = 0; i < nodeIndices.Length; i++ )
				{
					orResult |= EvaluateNode( nodeIndices[ i ] ).AsBool();
				}

				result = PlcValue.FromBool( orResult );
			}

			return result;
		}

		private readonly int[] nodeScanStamp = new int[ nodes.Length ];
		private readonly PlcValue[] nodeCachedValues = new PlcValue[ nodes.Length ];
		private readonly int[] blockScanStamp = new int[ timerBlocks.Length ];

		private int scanCounter;
	}
}
