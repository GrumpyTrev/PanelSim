using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SoftPlc
{
	public sealed class DeterministicPlcRunner( Action executeScanCycle, TimeSpan targetScanTime ) : IDisposable
	{
		public double LastScanExecutionMs { get; private set; }

		public double LastCyclePeriodMs { get; private set; }

		public long OverrunCount { get; private set; }

		[DllImport( "winmm.dll", EntryPoint = "timeBeginPeriod" )]
		private static extern uint TimeBeginPeriod( uint uMilliseconds );

		[DllImport( "winmm.dll", EntryPoint = "timeEndPeriod" )]
		private static extern uint TimeEndPeriod( uint uMilliseconds );

		public void Start()
		{
			if ( scanThread == null )
			{
				scanThread = new Thread( RunLoop )
				{
					Name = "PLC_Deterministic_Scan",
					IsBackground = true,
					Priority = ThreadPriority.Highest
				};

				scanThread.Start();
			}
		}

		private void RunLoop()
		{
			bool isWindows = RuntimeInformation.IsOSPlatform( OSPlatform.Windows );
			if ( isWindows == true )
			{
				_ = TimeBeginPeriod( 1 );
			}

			try
			{
				long ticksPerScan = ( long )( targetScanTime.TotalSeconds * Stopwatch.Frequency );
				long twoMsTicks = ( long )( 0.002 * Stopwatch.Frequency );
				long nextTargetTick = Stopwatch.GetTimestamp();
				long lastCycleStartTick = nextTargetTick;

				while ( cts.Token.IsCancellationRequested == false )
				{
					long scanStartTick = Stopwatch.GetTimestamp();
					LastCyclePeriodMs = ( scanStartTick - lastCycleStartTick ) * 1000.0 / Stopwatch.Frequency;
					lastCycleStartTick = scanStartTick;
					executeScanCycle();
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
						Thread.Sleep( 1 );
					}

					while ( Stopwatch.GetTimestamp() < nextTargetTick )
					{
						Thread.SpinWait( 10 );
					}
				}
			}
			finally
			{
				if ( isWindows == true )
				{
					_ = TimeEndPeriod( 1 );
				}
			}
		}

		public void Stop()
		{
			cts.Cancel();
			_ = scanThread.Join( 500 );
		}

		public void Dispose()
		{
			Stop();
			cts.Dispose();
		}

		private readonly Action executeScanCycle = executeScanCycle;
		private readonly TimeSpan targetScanTime = targetScanTime;
		private readonly CancellationTokenSource cts = new();
		private Thread scanThread;
	}
}
