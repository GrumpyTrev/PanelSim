namespace SoftPlc
{
	public enum NodeOp : byte { PowerRail, Contact, Literal, BlockOutput, BlockMember, CoilPassThrough }

	public enum RungOutputOp : byte { Coil, StandaloneBlock }

	public readonly struct CompiledNode( NodeOp op, int idx, int pin, bool neg, PlcValue lit, int[] inputs )
	{
		public readonly NodeOp Op = op;
		public readonly int TagOrBlockIndex = idx;
		public readonly int OutputPinIndex = pin;
		public readonly bool Negated = neg;
		public readonly PlcValue LiteralValue = lit;
		public readonly int[] InputNodeIndices = inputs;
	}

	public sealed class CompiledTimer( TimerBlock instance, int[][] pinInputs )
	{
		public readonly TimerBlock Instance = instance;
		public readonly int[][] PinInputNodeIndices = pinInputs;
		public readonly PlcValue[] PinInputBuffer = new PlcValue[ pinInputs.Length ];
	}

	public readonly struct CompiledRungOutput( RungOutputOp op, int targetIndex, int[] inputs )
	{
		public readonly RungOutputOp Op = op;
		public readonly int TargetIndex = targetIndex;
		public readonly int[] InputNodeIndices = inputs;
	}
}
