#define DEBUG
namespace InFalsusAutoPlay;

/// <summary>
/// Re-grades notes that were not hit EXACT.
///
/// The miss guard used to drop one note per run, picked at load time by position.  That
/// had two problems: it fired on charts where everything else was perfect, and the
/// "no note" sentinel collided with note id 0, so switching the guard off silently ate
/// the first note of every chart.
///
/// What it does now is driven by the result instead of by position: as soon as a note has
/// been judged, a grade that is not EXACT is overwritten with Miss, so an imperfect press
/// shows up as BREAK rather than as a NEAR that keeps the combo alive.  A run that really
/// is all EXACT is left completely alone and can still be a Full Combo.
///
/// The flag is inverted relative to its name on purpose (see the config comments):
/// miss_guard=0 intercepts, miss_guard=1 leaves the judgements alone.
/// </summary>
internal static class JudgementGuard
{
	/// <summary>Notes re-graded since the current chart was published.</summary>
	internal static int Converted;

	private static int _cursor;

	/// <summary>
	/// Whether this run is one the mod played.  Set once when the chart starts, not read
	/// from the live manual flag: that flag is cleared when the run ends while the chart
	/// object is still around, which would start re-grading the finished run.
	/// </summary>
	private static bool _active;

	private static int _revision = -1;

	/// <summary>
	/// Walk the notes whose end time has passed and re-grade any that were judged but not
	/// EXACT.  The cursor makes this one pass per note per chart, so the per-frame cost is
	/// a couple of reads in the common case where nothing has finished.
	/// </summary>
	internal static void Tick(Chart chart, double nowMs)
	{
		if (chart == null || !chart.Loaded)
		{
			return;
		}
		if (chart.Revision != _revision)
		{
			_revision = chart.Revision;
			_cursor = 0;
			Converted = 0;
		}
		if (!_active)
		{
			// Either miss_guard=1, or this run is not one the mod played.
			return;
		}
		int[] order = chart.VerdictOrder;
		while (_cursor < order.Length)
		{
			ChartNote note = chart.Notes[order[_cursor]];
			if ((double)note.EndMs > nowMs)
			{
				break;
			}
			if (!chart.TryReadGroup(note.NoteId, out byte grade, out byte judged))
			{
				// The group entry vanished: nothing left to inspect for this note.
				_cursor++;
				continue;
			}
			if (judged == 0)
			{
				// Not judged yet.  A late press can still be judged after EndMs, so keep the
				// cursor here and look again next frame instead of skipping it forever.
				if ((double)note.EndMs + 250.0 > nowMs)
				{
					break;
				}
				_cursor++;
				continue;
			}
			if (grade != Grade.Perfect && grade != Grade.Miss && grade != Grade.Unreadable)
			{
				if (chart.TryForceGrade(note.NoteId, Grade.Miss))
				{
					Converted++;
					Diagnostics.Info($"missguard: {Report.GradeName(grade)} -> BREAK at {note.StartMs}ms");
				}
			}
			_cursor++;
		}
	}

	/// <summary>Start or stop following this run.  Called at chart start and when
	/// the gameplay scene is left.</summary>
	internal static void SetActive(bool on)
	{
		_active = on;
		if (!on)
		{
			_cursor = 0;
		}
	}
}
