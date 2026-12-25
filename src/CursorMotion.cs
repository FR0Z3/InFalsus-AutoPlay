using System;

namespace InFalsusAutoPlay;

/// <summary>
/// Pure, continuous path planner for the sky cursor's demo trajectory.
///
/// Design ("machine-precision sweep", ongeki-style flicks):
/// - Flicks sweep in their direction and flow onward toward the next target without
///   snapping back to the flick origin.
/// - Every transition is a Lerp(baseCurve(t), target, w(t)) where w goes 0 -> 1 over the
///   segment, guaranteeing zero positional discontinuities (C0 continuous) at segment
///   boundaries.
/// - Pure function of (notes, chartTimeMs): pause, seek or frame drops never drift, and
///   offline tests verify exact trajectories.
/// </summary>
internal sealed class CursorMotion
{
	internal const int FlagRightFlick = 0x400; // right (+)
	internal const int FlagLeftFlick = 0x1000; // left (-)

	private const double FlickApproachMs = 90.0;   // pre-alignment window before flick start
	private const double FlickStrokeMs = 30.0;     // sweep duration (well inside game's 50ms window)
	private const float FlickSweepDistance = 0.12f; // sweep distance in normalized [0,1] cursor units

	public float CurrentPos => _currentPos;
	private float _currentPos = 0.5f;

	public void Reset() => _currentPos = 0.5f;

	public float AdvanceNotes(ChartNote[] notes, double nowMs, double dtMs, out bool flicking) =>
		Plan(notes, nowMs, out flicking);

	public float Plan(ChartNote[] notes, double nowMs, out bool flicking)
	{
		_currentPos = Evaluate(notes, nowMs, out flicking);
		return _currentPos;
	}

	public static float Evaluate(ChartNote[] notes, double nowMs, out bool flicking)
	{
		flicking = false;
		if (notes == null || notes.Length == 0) return 0.5f;

		// 1. If a flick is currently in its stroke window (start .. start+stroke), output the sweep arc directly.
		for (int i = 0; i < notes.Length; i++)
		{
			ChartNote n = notes[i];
			if (!n.IsSky || n.Type != 4) continue;
			double rel = nowMs - n.StartMs;
			if (rel >= 0.0 && rel <= FlickStrokeMs)
			{
				flicking = true;
				return SweepPoint(n, rel);
			}
		}

		// 2. Check if we are in the pre-alignment approach window of an upcoming flick.
		for (int i = 0; i < notes.Length; i++)
		{
			ChartNote n = notes[i];
			if (!n.IsSky || n.Type != 4) continue;
			double until = n.StartMs - nowMs;
			if (until >= 0.0 && until <= FlickApproachMs)
			{
				float from = BaseCurveAt(notes, nowMs);
				float to = Clamp01(BarCentreAt(n, n.StartMs));
				float w = EaseInOutSine(Clamp01((float)(1.0 - until / FlickApproachMs)));
				return Clamp01(Lerp(from, to, w));
			}
		}

		// 3. Outside approach/stroke: normal field / inter-note curve.
		return BaseCurveAt(notes, nowMs);
	}

	/// <summary>
	/// Smooth baseline trajectory ignoring flick approach blending:
	/// active bar curve -> previous flick's peak (then glide toward next target) -> next note X.
	/// </summary>
	private static float BaseCurveAt(ChartNote[] notes, double nowMs)
	{
		ChartNote? activeBar = null;
		ChartNote? prevNote = null;
		ChartNote? nextNote = null;

		for (int i = 0; i < notes.Length; i++)
		{
			ChartNote n = notes[i];
			if (!n.IsSky) continue;
			if (n.StartMs <= nowMs)
			{
				prevNote = n;
				if (n.Type != 4 && n.EndMs - n.StartMs > 40 && n.EndMs >= nowMs)
				{
					activeBar = n;
				}
			}
			else if (nextNote == null)
			{
				nextNote = n;
			}
		}

		// If previous sky note is a flick, start from its swept peak and flow smoothly onward.
		if (prevNote.HasValue && prevNote.Value.Type == 4)
		{
			ChartNote f = prevNote.Value;
			float peak = PeakPoint(f);
			if (nextNote.HasValue)
			{
				double segStart = f.StartMs + FlickStrokeMs;
				double segEnd = nextNote.Value.StartMs;
				if (segEnd > segStart && nowMs < segEnd)
				{
					float to = Clamp01(BarCentreAt(nextNote.Value, segEnd));
					float u = EaseInOutSine(Clamp01((float)((nowMs - segStart) / (segEnd - segStart))));
					return Clamp01(Lerp(peak, to, u));
				}
				if (nextNote.HasValue) return Clamp01(nextNote.Value.StartX);
			}
			return peak;
		}

		if (activeBar.HasValue)
		{
			// If a bar is active and there is an upcoming flick outside approach window, blend early a bit
			// via next target so bar -> flick handoff is smooth too. (Handled by normal tracking.)
			return Clamp01(BarCentreAt(activeBar.Value, nowMs));
		}

		if (nextNote.HasValue)
		{
			float to = Clamp01(nextNote.Value.StartX);
			if (prevNote.HasValue && prevNote.Value.EndMs >= nowMs - 200.0)
			{
				float from = Clamp01(BarCentreAt(prevNote.Value, prevNote.Value.EndMs));
				double start = prevNote.Value.EndMs;
				double end = nextNote.Value.StartMs;
				if (end > start && nowMs < end)
				{
					float u = EaseInOutSine(Clamp01((float)((nowMs - start) / (end - start))));
					return Clamp01(Lerp(from, to, u));
				}
			}
			return to;
		}

		// No more upcoming sky notes: hold the last position (end of last bar or 0.5).
		if (prevNote.HasValue)
		{
			return Clamp01(prevNote.Value.Type == 4 ? PeakPoint(prevNote.Value) : BarCentreAt(prevNote.Value, prevNote.Value.EndMs));
		}
		return 0.5f;
	}

	private static float SweepPoint(ChartNote f, double relMs)
	{
		float basePos = Clamp01(BarCentreAt(f, f.StartMs));
		int dir = FlickDirection(f.Flags, f.StartX);
		float u = EaseOutCubic(Clamp01((float)(relMs / FlickStrokeMs)));
		return Clamp01(basePos + dir * FlickSweepDistance * u);
	}

	private static float PeakPoint(ChartNote f)
	{
		float basePos = Clamp01(BarCentreAt(f, f.StartMs));
		int dir = FlickDirection(f.Flags, f.StartX);
		return Clamp01(basePos + dir * FlickSweepDistance);
	}

	public static int FlickDirection(int flags, float startX)
	{
		bool right = (flags & FlagRightFlick) != 0;
		bool left = (flags & FlagLeftFlick) != 0;
		if (left && !right) return -1;
		if (right && !left) return 1;
		return startX >= 0.5f ? 1 : -1;
	}

	private static float BarCentreAt(ChartNote note, double nowMs)
	{
		double len = note.EndMs - note.StartMs;
		if (len <= 0.5) return note.StartX;
		double p = (nowMs - note.StartMs) / len;
		if (p < 0) p = 0;
		else if (p > 1) p = 1;
		float halfA = note.StartWidth * 0.5f;
		float halfB = note.EndWidth * 0.5f;
		float dxL = note.EndX - halfB - (note.StartX - halfA);
		float dxR = note.EndX + halfB - (note.StartX + halfA);
		float l = -halfA + note.StartX + (float)(dxL * Ease(LeftEase(note.Flags), p));
		float r = halfA + note.StartX + (float)(dxR * Ease(RightEase(note.Flags), p));
		return (l + r) * 0.5f;
	}

	private static int LeftEase(int flags) => (flags & 8) != 0 ? 1 : ((flags & 0x10) != 0 ? 2 : 0);
	private static int RightEase(int flags) => (flags & 0x40) != 0 ? 1 : ((flags & 0x80) != 0 ? 2 : 0);

	private static double Ease(int kind, double p)
	{
		return kind switch
		{
			1 => Math.Sin(p * (Math.PI / 2.0)),
			2 => 1.0 - Math.Cos(p * (Math.PI / 2.0)),
			_ => p,
		};
	}

	private static float EaseOutCubic(float t)
	{
		float inv = 1f - t;
		return 1f - inv * inv * inv;
	}

	private static float EaseInOutSine(float t) => (float)(0.5 * (1.0 - Math.Cos(Math.PI * t)));

	private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

	private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}
