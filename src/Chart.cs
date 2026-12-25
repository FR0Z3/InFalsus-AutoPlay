#define DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace InFalsusAutoPlay;

internal sealed class Chart
{
	internal ChartNote[] Notes = Array.Empty<ChartNote>();

	internal int[] VerdictOrder = Array.Empty<int>();

	internal IntPtr GroupDict;

	private const int MaxAttempts = 600;

	private const int MaxReReads = 6;

	private const double ReloadGapMs = 3000.0;

	private int _reads;

	private int _attempts;

	private double _lastReadMs = double.NegativeInfinity;

	private int _publishedCount = -1;

	private bool _groupDictWarned;

	internal int SkyCount { get; private set; }

	internal int Revision { get; private set; }

	internal bool Loaded { get; private set; }

	/// <summary>
	/// Note the mod should deliberately skip when <see cref="Config.MissGuard"/> is on, so
	/// a preview cannot end in a Full Combo.  0 means "drop nothing".
	/// </summary>

	internal string Status { get; private set; } = "not loaded";

	internal bool TryLoad(IntPtr lnp, double nowMs)
	{
		if (!Memory.LooksLikeObject(lnp))
		{
			return false;
		}
		if (Loaded && !ShouldReRead(nowMs))
		{
			return true;
		}
		if (!Loaded && _attempts >= 600)
		{
			if (_attempts == 600)
			{
				Diagnostics.Warn($"chart could not be read after {600} frames; " + "autoplay will do nothing");
			}
			_attempts++;
			return false;
		}
		_attempts++;
		try
		{
			IntPtr intPtr = Memory.Ptr(lnp + Offsets.NotePlayer.ChartObject);
			IntPtr intPtr2 = (Memory.LooksLikeObject(intPtr) ? Memory.Ptr(intPtr + Offsets.ChartObject.GroupDict) : IntPtr.Zero);
			if (intPtr2 != IntPtr.Zero)
			{
				GroupDict = intPtr2;
			}
			else if (GroupDict == IntPtr.Zero && !_groupDictWarned)
			{
				_groupDictWarned = true;
				Diagnostics.Warn("_T._XC is unreadable; no grades can be read back this song");
			}
			bool flag = TryReadViaPlanes(lnp, out var notes);
			bool flag2 = TryReadViaList(lnp, out var notes2);
			_reads++;
			_lastReadMs = nowMs;
			if (flag2 & flag)
			{
				Compare(notes2, notes);
			}
			else
			{
				if (!flag2 && !flag)
				{
					Quiet("chart read found nothing");
					return false;
				}
				if (!flag)
				{
					Diagnostics.Warn("chart path B (_T._vC -> _hA._ye) read nothing; using path A");
				}
				else
				{
					Diagnostics.Warn("chart path A (LNP+0x30 List) read nothing; using path B");
				}
			}
			Publish(lnp, flag ? notes : notes2, flag);
			return true;
		}
		catch (Exception e)
		{
			Status = "read threw";
			Diagnostics.Warn("chart read failed: " + Diagnostics.Describe(e));
			return false;
		}
	}

	private bool ShouldReRead(double nowMs)
	{
		if (_reads >= 6)
		{
			return false;
		}
		if (nowMs - _lastReadMs < 3000.0)
		{
			return false;
		}
		return SkyCount == 0;
	}

	private bool TryReadViaPlanes(IntPtr lnp, out ChartNote[] notes)
	{
		notes = null;
		IntPtr intPtr = Memory.Ptr(lnp + Offsets.NotePlayer.ChartObject);
		if (!Memory.LooksLikeObject(intPtr))
		{
			return false;
		}
		IntPtr intPtr2 = Memory.Ptr(intPtr + Offsets.ChartObject.PlaneArrays);
		if (!Memory.LooksLikeObject(intPtr2))
		{
			return false;
		}
		IntPtr intPtr3 = Memory.Ptr(intPtr2 + 24);
		if (!Memory.LooksLikeObject(intPtr3))
		{
			return false;
		}
		int num = Memory.I32(intPtr3 + 24);
		if (num <= 0 || num > 256)
		{
			return false;
		}
		List<ChartNote> list = new List<ChartNote>();
		IntPtr intPtr4 = intPtr3 + 32;
		for (int i = 0; i < num; i++)
		{
			int num2 = i * 24;
			if (Memory.I32(intPtr4 + num2) < 0)
			{
				continue;
			}
			IntPtr intPtr5 = Memory.Ptr(intPtr4 + num2 + 16);
			if (!Memory.LooksLikeObject(intPtr5))
			{
				continue;
			}
			IntPtr intPtr6 = Memory.Ptr(intPtr5 + Offsets.PlaneHolder.NoteArray);
			if (!Memory.LooksLikeObject(intPtr6))
			{
				continue;
			}
			int num3 = Memory.I32(intPtr6 + 24);
			if (num3 <= 0 || num3 > 200000)
			{
				continue;
			}
			int num4 = Memory.I32(intPtr5 + Offsets.PlaneHolder.Count);
			if (num4 > 0 && num4 <= num3)
			{
				Offsets.Note.Size = FieldResolver.ElementSize(intPtr6, "Note.Size", Offsets.Note.Size);
				if (Collect(intPtr6, num4, out var notes2))
				{
					list.AddRange(notes2);
				}
			}
		}
		if (list.Count == 0)
		{
			return false;
		}
		notes = list.ToArray();
		SortByTime(notes);
		return true;
	}

	private bool TryReadViaList(IntPtr lnp, out ChartNote[] notes)
	{
		notes = null;
		IntPtr intPtr = Memory.Ptr(lnp + Offsets.NotePlayer.NoteList);
		if (!Memory.LooksLikeObject(intPtr))
		{
			return false;
		}
		IntPtr intPtr2 = Memory.Ptr(intPtr + 16);
		int num = Memory.I32(intPtr + 24);
		if (!Memory.LooksLikeObject(intPtr2) || num <= 0 || num > 200000)
		{
			return false;
		}
		if (!Collect(intPtr2, num, out notes))
		{
			return false;
		}
		SortByTime(notes);
		return true;
	}

	private static bool Collect(IntPtr array, int size, out ChartNote[] notes)
	{
		List<ChartNote> list = new List<ChartNote>(size);
		int num = 0;
		int num2 = 0;
		for (int i = 0; i < size; i++)
		{
			IntPtr intPtr = array + 32 + i * Offsets.Note.Size;
			int num3 = Memory.I32(intPtr + Offsets.Note.Side);
			if (num3 < 0 || num3 > 4)
			{
				num++;
				continue;
			}
			int num4 = Memory.I32(intPtr + Offsets.Note.StartMs);
			int num5 = Memory.I32(intPtr + Offsets.Note.EndMs);
			if (num4 < 0 || num5 < num4 || num4 > 21600000)
			{
				num2++;
			}
			else
			{
				list.Add(new ChartNote(num4, num5, Memory.I32(intPtr + Offsets.Note.LaneFirst), Memory.I32(intPtr + Offsets.Note.LaneLast), Memory.I32(intPtr + Offsets.Note.Type), num3, Memory.F32(intPtr + Offsets.Note.StartX), Memory.F32(intPtr + Offsets.Note.EndX), Memory.F32(intPtr + Offsets.Note.StartWidth), Memory.F32(intPtr + Offsets.Note.EndWidth), Memory.I32(intPtr + Offsets.Note.Flags), Memory.I64(intPtr + Offsets.Note.Id)));
			}
		}
		if (num > 0 || num2 > 0)
		{
			Diagnostics.Detailed($"  (dropped {num} bad side, {num2} bad time, of {size})");
		}
		if (list.Count == 0)
		{
			notes = null;
			return false;
		}
		notes = list.ToArray();
		return true;
	}

	private static void SortByTime(ChartNote[] notes)
	{
		Array.Sort(notes, (ChartNote a, ChartNote b) =>
		{
			int num = a.StartMs.CompareTo(b.StartMs);
			return (num != 0) ? num : a.NoteId.CompareTo(b.NoteId);
		});
	}

	private static void Compare(ChartNote[] a, ChartNote[] b)
	{
		if (a.Length != b.Length)
		{
			Diagnostics.Warn($"chart paths disagree: A={a.Length} notes, B={b.Length} notes");
			return;
		}
		for (int i = 0; i < a.Length; i++)
		{
			if (a[i].NoteId != b[i].NoteId || a[i].StartMs != b[i].StartMs || a[i].Side != b[i].Side)
			{
				Diagnostics.Warn($"chart paths disagree at [{i}]: A id={a[i].NoteId} t={a[i].StartMs} side={a[i].Side} | B id={b[i].NoteId} t={b[i].StartMs} side={b[i].Side}");
				break;
			}
		}
	}

	/// <summary>
	/// Pick the one note the miss guard drops: the first plain tap after the middle of the
	/// chart.  Plain taps only - dropping a hold or a sky note changes the run in ways
	/// that look like a bug rather than a missed note, and dropping the last note would
	/// draw the eye to it.
	/// </summary>
	private void Publish(IntPtr lnp, ChartNote[] notes, bool viaPlanes)
	{
		int[] array = new int[notes.Length];
		int num = 0;
		for (int i = 0; i < notes.Length; i++)
		{
			array[i] = i;
			if (notes[i].IsSky)
			{
				num++;
			}
		}
		Array.Sort(array, (int a, int b) =>
		{
			int num2 = notes[a].EndMs.CompareTo(notes[b].EndMs);
			return (num2 != 0) ? num2 : notes[a].StartMs.CompareTo(notes[b].StartMs);
		});
		Notes = notes;
		VerdictOrder = array;
		SkyCount = num;
		Loaded = true;
		Revision++;
		string value = (viaPlanes ? "B: _T._vC -> _hA._ye" : "A: LNP+0x30 List");
		Status = $"{notes.Length} notes, {num} sky, {(double)notes[0].StartMs / 1000.0:F1}s..{(double)notes[notes.Length - 1].StartMs / 1000.0:F1}s via {value}";
		Diagnostics.Info("chart loaded: " + Status);
		if (notes.Length != _publishedCount)
		{
			_publishedCount = notes.Length;
			ChartProbe.DumpPlanes(lnp, viaPlanes);
			Describe(notes);
		}
	}

	[Conditional("DEBUG")]
	private void Quiet(string why)
	{
		if (!(Status == why))
		{
			Status = why;
			Diagnostics.Detailed(why);
		}
	}

	internal bool TryReadGroup(long noteId, out byte grade, out byte judged)
	{
		grade = 0;
		judged = 0;
		IntPtr groupDict = GroupDict;
		if (!Memory.LooksLikeObject(groupDict))
		{
			return false;
		}
		IntPtr intPtr = Memory.Ptr(groupDict + 24);
		if (!Memory.LooksLikeObject(intPtr))
		{
			return false;
		}
		int num = Memory.I32(intPtr + 24);
		if (num <= 0 || num > 16384)
		{
			return false;
		}
		IntPtr intPtr2 = intPtr + 32;
		for (int i = 0; i < num; i++)
		{
			IntPtr intPtr3 = intPtr2 + i * 32;
			if (Memory.I32(intPtr3) >= 0 && Memory.I64(intPtr3 + 8) == noteId)
			{
				IntPtr intPtr4 = intPtr3 + 16;
				IntPtr intPtr5 = Memory.Ptr(intPtr4 + 0);
				if (!Memory.LooksLikeObject(intPtr5))
				{
					return false;
				}
				Offsets.Judgement.Size = FieldResolver.ElementSize(intPtr5, "Judgement.Size", Offsets.Judgement.Size);
				int num2 = Memory.I32(intPtr5 + 24);
				int num3 = Memory.I32(intPtr4 + 8);
				if (num2 <= 0 || num2 > 65536 || num3 < 0 || num3 >= num2)
				{
					return false;
				}
				IntPtr intPtr6 = intPtr5 + 32 + num3 * Offsets.Judgement.Size;
				grade = Memory.U8(intPtr6 + Offsets.Judgement.Grade);
				judged = Memory.U8(intPtr6 + Offsets.Judgement.Judged);
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// Overwrite the grade the game stored for a note.  Used by the judgement guard: a
	/// note that was not judged EXACT is re-graded as a miss, so the run cannot look clean.
	/// </summary>
	internal bool TryForceGrade(long noteId, byte grade)
	{
		IntPtr groupDict = GroupDict;
		if (!Memory.LooksLikeObject(groupDict))
		{
			return false;
		}
		IntPtr intPtr = Memory.Ptr(groupDict + 24);
		if (!Memory.LooksLikeObject(intPtr))
		{
			return false;
		}
		int num = Memory.I32(intPtr + 24);
		if (num <= 0 || num > 16384)
		{
			return false;
		}
		IntPtr intPtr2 = intPtr + 32;
		for (int i = 0; i < num; i++)
		{
			IntPtr intPtr3 = intPtr2 + i * 32;
			if (Memory.I32(intPtr3) >= 0 && Memory.I64(intPtr3 + 8) == noteId)
			{
				IntPtr intPtr4 = intPtr3 + 16;
				IntPtr intPtr5 = Memory.Ptr(intPtr4 + 0);
				if (!Memory.LooksLikeObject(intPtr5))
				{
					return false;
				}
				int num2 = Memory.I32(intPtr5 + 24);
				int num3 = Memory.I32(intPtr4 + 8);
				if (num2 <= 0 || num2 > 65536 || num3 < 0 || num3 >= num2)
				{
					return false;
				}
				IntPtr intPtr6 = intPtr5 + 32 + num3 * Offsets.Judgement.Size;
				Memory.SetU8(intPtr6 + Offsets.Judgement.Grade, grade);
				return true;
			}
		}
		return false;
	}

	private static void Describe(ChartNote[] notes)
	{
		int[] array = new int[8];
		int[] array2 = new int[8];
		for (int i = 0; i < notes.Length; i++)
		{
			ChartNote chartNote = notes[i];
			if (chartNote.Side >= 0 && chartNote.Side < array.Length)
			{
				array[chartNote.Side]++;
			}
			if (chartNote.Type >= 0 && chartNote.Type < array2.Length)
			{
				array2[chartNote.Type]++;
			}
		}
		StringBuilder stringBuilder = new StringBuilder($"chart: {notes.Length} notes | sides");
		for (int j = 0; j < array.Length; j++)
		{
			if (array[j] > 0)
			{
				stringBuilder.Append(' ').Append(j).Append('=').Append(array[j]);
			}
		}
		stringBuilder.Append(" | types");
		for (int k = 0; k < array2.Length; k++)
		{
			if (array2[k] > 0)
			{
				stringBuilder.Append(' ').Append(k).Append('=').Append(array2[k]);
			}
		}
		stringBuilder.Append(" | ");
		stringBuilder.Append((notes[0].StartMs / 1000.0).ToString("F1"));
		stringBuilder.Append("s..");
		stringBuilder.Append((notes[notes.Length - 1].StartMs / 1000.0).ToString("F1"));
		stringBuilder.Append('s');
		Diagnostics.Detailed(stringBuilder.ToString());
		for (int l = 0; l < notes.Length && l < 5; l++)
		{
			ChartNote chartNote2 = notes[l];
			Diagnostics.Verbose($"  note[{l}] t={chartNote2.StartMs} end={chartNote2.EndMs} side={chartNote2.Side} type={chartNote2.Type} lanes={chartNote2.LaneFirst}..{chartNote2.LaneLast} x={chartNote2.StartX:F3}->{chartNote2.EndX:F3}");
		}
	}

	/// <summary>
	/// Write every note the mod saw to a CSV beside the plugin, so the grid can be
	/// inspected offline.  Diagnostic only: the point is to answer questions like
	/// "does this chart contain notes that cannot be hit EXACT?" without guessing.
	/// </summary>
}
