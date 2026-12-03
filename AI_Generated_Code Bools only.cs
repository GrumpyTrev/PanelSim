using PlcOpen.Runtime;
using PlcOpen.Serialization;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Xml.Serialization;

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

        [XmlElement("derived")]
        public DerivedType? Derived { get; set; }
    }

    public class BoolType { }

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
// 2. Boolean-Optimized Runtime (>64 Tags), TON Block, Engine & Scan Runner
// ============================================================================
namespace PlcOpen.Runtime
{
    public readonly struct BoolChangeEvent
    {
        public readonly int Handle;
        public readonly bool NewValue;

        public BoolChangeEvent(int handle, bool newValue)
        {
            Handle = handle;
            NewValue = newValue;
        }
    }

    /// <summary>
    /// Lock-free, zero-allocation I/O exchange supporting any number of boolean tags (>64)
    /// via partitioned 64-bit ulong bitmask words.
    /// </summary>
    public sealed class BoolIoExchange
    {
        private readonly int _tagCount;
        private readonly int _wordCount;

        private readonly ulong[] _stagedInputBits;
        private readonly ulong[] _stagedInputMask;

        private readonly ulong[] _publishedOutputs;
        private readonly ulong[] _accumulatedChangeMask;
        private long _changeGeneration;

        public long ChangeGeneration => Volatile.Read(ref _changeGeneration);

        public BoolIoExchange(int tagCount)
        {
            _tagCount = tagCount;
            _wordCount = ( tagCount + 63 ) >> 6; // ceil(tagCount / 64.0)

            _stagedInputBits = new ulong[_wordCount];
            _stagedInputMask = new ulong[_wordCount];
            _publishedOutputs = new ulong[_wordCount];
            _accumulatedChangeMask = new ulong[_wordCount];
        }

        // =====================================================================
        // CALLED BY EXTERNAL THREADS - 100% Lock-Free, O(1)
        // =====================================================================

        public void StageInput(int handle, bool value)
        {
            int word = handle >> 6;
            ulong bit = 1UL << ( handle & 63 );

            if ( value )
                Interlocked.Or(ref _stagedInputBits[word], bit);
            else
                Interlocked.And(ref _stagedInputBits[word], ~bit);

            Interlocked.Or(ref _stagedInputMask[word], bit);
        }

        public bool ReadOutputSnapshot(int handle)
        {
            int word = handle >> 6;
            ulong bit = 1UL << ( handle & 63 );
            return ( Volatile.Read(ref _publishedOutputs[word]) & bit ) != 0;
        }

        // =====================================================================
        // CALLED BY REAL-TIME SCAN THREAD - 0 Bytes Allocated
        // =====================================================================

        public void SyncInputsToScan(bool[] tagMemory)
        {
            for ( int w = 0; w < _wordCount; w++ )
            {
                ulong dirtyMask = Interlocked.Exchange(ref _stagedInputMask[w], 0UL);
                if ( dirtyMask == 0 ) continue;

                ulong inputBits = Volatile.Read(ref _stagedInputBits[w]);
                int baseHandle = w << 6;

                while ( dirtyMask != 0 )
                {
                    int bitPos = BitOperations.TrailingZeroCount(dirtyMask);
                    tagMemory[baseHandle + bitPos] = ( inputBits & ( 1UL << bitPos ) ) != 0;
                    dirtyMask &= dirtyMask - 1;
                }
            }
        }

        public void PublishOutputsFromScan(bool[] tagMemory)
        {
            bool anyChanged = false;

            for ( int w = 0; w < _wordCount; w++ )
            {
                int baseHandle = w << 6;
                int remaining = _tagCount - baseHandle;
                int limit = remaining >= 64 ? 64 : remaining;

                ulong nextWord = 0UL;
                for ( int bitPos = 0; bitPos < limit; bitPos++ )
                {
                    if ( tagMemory[baseHandle + bitPos] )
                        nextWord |= 1UL << bitPos;
                }

                ulong prevWord = Volatile.Read(ref _publishedOutputs[w]);
                ulong changedBits = nextWord ^ prevWord;

                Volatile.Write(ref _publishedOutputs[w], nextWord);

                if ( changedBits != 0 )
                {
                    anyChanged = true;
                    Interlocked.Or(ref _accumulatedChangeMask[w], changedBits);
                }
            }
            if ( anyChanged )
            {
                Interlocked.Increment(ref _changeGeneration);
            }
        }
        // =====================================================================
        // CALLED BY CONSUMER THREADS - O(changed tags), 0 Bytes Allocated
        // =====================================================================
        public int DrainChanges(Span destination, ref long lastSeenGeneration)
        {
            long currentGen = Volatile.Read(ref _changeGeneration);
            if ( currentGen == lastSeenGeneration ) return 0;
            int count = 0;
            bool allDrained = true;
            for ( int w = 0; w < _wordCount; w++ )
            {
                ulong mask = Interlocked.Exchange(ref _accumulatedChangeMask[w], 0UL);
                if ( mask == 0 ) continue;
                ulong currentWord = Volatile.Read(ref _publishedOutputs[w]);
                int baseHandle = w << 6;
                while ( mask != 0 )
                {
                    if ( count >= destination.Length )
                    {
                        // Re-queue remaining unconsumed bits if caller's Span filled up
                        Interlocked.Or(ref _accumulatedChangeMask[w], mask);
                        allDrained = false;
                        break;
                    }
                    int bitPos = BitOperations.TrailingZeroCount(mask);
                    bool newVal = ( currentWord & ( 1UL << bitPos ) ) != 0;
                    destination[count++] = new BoolChangeEvent(baseHandle + bitPos, newVal);
                    mask &= mask - 1;
                }
                if ( !allDrained ) break;
            }
            if ( allDrained )
                lastSeenGeneration = currentGen;
            return count;
        }
    }
    // IEC 61131-3 On-Delay Timer (TON) | Inputs: 0=IN (0/1), 1=PT (ticks) | Outputs: 0=Q
    public sealed class BoolTonBlock
    {
        private long _startTimestamp;
        private bool _running;
        private bool _q;
        public void Execute(ReadOnlySpan inputs)
        {
            bool inSignal = inputs[0] != 0;
            long ptTicks = inputs[1];
            if ( inSignal )
            {
                long now = Stopwatch.GetTimestamp();
                if ( !_running )
                {
                    _startTimestamp = now;
                    _running = true;
                }
                long elapsedTicks = ( long )( ( now - _startTimestamp ) * ( 10_000_000.0 / Stopwatch.Frequency ) );
                _q = elapsedTicks >= ptTicks;
            }
            else
            {
                _running = false;
                _q = false;
            }
        }
        public bool GetBoolOutput(int pinIndex) => pinIndex == 0 && _q;
    }
    public sealed class ZeroAllocPlcEngine
    {
        private enum NodeOp : byte { PowerRail, Contact, Literal, BlockOutput, BlockMember, CoilPassThrough }
        private enum RungOutputOp : byte { Coil, StandaloneBlock }
        private readonly struct CompiledNode
        {
            public readonly NodeOp Op;
            public readonly int TagOrBlockIndex;
            public readonly int OutputPinIndex;
            public readonly bool Negated;
            public readonly long LiteralValue; // Holds TimeSpan.Ticks
            public readonly int[] InputNodeIndices;
            public CompiledNode(NodeOp op, int idx, int pin, bool neg, long lit, int[] inputs)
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
            public readonly BoolTonBlock Instance;
            public readonly int[][] PinInputNodeIndices;
            public readonly long[] PinInputBuffer;
            public CompiledBlock(BoolTonBlock instance, int[][] pinInputs)
            {
                Instance = instance;
                PinInputNodeIndices = pinInputs;
                PinInputBuffer = new long[pinInputs.Length];
            }
        }
        private readonly struct CompiledRungOutput
        {
            public readonly RungOutputOp Op;
            public readonly int TargetIndex;
            public CompiledRungOutput(RungOutputOp op, int targetIndex)
            {
                Op = op;
                TargetIndex = targetIndex;
            }
        }
        private static readonly XmlSerializer _serializer = new(typeof(PlcProject));
        private bool[] _tagMemory = Array.Empty();
        private CompiledNode[] _nodes = Array.Empty();
        private CompiledBlock[] _blocks = Array.Empty();
        private CompiledRungOutput[] _rungOutputs = Array.Empty();
        private int[] _blockScanStamp = Array.Empty();
        private int[] _nodeScanStamp = Array.Empty();
        private long[] _nodeCachedValues = Array.Empty();
        private int _scanCounter;
        private readonly Dictionary<string, int> _tagIndexMap = new(StringComparer.OrdinalIgnoreCase);
        public BoolIoExchange Io { get; private set; } = null!;
        public int GetTagHandle(string tagName) => _tagIndexMap[tagName];
        public void LoadPouFromXml(string xmlContent, string pouName)
        {
            using var reader = new StringReader(xmlContent);
            var project = ( PlcProject )_serializer.Deserialize(reader)!;
            var pou = project.Types.Pous.First(p => p.Name == pouName);
            var ld = pou.Body.Ld ?? throw new InvalidOperationException($"POU '{pouName}' has no LD body.");
            int boolTagCount = 0;
            var fbList = new List();
            var fbNameToIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            // 1. Allocate boolean tag handles (unlimited count) & TON Function Blocks
            var allVars = pou.Interface.InputVars
            .Concat(pou.Interface.OutputVars)
            .Concat(pou.Interface.LocalVars);
            foreach ( var v in allVars )
            {
                if ( v.Type.Derived != null )
                {
                    string fbType = v.Type.Derived.Name.ToUpperInvariant();
                    if ( fbType != "TON" )
                        throw new NotSupportedException($"Only TON Function Blocks are supported (found '{fbType}').");
                    fbNameToIndex[v.Name] = fbList.Count;
                    fbList.Add(new BoolTonBlock());
                }
                else if ( v.Type.Bool != null )
                {
                    _tagIndexMap[v.Name] = boolTagCount++;
                }
                else
                {
                    throw new NotSupportedException($"Only BOOL tags and TON blocks are supported (tag '{v.Name}').");
                }
            }
            // 2. Map XML LocalIds to dense array indices
            var localIdToNodeIndex = new Dictionary<int, int>();
            int nextNodeIdx = 0;
            foreach ( var rail in ld.LeftPowerRails ) localIdToNodeIndex[rail.LocalId] = nextNodeIdx++;
            foreach ( var contact in ld.Contacts ) localIdToNodeIndex[contact.LocalId] = nextNodeIdx++;
            foreach ( var inVar in ld.InVariables ) localIdToNodeIndex[inVar.LocalId] = nextNodeIdx++;
            foreach ( var block in ld.Blocks ) localIdToNodeIndex[block.LocalId] = nextNodeIdx++;
            foreach ( var coil in ld.Coils ) localIdToNodeIndex[coil.LocalId] = nextNodeIdx++;
            // 3. Backward reachability walk from Coils to detect coil-less TON blocks
            var upstreamMap = new Dictionary<int, List>();
            void RegisterUpstream(int targetLocalId, ConnectionPointIn? connIn)
            {
                if ( connIn == null || connIn.Connections.Count == 0 ) return;
                if ( !upstreamMap.TryGetValue(targetLocalId, out var list) )
                {
                    list = new List();
                    upstreamMap[targetLocalId] = list;
                }
                foreach ( var c in connIn.Connections )
                    list.Add(c.RefLocalId);
            }
            foreach ( var c in ld.Contacts ) RegisterUpstream(c.LocalId, c.ConnectionPointIn);
            foreach ( var c in ld.Coils ) RegisterUpstream(c.LocalId, c.ConnectionPointIn);
            foreach ( var b in ld.Blocks )
                foreach ( var iv in b.InputVariables ) RegisterUpstream(b.LocalId, iv.ConnectionPointIn);
            var drivenByCoil = new HashSet();
            var workStack = new Stack();
            foreach ( var c in ld.Coils ) workStack.Push(c.LocalId);
            while ( workStack.Count > 0 )
            {
                int currentId = workStack.Pop();
                if ( !drivenByCoil.Add(currentId) ) continue;
                if ( upstreamMap.TryGetValue(currentId, out var sources) )
                    foreach ( int srcId in sources )
                        workStack.Push(srcId);
            }
            int[] ResolveConnections(ConnectionPointIn? connIn) =>
            connIn?.Connections.Select(c => localIdToNodeIndex[c.RefLocalId]).ToArray()
            ?? Array.Empty();
            // 4. Compile graphical nodes & schedule rung endpoints in (Y, X) order
            var compiledNodes = new CompiledNode[nextNodeIdx];
            var compiledBlocks = new CompiledBlock[fbList.Count];
            var sortableOutputs = new List<(int Y, int X, CompiledRungOutput Output)>();
            foreach ( var rail in ld.LeftPowerRails )
            {
                compiledNodes[localIdToNodeIndex[rail.LocalId]] =
                new CompiledNode(NodeOp.PowerRail, 0, 0, false, 0, Array.Empty());
            }
            foreach ( var contact in ld.Contacts )
            {
                int[] upstream = ResolveConnections(contact.ConnectionPointIn);
                int dotIndex = contact.Variable.IndexOf('.');
                if ( dotIndex > 0 )
                {
                    string instName = contact.Variable[..dotIndex];
                    string pinName = contact.Variable[( dotIndex + 1 )..];
                    int blkIdx = fbNameToIndex[instName];
                    int pinIdx = MapTonOutputPin(pinName);
                    compiledNodes[localIdToNodeIndex[contact.LocalId]] = new CompiledNode(
                    NodeOp.BlockMember, blkIdx, pinIdx, contact.Negated, 0, upstream);
                }
                else
                {
                    compiledNodes[localIdToNodeIndex[contact.LocalId]] = new CompiledNode(
                    NodeOp.Contact, _tagIndexMap[contact.Variable], 0, contact.Negated, 0, upstream);
                }
            }
            foreach ( var inVar in ld.InVariables )
            {
                compiledNodes[localIdToNodeIndex[inVar.LocalId]] = new CompiledNode(
                NodeOp.Literal, 0, 0, false, ParseTimeLiteral(inVar.Expression.Trim()), Array.Empty());
            }
            foreach ( var block in ld.Blocks )
            {
                int blkIdx = fbNameToIndex[block.InstanceName];
                var pinInputs = new int[block.InputVariables.Count][];
                foreach ( var iv in block.InputVariables )
                {
                    int pinIdx = MapTonInputPin(iv.FormalParameter);
                    pinInputs[pinIdx] = ResolveConnections(iv.ConnectionPointIn);
                }
                compiledBlocks[blkIdx] = new CompiledBlock(fbList[blkIdx], pinInputs);
                compiledNodes[localIdToNodeIndex[block.LocalId]] =
                new CompiledNode(NodeOp.BlockOutput, blkIdx, 0, false, 0, Array.Empty());
                if ( !drivenByCoil.Contains(block.LocalId) )
                {
                    sortableOutputs.Add((block.Position.Y, block.Position.X,
                    new CompiledRungOutput(RungOutputOp.StandaloneBlock, blkIdx)));
                }
            }
            foreach ( var coil in ld.Coils )
            {
                int nodeIdx = localIdToNodeIndex[coil.LocalId];
                int targetTagIdx = _tagIndexMap[coil.Variable];
                int[] upstream = ResolveConnections(coil.ConnectionPointIn);
                compiledNodes[nodeIdx] = new CompiledNode(
                NodeOp.CoilPassThrough, targetTagIdx, 0, coil.Negated, 0, upstream);
                sortableOutputs.Add((coil.Position.Y, coil.Position.X,
                new CompiledRungOutput(RungOutputOp.Coil, nodeIdx)));
            }
            _rungOutputs = sortableOutputs
            .OrderBy(item => item.Y)
            .ThenBy(item => item.X)
            .Select(item => item.Output)
            .ToArray();
            _tagMemory = new bool[boolTagCount];
            _nodes = compiledNodes;
            _blocks = compiledBlocks;
            _blockScanStamp = new int[compiledBlocks.Length];
            _nodeScanStamp = new int[_nodes.Length];
            _nodeCachedValues = new long[_nodes.Length];
            Io = new BoolIoExchange(boolTagCount);
            Io.PublishOutputsFromScan(_tagMemory);
        }
        // =====================================================================
        // HOT PATH: 0 Bytes Allocated Per Scan Cycle
        // =====================================================================
        public void ExecuteScanCycle()
        {
            Io.SyncInputsToScan(_tagMemory);
            _scanCounter++;
            for ( int i = 0; i < _rungOutputs.Length; i++ )
            {
                ref readonly var output = ref _rungOutputs[i];
                if ( output.Op == RungOutputOp.Coil )
                    EvaluateNode(output.TargetIndex);
                else
                    EnsureBlockEvaluated(output.TargetIndex);
            }
            Io.PublishOutputsFromScan(_tagMemory);
        }
        private void EnsureBlockEvaluated(int blkIdx)
        {
            if ( _blockScanStamp[blkIdx] == _scanCounter ) return;
            _blockScanStamp[blkIdx] = _scanCounter;
            var block = _blocks[blkIdx];
            for ( int p = 0; p < block.PinInputNodeIndices.Length; p++ )
                block.PinInputBuffer[p] = EvaluateBranchArray(block.PinInputNodeIndices[p]);
            block.Instance.Execute(block.PinInputBuffer);
        }
        private long EvaluateBranchArray(int[] nodeIndices)
        {
            if ( nodeIndices.Length == 0 ) return 0;
            if ( nodeIndices.Length == 1 ) return EvaluateNode(nodeIndices[0]);
            for ( int i = 0; i < nodeIndices.Length; i++ )
            {
                if ( EvaluateNode(nodeIndices[i]) != 0 )
                    return 1;
            }
            return 0;
        }
        private long EvaluateNode(int nodeIndex)
        {
            if ( _nodeScanStamp[nodeIndex] == _scanCounter )
                return _nodeCachedValues[nodeIndex];
            ref readonly var node = ref _nodes[nodeIndex];
            long result;
            switch ( node.Op )
            {
                case NodeOp.PowerRail:
                    result = 1;
                    break;
                case NodeOp.Literal:
                    result = node.LiteralValue;
                    break;
                case NodeOp.Contact:
                    if ( EvaluateBranchArray(node.InputNodeIndices) == 0 )
                        result = 0;
                    else
                    {
                        bool val = _tagMemory[node.TagOrBlockIndex];
                        result = ( node.Negated ? !val : val ) ? 1 : 0;
                    }
                    break;
                case NodeOp.BlockOutput:
                    EnsureBlockEvaluated(node.TagOrBlockIndex);
                    result = _blocks[node.TagOrBlockIndex].Instance.GetBoolOutput(node.OutputPinIndex) ? 1 : 0;
                    break;
                case NodeOp.BlockMember:
                    if ( EvaluateBranchArray(node.InputNodeIndices) == 0 )
                        result = 0;
                    else
                    {
                        bool memberVal = _blocks[node.TagOrBlockIndex].Instance.GetBoolOutput(node.OutputPinIndex);
                        result = ( node.Negated ? !memberVal : memberVal ) ? 1 : 0;
                    }
                    break;
                case NodeOp.CoilPassThrough:
                    bool powerIn = EvaluateBranchArray(node.InputNodeIndices) != 0;
                    _tagMemory[node.TagOrBlockIndex] = node.Negated ? !powerIn : powerIn;
                    result = powerIn ? 1 : 0;
                    break;
                default:
                    result = 0;
                    break;
            }
            _nodeScanStamp[nodeIndex] = _scanCounter;
            _nodeCachedValues[nodeIndex] = result;
            return result;
        }
        private static int MapTonInputPin(string pin) => pin.ToUpperInvariant() switch
        {
            "IN" => 0,
            "PT" => 1,
            _ => throw new ArgumentException($"Unknown TON input pin '{pin}'")
        };
        private static int MapTonOutputPin(string pin) => pin.ToUpperInvariant() switch
        {
            "Q" => 0,
            _ => throw new ArgumentException($"Unknown TON boolean output pin '{pin}'")
        };
        private static long ParseTimeLiteral(string expr)
        {
            if ( expr.StartsWith("T#", StringComparison.OrdinalIgnoreCase) )
            {
                string t = expr[2..].ToLowerInvariant();
                if ( t.EndsWith("ms") ) return TimeSpan.FromMilliseconds(double.Parse(t[..^2])).Ticks;
                if ( t.EndsWith("s") ) return TimeSpan.FromSeconds(double.Parse(t[..^1])).Ticks;
            }
            return 0;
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
            if ( _scanThread != null ) return;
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
            bool isWindows = OperatingSystem.IsWindows();
            if ( isWindows ) TimeBeginPeriod(1);
            try
            {
                long ticksPerScan = ( long )( _targetScanTime.TotalSeconds * Stopwatch.Frequency );
                long twoMsTicks = ( long )( 0.002 * Stopwatch.Frequency );
                long nextTargetTick = Stopwatch.GetTimestamp();
                long lastCycleStartTick = nextTargetTick;
                while ( !_cts.Token.IsCancellationRequested )
                {
                    long scanStartTick = Stopwatch.GetTimestamp();
                    LastCyclePeriodMs = ( scanStartTick - lastCycleStartTick ) * 1000.0 / Stopwatch.Frequency;
                    lastCycleStartTick = scanStartTick;
                    _executeScanCycle();
                    long scanEndTick = Stopwatch.GetTimestamp();
                    LastScanExecutionMs = ( scanEndTick - scanStartTick ) * 1000.0 / Stopwatch.Frequency;
                    nextTargetTick += ticksPerScan;
                    if ( scanEndTick > nextTargetTick )
                    {
                        OverrunCount++;
                        nextTargetTick = scanEndTick;
                        continue;
                    }
                    while ( nextTargetTick - Stopwatch.GetTimestamp() > twoMsTicks )
                    {
                        if ( _cts.Token.IsCancellationRequested ) return;
                        Thread.Sleep(1);
                    }
                    while ( Stopwatch.GetTimestamp() < nextTargetTick )
                    {
                        Thread.SpinWait(10);
                    }
                }
            }
            finally
            {
                if ( isWindows ) TimeEndPeriod(1);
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
