using System;
using System.Runtime.InteropServices;

namespace InFalsusAutoPlay;

internal sealed class Sky
{
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	internal delegate void ZyFn(IntPtr self, double time, ulong deltaPacked, IntPtr methodInfo);

	private static ZyFn _zyTramp;

	private static bool _inAutoDrive;

	internal static void SetTrampoline(ZyFn tramp)
	{
		_zyTramp = tramp;
	}

	internal static void ClearTrampoline()
	{
		_zyTramp = null;
		_inAutoDrive = false;
	}

	/// <summary>
	/// Native _lD._Zy detour: keep internal state maintenance running (call original with
	/// zero delta), only neutralize external displacement so mouse movement cannot pull
	/// the demo cursor away while autoplay drives the run.
	/// </summary>
	internal static void OnZyDetour(IntPtr self, double time, ulong deltaPacked, IntPtr methodInfo)
	{
		if (_zyTramp == null) return;
		if (!_inAutoDrive && Hooks.Writing)
		{
			_zyTramp(self, time, 0UL, methodInfo);
			return;
		}
		_zyTramp(self, time, deltaPacked, methodInfo);
	}

	/// <summary>Last engine tick time passed to _BY (same clock _jD._Ny compares window ages against).</summary>
	internal static double LastEngineTimeSeconds;

	private readonly CursorMotion _motion = new CursorMotion();

	private double _lastNowMs = double.NaN;

	private float _plannedX = 0.5f;

	private IntPtr _lastTrackPtr;

	internal long Aims;

	internal long VisualDrives;

	internal float LastAim;

	internal float PlannedX => _plannedX;

	internal void ResetFrameClock()
	{
		_lastNowMs = double.NaN;
		_motion.Reset();
	}

	internal void NoteTrackInstance(IntPtr trackPtr)
	{
		if (Memory.LooksLikeObject(trackPtr)) _lastTrackPtr = trackPtr;
	}

	/// <summary>
	/// Compute the target cursor position once per frame. Called from LateUpdate (after
	/// all GameScene/Track mouse updates) using the chart clock so cursor motion scales
	/// with pause / playback rate.
	/// </summary>
	internal void StepPlan(Chart chart, double nowMs)
	{
		double dtMs = double.IsNaN(_lastNowMs) ? 16.67 : nowMs - _lastNowMs;
		if (dtMs <= 0 || dtMs > 250.0) dtMs = 16.67;
		_lastNowMs = nowMs;
		_plannedX = _motion.Plan(chart != null && chart.Loaded ? chart.Notes : null, nowMs, out _);
	}

	/// <summary>
	/// Per-frame cursor placement executed from LateUpdate so it runs AFTER mouse input
	/// and Track updates, right before rendering. Feeds native _Zy with the frame's
	/// displacement (recording real movement into the flick velocity windows), then pins
	/// cursor fields and the skyCursor transform to the exact planned position.
	/// </summary>
	internal unsafe void DriveFrame(IntPtr trackPtr)
	{
		if (trackPtr == IntPtr.Zero || !Memory.LooksLikeObject(trackPtr)) trackPtr = _lastTrackPtr;
		if (!Config.DryRun && Memory.LooksLikeObject(trackPtr)) _lastTrackPtr = trackPtr;
		else trackPtr = IntPtr.Zero;

		if (Config.DryRun) return;
		try
		{
			IntPtr engine = trackPtr != IntPtr.Zero ? Memory.Ptr(trackPtr + Offsets.Track.Engine) : IntPtr.Zero;
			if (Memory.LooksLikeObject(engine))
			{
				float cur = Memory.F32(engine + Offsets.Engine.CursorClamped);
				if (float.IsNaN(cur) || cur < -0.5f || cur > 1.5f) cur = _plannedX;
				float desired = _plannedX;
				float delta = desired - cur;

				double timeSeconds = LastEngineTimeSeconds > 0 ? LastEngineTimeSeconds : (double)Environment.TickCount64 / 1000.0;
				if (_zyTramp != null && Math.Abs(delta) > 0.00001f)
				{
					double scale = Memory.F64(engine + 0xB8);
					float inputX = delta;
					if (scale > 0.05 && scale < 100.0 && !double.IsNaN(scale))
					{
						inputX = (float)(delta / scale);
					}
					_inAutoDrive = true;
					try
					{
						_zyTramp(engine, timeSeconds, PackVector2(inputX, 0f), IntPtr.Zero);
					}
					finally
					{
						_inAutoDrive = false;
					}
				}
				VisualDrives++;

				// Pin logical cursor position to exact planned value after _Zy.
				Memory.WriteF32(engine + Offsets.Engine.CursorRaw, desired);
				Memory.WriteF32(engine + Offsets.Engine.CursorClamped, desired);
			}

			if (trackPtr != IntPtr.Zero)
			{
				var track = new ifapp.Game.Scenes.Game.Track(trackPtr);
				// The demo cursor IS the visual; ensure its transform & renderer are active
				// (JudgementPoint's Track.OnEnable hide only makes sense when cursor is hidden).
				UnityEngine.Transform sc = track.skyCursor;
				if (sc != null && !sc.gameObject.activeSelf) sc.gameObject.SetActive(true);
				track._pAA(_plannedX);
			}
		}
		catch (Exception e)
		{
			Diagnostics.Warn("sky cursor drive failed: " + Diagnostics.Describe(e));
		}
	}

	internal static ulong PackVector2(float x, float y)
	{
		uint xi = unchecked((uint)BitConverter.SingleToInt32Bits(x));
		uint yi = unchecked((uint)BitConverter.SingleToInt32Bits(y));
		return (ulong)xi | ((ulong)yi << 32);
	}

	internal void AimAt(IntPtr engine, IntPtr note)
	{
		if (!Config.DryRun && Memory.LooksLikeObject(engine) && Memory.LooksLikeNote(note) && !(Memory.F64(note + Offsets.Note.DeltaMs) > 0.0))
		{
			float num = BarGeometry.CurrentCentreX(note);
			if (!float.IsNaN(num))
			{
				LastAim = num < 0f ? 0f : (num > 1f ? 1f : num);
				Aims++;
			}
		}
	}
}
