using System;
using System.Diagnostics;

namespace InFalsusAutoPlay;

/// <summary>
/// Per-frame cost accounting for the code this mod runs.
///
/// Added because a frame-rate drop was reported while the mod was active: without numbers
/// there is no way to tell "the mod is doing too much each frame" apart from "something
/// else is".  Only the mod's own entry points are timed - anything the game does before or
/// after them is invisible here, which is the point.
/// </summary>
internal static class Cost
{
	private static long _updateSum;

	private static long _updateCalls;

	private static long _updatePeak;

	private static long _lateSum;

	private static long _lateCalls;

	private static long _latePeak;

	private static long _tickSum;

	private static long _tickCalls;

	private static long _tickPeak;

	internal static long Now()
	{
		return Stopwatch.GetTimestamp();
	}

	internal static void Update(long start)
	{
		Add(ref _updateSum, ref _updateCalls, ref _updatePeak, start);
	}

	internal static void Late(long start)
	{
		Add(ref _lateSum, ref _lateCalls, ref _latePeak, start);
	}

	internal static void GameTick(long start)
	{
		Add(ref _tickSum, ref _tickCalls, ref _tickPeak, start);
	}

	private static void Add(ref long sum, ref long calls, ref long peak, long start)
	{
		if (start == 0L)
		{
			return;
		}
		long num = Stopwatch.GetTimestamp() - start;
		if (num < 0)
		{
			return;
		}
		sum += num;
		calls++;
		if (num > peak)
		{
			peak = num;
		}
	}

	private static double Ms(long ticks)
	{
		return ticks * 1000.0 / Stopwatch.Frequency;
	}

	private static string Pair(long sum, long calls, long peak)
	{
		if (calls <= 0)
		{
			return "n/a";
		}
		return $"{Ms(sum) / calls:F3}/{Ms(peak):F3}ms";
	}

	/// <summary>Average / peak milliseconds per call for each timed entry point.</summary>
	internal static string Line()
	{
		return "cost: update=" + Pair(_updateSum, _updateCalls, _updatePeak)
			+ " late=" + Pair(_lateSum, _lateCalls, _latePeak)
			+ " gameTick=" + Pair(_tickSum, _tickCalls, _tickPeak)
			+ $" calls={_updateCalls + _lateCalls + _tickCalls}";
	}

	internal static void Reset()
	{
		_updateSum = 0L;
		_updateCalls = 0L;
		_updatePeak = 0L;
		_lateSum = 0L;
		_lateCalls = 0L;
		_latePeak = 0L;
		_tickSum = 0L;
		_tickCalls = 0L;
		_tickPeak = 0L;
	}
}
