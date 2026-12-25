#define DEBUG
using System;
using System.Collections.Generic;

namespace InFalsusAutoPlay;

internal sealed class Verdicts
{
	private const double SettleMs = 80.0;

	private readonly Chart _chart;

	private readonly int[] _byGrade = new int[8];

	private readonly HashSet<long> _counted = new HashSet<long>();

	private int _cursor;

	private int _revision = -1;

	private int _lastLength = -1;

	private double _nextReportMs;

	private bool _complete;

	internal int Tallied;

	internal int Unreadable;

	internal int Unjudged;

	internal int ByGrade(byte g)
	{
		return _byGrade[g & 7];
	}

	internal Verdicts(Chart chart)
	{
		_chart = chart;
	}

	internal void Tick(double nowMs)
	{
		if (!_chart.Loaded)
		{
			return;
		}
		if (_chart.Revision != _revision)
		{
			Resync(nowMs);
		}
		int[] verdictOrder = _chart.VerdictOrder;
		while (_cursor < verdictOrder.Length && Finished(verdictOrder[_cursor], nowMs))
		{
			TallyAt(_cursor++);
		}
		if (_cursor >= verdictOrder.Length && !_complete)
		{
			_complete = true;
			VerdictReport.Final(this, _chart);
		}
		else if (nowMs >= _nextReportMs)
		{
			_nextReportMs = nowMs + 10000.0;
			if (!Config.DryRun && (Unjudged > 0 || Unreadable > 0 || _byGrade[1] > 0))
			{
				VerdictReport.Interim(this, _chart);
			}
		}
	}

	private bool Finished(int index, double nowMs)
	{
		return (double)_chart.Notes[index].EndMs + 80.0 <= nowMs;
	}

	private void TallyAt(int position)
	{
		int num = _chart.VerdictOrder[position];
		ChartNote n = _chart.Notes[num];
		if (!_counted.Add(n.NoteId))
		{
			return;
		}
		if (!_chart.TryReadGroup(n.NoteId, out var grade, out var judged))
		{
			grade = byte.MaxValue;
		}
		Tallied++;
		if (grade == byte.MaxValue)
		{
			Unreadable++;
		}
		else
		{
			_byGrade[grade & 7]++;
			if (judged == 0)
			{
				Unjudged++;
			}
		}
		if (Config.PerNoteLog)
		{
			VerdictReport.Note(this, _chart, num, n, grade, judged);
		}
	}

	private void Resync(double nowMs)
	{
		_revision = _chart.Revision;
		int[] verdictOrder = _chart.VerdictOrder;
		if (verdictOrder.Length != _lastLength)
		{
			_complete = false;
		}
		_lastLength = verdictOrder.Length;
		if (Tallied > verdictOrder.Length)
		{
			Diagnostics.Warn($"chart now has {verdictOrder.Length} notes but {Tallied} were already " + "tallied; restarting the tally");
			Clear();
		}
		int num = 0;
		while (num < verdictOrder.Length && Finished(verdictOrder[num], nowMs))
		{
			TallyAt(num++);
		}
		_cursor = num;
	}

	private void Clear()
	{
		Tallied = 0;
		Unreadable = 0;
		Unjudged = 0;
		_complete = false;
		_counted.Clear();
		Array.Clear(_byGrade, 0, _byGrade.Length);
	}
}
