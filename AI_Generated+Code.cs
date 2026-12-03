using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Xml.Serialization;
using PlcOpen.Runtime;
using PlcOpen.Serialization;

// ============================================================================
// 1. PLCopen TC6 XML Serialization Models (IEC 61131-10)
// ============================================================================
namespace PlcOpen.Serialization
{
    [XmlRoot("project", Namespace = "http://plcopen.org")]
    public class PlcProject
    {
        [XmlElement("types")]
        public ProjectTypes Types { get; set; } = new();
    }

    public class ProjectTypes
    {
        [XmlArray("pous")]
        [XmlArrayItem("pou")]
        public List<Pou> Pous { get; set; } = new();
    }

    public class Pou
    {
        [XmlAttribute("name")]
        public string Name { get; set; } = string.Empty;

        [XmlAttribute("pouType")]
        public string PouType { get; set; } = string.Empty;

        [XmlElement("interface")]
        public PouInterface Interface { get; set; } = new();

        [XmlElement("body")]
        public PouBody Body { get; set; } = new();
    }

    public class PouInterface
    {
        [XmlArray("inputVars")]
        [XmlArrayItem("variable")]
        public List<InterfaceVariable> InputVars { get; set; } = new();

        [XmlArray("outputVars")]
        [XmlArrayItem("variable")]
        public List<InterfaceVariable> OutputVars { get; set; } = new();

        [XmlArray("localVars")]
        [XmlArrayItem("variable")]
        public List<InterfaceVariable> LocalVars { get; set; } = new();
    }

    public class InterfaceVariable
    {
        [XmlAttribute("name")]
        public string Name { get; set; } = string.Empty;

        [XmlElement("type")]
        public VariableType Type { get; set; } = new();
    }

    public class VariableType
    {
        [XmlElement("BOOL")]
        public BoolType? Bool { get; set; }

        [XmlElement("INT")]
        public IntType? Int { get; set; }

        [XmlElement("TIME")]
        public TimeType? Time { get; set; }

        [XmlElement("derived")]
        public DerivedType? Derived { get; set; }
    }

    public class BoolType { }
    public class IntType { }
    public class TimeType { }

    public class DerivedType
    {
        [XmlAttribute("name")]
        public string Name { get; set; } = string.Empty;
    }

    public class PouBody
    {
        [XmlElement("LD")]
        public LadderDiagram? Ld { get; set; }
    }

    public class LadderDiagram
    {
        [XmlElement("leftPowerRail")]
        public List<LeftPowerRail> LeftPowerRails { get; set; } = new();

        [XmlElement("rightPowerRail")]
        public List<RightPowerRail> RightPowerRails { get; set; } = new();

        [XmlElement("contact")]
        public List<LdContact> Contacts { get; set; } = new();

        [XmlElement("coil")]
        public List<LdCoil> Coils { get; set; } = new();

        [XmlElement("inVariable")]
        public List<LdInVariable> InVariables { get; set; } = new();

        [XmlElement("outVariable")]
        public List<LdOutVariable> OutVariables { get; set; } = new();

        [XmlElement("block")]
        public List<LdBlock> Blocks { get; set; } = new();
    }

    public abstract class LdElement
    {
        [XmlAttribute("localId")]
        public int LocalId { get; set; }

        [XmlElement("position")]
        public LdPosition Position { get; set; } = new();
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
        public List<LdConnection> Connections { get; set; } = new();
    }

    public class LdConnection
    {
        [XmlAttribute("refLocalId")]
        public int RefLocalId { get; set; }

        [XmlAttribute("formalParameter")]
        public string? FormalParameter { get; set; }
    }

    public class LeftPowerRail : LdElement { }

    public class RightPowerRail : LdElement
    {
        [XmlElement("connectionPointIn")]
        public List<ConnectionPointIn> ConnectionPointIns { get; set; } = new();
    }

    public class LdContact : LdElement
    {
        [XmlAttribute("negated")]
        public bool Negated { get; set; }

        [XmlElement("connectionPointIn")]
        public ConnectionPointIn? ConnectionPointIn { get; set; }

        [XmlElement("variable")]
        public string Variable { get; set; } = string.Empty;
    }

    public class LdCoil : LdElement
    {
        [XmlAttribute("negated")]
        public bool Negated { get; set; }

        [XmlAttribute("storage")]
        public string? Storage { get; set; }

        [XmlElement("connectionPointIn")]
        public ConnectionPointIn? ConnectionPointIn { get; set; }

        [XmlElement("variable")]
        public string Variable { get; set; } = string.Empty;
    }

    public class LdInVariable : LdElement
    {
        [XmlElement("expression")]
        public string Expression { get; set; } = string.Empty;
    }

    public class LdOutVariable : LdElement
    {
        [XmlElement("connectionPointIn")]
        public ConnectionPointIn? ConnectionPointIn { get; set; }

        [XmlElement("expression")]
        public string Expression { get; set; } = string.Empty;
    }

    public class LdBlock : LdElement
    {
        [XmlAttribute("typeName")]
        public string TypeName { get; set; } = string.Empty;

        [XmlAttribute("instanceName")]
        public string InstanceName { get; set; } = string.Empty;

        [XmlArray("inputVariables")]
        [XmlArrayItem("variable")]
        public List<BlockPinVariable> InputVariables { get; set; } = new();

        [XmlArray("outputVariables")]
        [XmlArrayItem("variable")]
        public List<BlockPinVariable> OutputVariables { get; set; } = new();
    }

    public class BlockPinVariable
    {
        [XmlAttribute("formalParameter")]
        public string FormalParameter { get; set; } = string.Empty;

        [XmlElement("connectionPointIn")]
        public ConnectionPointIn? ConnectionPointIn { get; set; }
    }
}

// ============================================================================
// 2. Zero-Allocation Value Union, Function Blocks, Engine & Deterministic Runner
// ============================================================================
namespace PlcOpen.Runtime
{
    public enum PlcDataType : byte { Bool, Int, Time }

    [StructLayout(LayoutKind.Explicit)]
    public readonly struct PlcValue
    {
        [FieldOffset(0)] public readonly PlcDataType Type;
        [FieldOffset(8)] public readonly bool BoolVal;
        [FieldOffset(8)] public readonly int IntVal;
        [FieldOffset(8)] public readonly long TimeTicks;

        private PlcValue(PlcDataType type, bool b = false, int i = 0, long t = 0)
        {
            Type = type;
            BoolVal = b;
            IntVal = i;
            TimeTicks = t;
        }

        public static PlcValue FromBool(bool v) => new(PlcDataType.Bool, b: v);
        public static PlcValue FromInt(int v) => new(PlcDataType.Int, i: v);
        public static PlcValue FromTime(TimeSpan v) => new(PlcDataType.Time, t: v.Ticks);

        public bool AsBool() => Type switch
        {
            PlcDataType.Bool => BoolVal,
            PlcDataType.Int => IntVal != 0,
            _ => TimeTicks != 0
        };

        public int AsInt() => Type == PlcDataType.Int ? IntVal : (BoolVal ? 1 : 0);
        public long AsTicks() => Type == PlcDataType.Time ? TimeTicks : 0;
    }

    public interface IZeroAllocFunctionBlock
    {
        void Execute(ReadOnlySpan<PlcValue> inputs);
        PlcValue GetOutput(int pinIndex);
    }

    // IEC 61131-3 On-Delay Timer (TON) | Inputs: 0=IN, 1=PT | Outputs: 0=Q, 1=ET
    public sealed class ZeroAllocTonBlock : IZeroAllocFunctionBlock
    {
        private long _startTimestamp;
        private bool _running;
        private bool _q;
        private long _etTicks;

        public void Execute(ReadOnlySpan<PlcValue> inputs)
        {
            bool inSignal = inputs.AsBool();
            long ptTicks = inputs.AsTicks();

            if (inSignal)
            {
                long now = Stopwatch.GetTimestamp();
                if (!_running)
                {
                    _startTimestamp = now;
                    _running = true;
                }

                long elapsedTicks = (long)((now - _startTimestamp) * (10_000_000.0 / Stopwatch.Frequency));
                if (elapsedTicks >= ptTicks)
                {
                    _etTicks = ptTicks;
                    _q = true;
                }
                else
                {
                    _etTicks = elapsedTicks;
                    _q = false;
                }
            }
            else
            {
                _running = false;
                _etTicks = 0;
                _q = false;
            }
        }

        public PlcValue GetOutput(int pinIndex) => pinIndex switch
        {
            0 => PlcValue.FromBool(_q),
            1 => PlcValue.FromTime(TimeSpan.FromTicks(_etTicks)),
            _ => default
        };
    }

    // IEC 61131-3 Up Counter (CTU) | Inputs: 0=CU, 1=R, 2=PV | Outputs: 0=Q, 1=CV
    public sealed class ZeroAllocCtuBlock : IZeroAllocFunctionBlock
    {
        private bool _prevCu;
        private int _cv;
        private bool _q;

        public void Execute(ReadOnlySpan<PlcValue> inputs)
        {
            bool cu = inputs.AsBool();
            bool reset = inputs.AsBool();
            int pv = inputs.AsInt();

            if (reset) _cv = 0;
            else if (cu && !_prevCu) _cv++;

            _prevCu = cu;

			_q = _cv >= pv;
		}
		
		public PlcValue GetOutput(int pinIndex) => pinIndex switch
		{
		0 => PlcValue.FromBool(_q),
		1 => PlcValue.FromInt(_cv),
		_ => default
		};
	}

	public sealed class ZeroAllocPlcEngine
	{
		private enum NodeOp : byte { PowerRail, Contact, Literal, BlockOutput, BlockMember, CoilPassThrough }
		private enum RungOutputOp : byte { Coil, StandaloneBlock, OutVariable }

		private readonly struct CompiledNode
		{
			public readonly NodeOp Op;
			public readonly int TagOrBlockIndex;
			public readonly int OutputPinIndex;
			public readonly bool Negated;
			public readonly PlcValue LiteralValue;
			public readonly int[] InputNodeIndices;

			public CompiledNode(NodeOp op, int idx, int pin, bool neg, PlcValue lit, int[] inputs)
			{
				Op = op;
				TagOrBlockIndex = idx;
				OutputPinIndex = pin;
				Negated = neg;
				LiteralValue = lit;
				InputNodeIndices = inputs;
			}
		}
		
		private sealed class CompiledBlock
		{
			public readonly IZeroAllocFunctionBlock Instance;
			public readonly int[][] PinInputNodeIndices;
			public readonly PlcValue[] PinInputBuffer;

			public CompiledBlock(IZeroAllocFunctionBlock instance, int[][] pinInputs)
			{
				Instance = instance;
				PinInputNodeIndices = pinInputs;
				PinInputBuffer = new PlcValue[pinInputs.Length];
			}
		}
		
		private readonly struct CompiledRungOutput
		{
			public readonly RungOutputOp Op;
			public readonly int TargetIndex;
			public readonly int[] InputNodeIndices;

			public CompiledRungOutput(RungOutputOp op, int targetIndex, int[] inputs)
			{
				Op = op;
				TargetIndex = targetIndex;
				InputNodeIndices = inputs;
			}
		}

		private static readonly XmlSerializer _serializer = new(typeof(PlcProject));
		private PlcValue[] _tagMemory = Array.Empty();
		private CompiledNode[] _nodes = Array.Empty();
		private CompiledBlock[] _blocks = Array.Empty();
		private CompiledRungOutput[] _rungOutputs = Array.Empty();
		private int[] _blockScanStamp = Array.Empty();
		private int[] _nodeScanStamp = Array.Empty();
		private PlcValue[] _nodeCachedValues = Array.Empty();
		private int _scanCounter;
		private readonly Dictionary<string, int> _tagIndexMap = new(StringComparer.OrdinalIgnoreCase);
		public int GetTagHandle(string tagName) => _tagIndexMap[tagName];
		public PlcValue ReadTag(int handle) => _tagMemory[handle];
		public void WriteTag(int handle, PlcValue value) => _tagMemory[handle] = value;

		public void LoadPouFromXml(string xmlContent, string pouName)
		{
			using var reader = new StringReader(xmlContent);
			var project = (PlcProject)_serializer.Deserialize(reader)!;
			var pou = project.Types.Pous.First(p => p.Name == pouName);
			var ld = pou.Body.Ld ?? throw new InvalidOperationException($"POU '{pouName}' has no LD body.");
			var tagList = new List();
			var fbList = new List();
			var fbNameToIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			var fbNameToType = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

			// 1. Allocate tags & Function Blocks
			var allVars = pou.Interface.InputVars
			.Concat(pou.Interface.OutputVars)
			.Concat(pou.Interface.LocalVars);
			foreach (var v in allVars)
			{
				if (v.Type.Derived != null)
				{
					string fbType = v.Type.Derived.Name.ToUpperInvariant();
					fbNameToIndex[v.Name] = fbList.Count;
					fbNameToType[v.Name] = fbType;
					fbList.Add(fbType switch
					{
						"TON" => new ZeroAllocTonBlock(),
						"CTU" => new ZeroAllocCtuBlock(),
						_ => throw new NotSupportedException($"Unsupported FB: {fbType}")
					});
				}
				else
				{
					_tagIndexMap[v.Name] = tagList.Count;
					tagList.Add(v.Type.Bool != null ? PlcValue.FromBool(false) : PlcValue.FromInt(0));
				}
			}

			// 2. Map XML LocalIds to dense array indices (including Coils for series chaining)
			var localIdToNodeIndex = new Dictionary<int, int>();
			int nextNodeIdx = 0;
			foreach (var rail in ld.LeftPowerRails) localIdToNodeIndex[rail.LocalId] = nextNodeIdx++;
			foreach (var contact in ld.Contacts) localIdToNodeIndex[contact.LocalId] = nextNodeIdx++;
			foreach (var inVar in ld.InVariables) localIdToNodeIndex[inVar.LocalId] = nextNodeIdx++;
			foreach (var block in ld.Blocks) localIdToNodeIndex[block.LocalId] = nextNodeIdx++;
			foreach (var coil in ld.Coils) localIdToNodeIndex[coil.LocalId] = nextNodeIdx++;
			
			// 3. Support multi-pin block connections (e.g., Q vs CV/ET)
			var blockMetaByLocalId = ld.Blocks.ToDictionary(
			b => b.LocalId,
			b => (BlockIndex: fbNameToIndex[b.InstanceName], TypeName: b.TypeName.ToUpperInvariant()));
			var blockPinNodeCache = new Dictionary<(int LocalId, string Pin), int>();
			var extraNodes = new List();

			int[] ResolveConnections(ConnectionPointIn? connIn)
			{
				if (connIn == null || connIn.Connections.Count == 0) return Array.Empty();

				var result = new int[connIn.Connections.Count];
				for (int i = 0; i < connIn.Connections.Count; i++)
				{
					var conn = connIn.Connections[i];
					if (!string.IsNullOrEmpty(conn.FormalParameter) &&
						blockMetaByLocalId.TryGetValue(conn.RefLocalId, out var blkMeta))
					{
						string pinUpper = conn.FormalParameter.ToUpperInvariant();
						if (!blockPinNodeCache.TryGetValue((conn.RefLocalId, pinUpper), out int pinNodeIdx))
						{
							pinNodeIdx = nextNodeIdx + extraNodes.Count;
							int pinIdx = MapOutputPin(blkMeta.TypeName, pinUpper);
							extraNodes.Add(new CompiledNode(
							NodeOp.BlockOutput, blkMeta.BlockIndex, pinIdx, false, default, Array.Empty()));
							blockPinNodeCache[(conn.RefLocalId, pinUpper)] = pinNodeIdx;
						}

						result[i] = pinNodeIdx;
					}
					else
					{
						result[i] = localIdToNodeIndex[conn.RefLocalId];
					}
				}
				return result;
			}
			
			// 4. Compile graphical nodes & schedule all rung endpoints in (Y, X) order
			var compiledNodes = new CompiledNode[nextNodeIdx];
			var compiledBlocks = new CompiledBlock[fbList.Count];
			var sortableOutputs = new List<(int Y, int X, CompiledRungOutput Output)>();

			foreach (var rail in ld.LeftPowerRails)
			{
				compiledNodes[localIdToNodeIndex[rail.LocalId]] =
				new CompiledNode(NodeOp.PowerRail, 0, 0, false, default, Array.Empty());
			}

			foreach (var contact in ld.Contacts)
			{
				int[] upstream = ResolveConnections(contact.ConnectionPointIn);
				int dotIndex = contact.Variable.IndexOf('.');
				if (dotIndex > 0)
				{
					string instName = contact.Variable[..dotIndex];
					string pinName = contact.Variable[(dotIndex + 1)..];
					int blkIdx = fbNameToIndex[instName];
					int pinIdx = MapOutputPin(fbNameToType[instName], pinName);
					compiledNodes[localIdToNodeIndex[contact.LocalId]] = new CompiledNode(
					NodeOp.BlockMember, blkIdx, pinIdx, contact.Negated, default, upstream);
				}
				else
				{
					compiledNodes[localIdToNodeIndex[contact.LocalId]] = new CompiledNode(
					NodeOp.Contact, _tagIndexMap[contact.Variable], 0, contact.Negated, default, upstream);
				}
			}
			
			foreach (var inVar in ld.InVariables)
			{
				compiledNodes[localIdToNodeIndex[inVar.LocalId]] = new CompiledNode(
				NodeOp.Literal, 0, 0, false, ParseLiteral(inVar.Expression.Trim()), Array.Empty());
			}
			
			foreach (var block in ld.Blocks)
			{
				string fbType = block.TypeName.ToUpperInvariant();
				int blkIdx = fbNameToIndex[block.InstanceName];
				var pinInputs = new int[block.InputVariables.Count][];
				foreach (var iv in block.InputVariables)
				{
					int pinIdx = MapInputPin(fbType, iv.FormalParameter);
					pinInputs[pinIdx] = ResolveConnections(iv.ConnectionPointIn);
				}
				
				compiledBlocks[blkIdx] = new CompiledBlock(fbList[blkIdx], pinInputs);
				compiledNodes[localIdToNodeIndex[block.LocalId]] =
				new CompiledNode(NodeOp.BlockOutput, blkIdx, 0, false, default, Array.Empty());
				// Schedule every block in Y/X order so coil-less rungs execute deterministically
				sortableOutputs.Add((block.Position.Y, block.Position.X,
				new CompiledRungOutput(RungOutputOp.StandaloneBlock, blkIdx, Array.Empty())));
			}
			
			foreach (var coil in ld.Coils)
			{
				int nodeIdx = localIdToNodeIndex[coil.LocalId];
				int targetTagIdx = _tagIndexMap[coil.Variable];
				int[] upstream = ResolveConnections(coil.ConnectionPointIn);
				compiledNodes[nodeIdx] = new CompiledNode(
				NodeOp.CoilPassThrough, targetTagIdx, 0, coil.Negated, default, upstream);
				sortableOutputs.Add((coil.Position.Y, coil.Position.X,
				new CompiledRungOutput(RungOutputOp.Coil, nodeIdx, Array.Empty())));
			}
			
			foreach (var ov in ld.OutVariables)
			{
				int targetTagIdx = _tagIndexMap[ov.Expression.Trim()];
				int[] upstream = ResolveConnections(ov.ConnectionPointIn);
				sortableOutputs.Add((ov.Position.Y, ov.Position.X,
				new CompiledRungOutput(RungOutputOp.OutVariable, targetTagIdx, upstream)));
			}
			
			_rungOutputs = sortableOutputs
			.OrderBy(item => item.Y)
			.ThenBy(item => item.X)
			.Select(item => item.Output)
			.ToArray();
			_tagMemory = tagList.ToArray();
			_nodes = compiledNodes.Concat(extraNodes).ToArray();
			_blocks = compiledBlocks;
			_blockScanStamp = new int[compiledBlocks.Length];
			_nodeScanStamp = new int[_nodes.Length];
			_nodeCachedValues = new PlcValue[_nodes.Length];
		}
		
		// =====================================================================
		// HOT PATH: 0 Bytes Allocated Per Scan Cycle
		// =====================================================================
		public void ExecuteScanCycle()
		{
			_scanCounter++;
			for (int i = 0; i < _rungOutputs.Length; i++)
			{
				ref readonly var output = ref _rungOutputs[i];
				switch (output.Op)
				{
					case RungOutputOp.Coil:
					EvaluateNode(output.TargetIndex);
					break;
					case RungOutputOp.StandaloneBlock:
					EnsureBlockEvaluated(output.TargetIndex);
					break;
					case RungOutputOp.OutVariable:
					_tagMemory[output.TargetIndex] = EvaluateBranchArray(output.InputNodeIndices);
					break;
				}
			}
		}
		
		private void EnsureBlockEvaluated(int blkIdx)
		{
			if (_blockScanStamp[blkIdx] == _scanCounter) return;
			_blockScanStamp[blkIdx] = _scanCounter;
			var block = _blocks[blkIdx];
			for (int p = 0; p < block.PinInputNodeIndices.Length; p++)
				block.PinInputBuffer[p] = EvaluateBranchArray(block.PinInputNodeIndices[p]);
			block.Instance.Execute(block.PinInputBuffer);
		}
		
		private PlcValue EvaluateBranchArray(int[] nodeIndices)
		{
			if ( nodeIndices.Length == 0) return PlcValue.FromBool(false);
			if (nodeIndices.Length == 1) return EvaluateNode(nodeIndices);

			bool orResult = false;
			for ( int i = 0; i < nodeIndices.Length; i++ )
			{
				orResult |= EvaluateNode( nodeIndices[ i ] ).AsBool();
			}

			return PlcValue.FromBool(orResult);
		}
		
		private PlcValue EvaluateNode(int nodeIndex)
		{
			if (_nodeScanStamp[nodeIndex] == _scanCounter)
				return _nodeCachedValues[nodeIndex];
			
			ref readonly var node = ref _nodes[nodeIndex];
			PlcValue result;
			switch (node.Op)
			{
				case NodeOp.PowerRail:
				result = PlcValue.FromBool(true);
				break;
				
				case NodeOp.Literal:
				result = node.LiteralValue;
				break;
				
				case NodeOp.Contact:
				if (!EvaluateBranchArray(node.InputNodeIndices).AsBool())
					result = PlcValue.FromBool(false);
				else
				{
					bool val = _tagMemory[node.TagOrBlockIndex].AsBool();
					result = PlcValue.FromBool(node.Negated ? !val : val);
				}
				break;
				
				case NodeOp.BlockOutput:
				EnsureBlockEvaluated(node.TagOrBlockIndex);
				result = _blocks[node.TagOrBlockIndex].Instance.GetOutput(node.OutputPinIndex);
				break;
				
				case NodeOp.BlockMember:
				if (!EvaluateBranchArray(node.InputNodeIndices).AsBool())
					result = PlcValue.FromBool(false);
				else
				{
					bool memberVal = _blocks[node.TagOrBlockIndex].Instance.GetOutput(node.OutputPinIndex).AsBool();
					result = PlcValue.FromBool(node.Negated ? !memberVal : memberVal);
				}
				break;
				
				case NodeOp.CoilPassThrough:
				bool powerIn = EvaluateBranchArray(node.InputNodeIndices).AsBool();
				_tagMemory[node.TagOrBlockIndex] = PlcValue.FromBool(node.Negated ? !powerIn : powerIn);
				result = PlcValue.FromBool(powerIn);
				break;

				default:
				result = default;
				break;
			}
			_nodeScanStamp[nodeIndex] = _scanCounter;
			_nodeCachedValues[nodeIndex] = result;
			
			return result;
		}
		
		private static int MapInputPin(string fbType, string pin) => (fbType, pin.ToUpperInvariant()) switch
		{
			("TON", "IN") => 0, ("TON", "PT") => 1,
			("CTU", "CU") => 0, ("CTU", "R") => 1, ("CTU", "PV") => 2,
			_ => throw new ArgumentException($"Unknown input pin '{pin}' on {fbType}")
		};
		
		private static int MapOutputPin(string fbType, string pin) => (fbType, pin.ToUpperInvariant()) switch
		{
			("TON", "Q") => 0, ("TON", "ET") => 1,
			("CTU", "Q") => 0, ("CTU", "CV") => 1,
			_ => throw new ArgumentException($"Unknown output pin '{pin}' on {fbType}")
		};
		
		private static PlcValue ParseLiteral(string expr)
		{
			if (int.TryParse(expr, out int intVal)) return PlcValue.FromInt(intVal);
			if (expr.StartsWith("T#", StringComparison.OrdinalIgnoreCase))
			{
				string t = expr[2..].ToLowerInvariant();
				if (t.EndsWith("ms")) return PlcValue.FromTime(TimeSpan.FromMilliseconds(double.Parse(t[..^2])));
				if (t.EndsWith("s")) return PlcValue.FromTime(TimeSpan.FromSeconds(double.Parse(t[..^1])));
			}																															
			return PlcValue.FromBool(false);
		}
	}
	
	public sealed class DeterministicPlcRunner : IDisposable
	{
		private readonly Action _executeScanCycle;
		private readonly TimeSpan _targetScanTime;
		private readonly CancellationTokenSource _cts = new();
		private Thread? _scanThread;
		public double LastScanExecutionMs { get; private set; }
		public double LastCyclePeriodMs { get; private set; }
		public long OverrunCount { get; private set; }
		[DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
		private static extern uint TimeBeginPeriod(uint uMilliseconds);
		[DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
		private static extern uint TimeEndPeriod(uint uMilliseconds);

		public DeterministicPlcRunner(Action executeScanCycle, TimeSpan targetScanTime)
		{
		_executeScanCycle = executeScanCycle ?? throw new ArgumentNullException(nameof(executeScanCycle));
		_targetScanTime = targetScanTime;
		}
		
		public void Start()
		{
			if (_scanThread != null) return;
			
			_scanThread = new Thread(RunLoop)
			{
				Name = "PLC_Deterministic_Scan",
				IsBackground = true,
				Priority = ThreadPriority.Highest
			};
			_scanThread.Start();
		}
		
		private void RunLoop()
		{
			bool isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
			if (isWindows) TimeBeginPeriod(1);
			
			try
			{
				long ticksPerScan = (long)(_targetScanTime.TotalSeconds * Stopwatch.Frequency);
				long twoMsTicks = (long)(0.002 * Stopwatch.Frequency);
				long nextTargetTick = Stopwatch.GetTimestamp();
				long lastCycleStartTick = nextTargetTick;
				
				while (!_cts.Token.IsCancellationRequested)
				{
					long scanStartTick = Stopwatch.GetTimestamp();
					LastCyclePeriodMs = (scanStartTick - lastCycleStartTick) * 1000.0 / Stopwatch.Frequency;
					lastCycleStartTick = scanStartTick;
					_executeScanCycle();
					long scanEndTick = Stopwatch.GetTimestamp();
					LastScanExecutionMs = (scanEndTick - scanStartTick) * 1000.0 / Stopwatch.Frequency;
					nextTargetTick += ticksPerScan;
					if (scanEndTick > nextTargetTick)
					{
						OverrunCount++;
						nextTargetTick = scanEndTick;
						continue;
					}
					
					while (nextTargetTick - Stopwatch.GetTimestamp() > twoMsTicks)
					{
						if (_cts.Token.IsCancellationRequested) return;
						Thread.Sleep(1);
					}
					
					while (Stopwatch.GetTimestamp() < nextTargetTick)
					{
						Thread.SpinWait(10);
					}
				}
			}
			finally
			{
				if (isWindows) TimeEndPeriod(1);
			}
		}
		
		public void Stop()
		{
			_cts.Cancel();
			_scanThread?.Join(500);
		}
		
		public void Dispose()
		{
		Stop();
		_cts.Dispose();
		}
	}
}
