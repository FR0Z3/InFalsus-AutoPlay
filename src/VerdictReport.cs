#define DEBUG
using System;
using System.Text;

namespace InFalsusAutoPlay;

internal static class VerdictReport
{
	private static int[] _ordinals = Array.Empty<int>();

	private static int _ordinalRevision = -1;

	internal static void Note(Verdicts tally, Chart chart, int index, ChartNote n, byte grade, byte judged)
	{
		string value = (n.IsSky ? $"sky[{SkyOrdinal(chart, index)}]" : "floor");
		Diagnostics.Detailed($"result {value} t={n.StartMs}..{n.EndMs} type={n.Type} side={n.Side} lanes={n.LaneFirst}..{n.LaneLast} x={n.StartX:F3}->{n.EndX:F3} grade={((grade == byte.MaxValue) ? "unreadable" : Report.GradeName(grade))} judged={judged}");
	}

	internal static void Final(Verdicts tally, Chart chart)
	{
		Print(tally, chart, final: true);
	}

	internal static void Interim(Verdicts tally, Chart chart)
	{
		Print(tally, chart, final: false);
	}

	private static void Print(Verdicts tally, Chart chart, bool final)
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.Append(final ? "verdicts FINAL: " : "verdicts: ");
		stringBuilder.Append(tally.Tallied).Append('/').Append(chart.Notes.Length).Append(" tallied");
		stringBuilder.Append(" |");
		for (int i = 0; i <= 6; i++)
		{
			if (tally.ByGrade((byte)i) > 0)
			{
				stringBuilder.Append(' ').Append(Report.GradeName((byte)i)).Append('=').Append(tally.ByGrade((byte)i));
			}
		}
		stringBuilder.Append(" | unjudged=").Append(tally.Unjudged).Append(" unreadable=").Append(tally.Unreadable);
		if (tally.ByGrade(0) > 0 || tally.Unjudged > 0)
		{
			stringBuilder.Append("  <- a sky bar's tick was skipped; check that the _VD._oz hook installed");
		}
		Diagnostics.Detailed(stringBuilder.ToString());
	}

	private static int SkyOrdinal(Chart chart, int index)
	{
		if (chart.Revision != _ordinalRevision)
		{
			_ordinalRevision = chart.Revision;
			_ordinals = new int[chart.Notes.Length];
			int num = 0;
			for (int i = 0; i < chart.Notes.Length; i++)
			{
				_ordinals[i] = (chart.Notes[i].IsSky ? num++ : (-1));
			}
		}
		return (index >= 0 && index < _ordinals.Length) ? _ordinals[index] : (-1);
	}
}
