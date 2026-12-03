using System.Diagnostics;

namespace SoftPlc
{
	public sealed class TimerBlock
	{
		private long _startTimestamp;
		private bool _running;
		private bool _q;
		private long _etTicks;

		public void Execute( ReadOnlySpan<PlcValue> inputs )
		{
			bool inSignal = inputs[ 0 ].AsBool();
			long ptTicks = inputs[ 1 ].AsTicks();

			if ( inSignal == true )
			{
				long now = Stopwatch.GetTimestamp();
				if ( _running == false )
				{
					_startTimestamp = now;
					_running = true;
				}

				// Convert Stopwatch hardware ticks to TimeSpan ticks (10,000,000 ticks/sec)
				long elapsedTicks = ( long )( ( now - _startTimestamp ) * ( 10_000_000.0 / Stopwatch.Frequency ) );
				if ( elapsedTicks >= ptTicks )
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

		public PlcValue GetOutput( int pinIndex ) => pinIndex switch
		{
			0 => PlcValue.FromBool( _q ),
			1 => PlcValue.FromTime( TimeSpan.FromTicks( _etTicks ) ),
			_ => default
		};
	}
}
