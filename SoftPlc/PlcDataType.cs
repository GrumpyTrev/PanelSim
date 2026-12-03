using System.Runtime.InteropServices;

namespace SoftPlc
{
	public enum PlcDataType : byte { Bool, Time }

	/// <summary>
	/// Represents a value in a PLC (Programmable Logic Controller) system, which can store data of different types such as
	/// boolean or time.
	/// </summary>
	/// <remarks>The PlcValue struct is a type-safe representation of a PLC value, supporting multiple
	/// data types. Use the provided factory methods, such as FromBool(bool) and FromTime(TimeSpan), to create instances. 
	/// The type of the value is indicated by the Type property, which must be checked before accessing the value.</remarks>
	[StructLayout( LayoutKind.Explicit )]
	public readonly struct PlcValue
	{
		[FieldOffset( 0 )] public readonly PlcDataType Type;
		[FieldOffset( 8 )] public readonly bool BoolVal;
		[FieldOffset( 8 )] public readonly long TimeTicks; // Stores TimeSpan.Ticks

		private PlcValue( PlcDataType type, bool b = false, long t = 0 )
		{
			Type = type;
			BoolVal = b;
			TimeTicks = t;
		}

		public static PlcValue FromBool( bool v ) => new( PlcDataType.Bool, b: v );

		public static PlcValue FromTime( TimeSpan v ) => new( PlcDataType.Time, t: v.Ticks );

		public bool AsBool() => Type switch
		{
			PlcDataType.Bool => BoolVal,
			_ => TimeTicks != 0
		};

		public long AsTicks() => Type == PlcDataType.Time ? TimeTicks : 0;

		public override string ToString() => Type switch
		{
			PlcDataType.Bool => BoolVal.ToString(),
			PlcDataType.Time => TimeSpan.FromTicks( TimeTicks ).ToString(),
			_ => "Unknown"
		};
	}
}
