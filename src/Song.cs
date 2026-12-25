#define DEBUG
using System;

namespace InFalsusAutoPlay;

internal sealed class Song
{
	private const double RewindMs = 500.0;

	private const double RestartDropMs = 1500.0;

	private readonly IntPtr _owner;

	private double _lastMs = -1.0;

	internal static Song Current { get; private set; } = new Song(IntPtr.Zero);

	internal Chart Chart { get; } = new Chart();

	internal Floor Floor { get; }

	internal Sky Sky { get; } = new Sky();

	internal SkyBar Bar { get; } = new SkyBar();

	internal Verdicts Verdicts { get; }

	internal double NowMs { get; private set; } = -1.0;

	internal Song(IntPtr owner, Floor previous = null)
	{
		_owner = owner;
		JudgementPoint.Reset();
		Floor = new Floor(Chart, previous);
		Verdicts = new Verdicts(Chart);
	}

	internal static void Observe(IntPtr lnp, double chartSeconds)
	{
		if (lnp != Current._owner)
		{
			ConfigFile.Load();
			Diagnostics.Info("chart start - " + Config.Summary());
			// Decide once per run. If this run already began (e.g. a second lnp pointer
			// inside the same chart), never re-evaluate or flip guards mid-run.
			if (!Guards.ChartRunActive)
			{
				// Latch this run's snapshot once from the prompt approval and health state.
				// Driving during the run and reward/score guards both read this snapshot.
				Guards.BeginRun(Hooks.RunApprovalAllowed);
			}
			else
			{
				Guards.KeepCurrentRun();
			}
			Current = new Song(lnp, Current.Floor);
		}
		Current.Chart.TryLoad(lnp, chartSeconds * 1000.0);
	}

	internal static void Frame(IntPtr engine, double seconds)
	{
		if (!Memory.LooksLikeObject(engine))
		{
			return;
		}
		double num = Memory.F64(engine + Offsets.Engine.ChartTime) * 1000.0;
		if (!(num <= 0.0))
		{
			double num2 = Current._lastMs - num;
			if (Current._lastMs >= 0.0 && num2 > 500.0 && IsRestart(Current.Chart, num2, num))
			{
				ConfigFile.Load();
				Diagnostics.Detailed($"song clock rewound to {num:F0}ms; restarting - {Config.Summary()}");
				// A clock rewind is a restart of the same run: keep the run's original guard
				// snapshot rather than letting it decay into an unguarded run or vice versa.
				if (!Guards.ChartRunActive)
				{
					Guards.BeginRun(Hooks.RunApprovalAllowed);
				}
				Current = new Song(Current._owner, Current.Floor);
			}
			Song current = Current;
			current._lastMs = num;
			current.NowMs = num;
			if (Hooks.Writing)
			{
				current.Play(engine, seconds, num);
			}
			else
			{
				current.LetGoLanes(engine, seconds);
			}
			current.Verdicts.Tick(num);
			if (Config.DryRun)
			{
				Report.DryRunTrace();
			}
		}
	}

	private static bool IsRestart(Chart chart, double dropMs, double nowMs)
	{
		if (dropMs > 1500.0)
		{
			return true;
		}
		if (!chart.Loaded)
		{
			return true;
		}
		double num = Math.Max(chart.Notes[0].StartMs, 500.0);
		return nowMs <= num;
	}

	internal static void LetGo(IntPtr engine, double seconds)
	{
		Current.LetGoLanes(engine, seconds);
	}

	private void LetGoLanes(IntPtr engine, double seconds)
	{
		if (Floor.HoldsAny)
		{
			IntPtr intPtr = Memory.InputLanes(engine);
			if (intPtr != IntPtr.Zero)
			{
				Floor.LetGo(intPtr, seconds);
			}
		}
	}

	private void Play(IntPtr engine, double seconds, double nowMs)
	{
		IntPtr intPtr = Memory.InputLanes(engine);
		if (intPtr != IntPtr.Zero)
		{
			Floor.Tick(intPtr, seconds, nowMs);
		}
	}
}
