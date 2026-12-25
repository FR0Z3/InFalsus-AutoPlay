#define DEBUG
using System;
using System.Collections.Generic;

namespace InFalsusAutoPlay;

internal sealed class Floor
{
	private const double CatchUpMs = 120.0;

	private const double NotHeld = -1.0;

	private readonly Chart _chart;

	private readonly double[] _releaseAtMs = new double[6];

	private bool _inherited;

	private bool _clearAll;

	private readonly HashSet<long> _pressed = new HashSet<long>();

	private int _next;

	private int _revision = -1;

	internal long Ticks;

	internal long Presses;

	internal long Late;


	internal int Cursor => _next;

	internal bool HoldsAny
	{
		get
		{
			if (_inherited)
			{
				return true;
			}
			for (int i = 0; i < _releaseAtMs.Length; i++)
			{
				if (_releaseAtMs[i] != -1.0)
				{
					return true;
				}
			}
			return false;
		}
	}

	internal Floor(Chart chart, Floor previous)
	{
		_chart = chart;
		_inherited = previous?.HoldsAny ?? false;
		ClearLanes();
	}

	internal void ClearLanes()
	{
		for (int i = 0; i < _releaseAtMs.Length; i++)
		{
			_releaseAtMs[i] = -1.0;
		}
		_clearAll = true;
	}

	internal void LetGo(IntPtr lanes, double tickSeconds)
	{
		if (HoldsAny)
		{
			Diagnostics.Detailed($"floor lanes let go at {tickSeconds:F1}s - the mod is not playing them " + "any more");
			ClearLanes();
			Release(lanes, tickSeconds, double.PositiveInfinity);
		}
	}

	internal void Tick(IntPtr lanes, double tickSeconds, double nowMs)
	{
		Ticks++;
		if (_chart.Revision != _revision)
		{
			Resync(nowMs);
		}
		Release(lanes, tickSeconds, nowMs);
		if (_chart.Loaded)
		{
			Press(lanes, tickSeconds, nowMs);
		}
	}

	private unsafe void Press(IntPtr lanes, double tickSeconds, double nowMs)
	{
		ChartNote[] notes = _chart.Notes;
		uint num = 0u;
		while (_next < notes.Length && (double)notes[_next].StartMs <= nowMs + 8.0)
		{
			ChartNote chartNote = notes[_next];
			if (chartNote.Side < 1 || chartNote.Side > 3)
			{
				_next++;
				continue;
			}
			if (_pressed.Contains(chartNote.NoteId))
			{
				_next++;
				continue;
			}
			if (nowMs - (double)chartNote.StartMs > 120.0)
			{
				_next++;
				Late++;
				if (Late <= 5)
				{
					Diagnostics.Warn($"note at {chartNote.StartMs}ms was {nowMs - (double)chartNote.StartMs:F0}ms late; skipped");
				}
				continue;
			}
			int num2 = Math.Max(0, chartNote.LaneFirst);
			int num3 = Math.Min(5, chartNote.LaneLast);
			if (num3 < num2)
			{
				_next++;
				continue;
			}
			uint num4 = (uint)(1 << num2);
			if ((num & num4) != 0)
			{
				break;
			}
			num |= num4;
			_next++;
			_pressed.Add(chartNote.NoteId);
			if (!Config.DryRun)
			{
				IntPtr intPtr = Memory.Lane(lanes, num2);
				*(sbyte*)(void*)(intPtr + Offsets.InputLane.PressEdge) = 1;
				*(sbyte*)(void*)(intPtr + Offsets.InputLane.Held) = 1;
				*(double*)(void*)(intPtr + Offsets.InputLane.LastInput) = tickSeconds;
			}
			_releaseAtMs[num2] = Math.Max(_releaseAtMs[num2], chartNote.IsHold ? ((double)chartNote.EndMs + 40.0) : ((double)chartNote.StartMs + 50.0));
			Presses++;
		}
	}

	private unsafe void Release(IntPtr lanes, double tickSeconds, double nowMs)
	{
		bool clearAll = _clearAll;
		_clearAll = false;
		if (clearAll)
		{
			_inherited = false;
		}
		for (int i = 0; i < 6; i++)
		{
			if (clearAll || Expired(i, nowMs))
			{
				_releaseAtMs[i] = -1.0;
			}
			if (!Config.DryRun)
			{
				IntPtr intPtr = Memory.Lane(lanes, i);
				*(sbyte*)(void*)(intPtr + Offsets.InputLane.PressEdge) = 0;
				*(sbyte*)(void*)(intPtr + Offsets.InputLane.Consumed) = 0;
				if (_releaseAtMs[i] == -1.0)
				{
					*(sbyte*)(void*)(intPtr + Offsets.InputLane.Held) = 0;
					*(double*)(void*)(intPtr + Offsets.InputLane.LastInput) = 0.0;
				}
				else
				{
					*(sbyte*)(void*)(intPtr + Offsets.InputLane.Held) = 1;
					*(double*)(void*)(intPtr + Offsets.InputLane.LastInput) = tickSeconds;
				}
			}
		}
	}

	private bool Expired(int lane, double nowMs)
	{
		return _releaseAtMs[lane] != -1.0 && nowMs >= _releaseAtMs[lane];
	}

	private void Resync(double nowMs)
	{
		_revision = _chart.Revision;
		ChartNote[] notes = _chart.Notes;
		int i;
		for (i = 0; i < notes.Length && (double)notes[i].StartMs + 120.0 <= nowMs; i++)
		{
		}
		_next = i;
	}

	internal string ScheduleText()
	{
		char[] array = new char[_releaseAtMs.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = ((_releaseAtMs[i] != -1.0) ? 'X' : '.');
		}
		return new string(array);
	}
}
