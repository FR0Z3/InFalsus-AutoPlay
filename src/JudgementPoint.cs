#define DEBUG
using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;

namespace InFalsusAutoPlay;

internal static class JudgementPoint
{
	private static readonly int[] Parts = new int[4]
	{
		Offsets.Track.SkyCursor,
		Offsets.Track.SkyCursorRenderer,
		Offsets.Track.SkyGhostCursor,
		Offsets.Track.CursorExtras
	};

	private static long _suppressed;

	private static long _rescues;

	private static int _lastShape = -1;

	private static int _failures;

	private static bool _partsAreHidden;

	private static bool ShouldHide => Hooks.Writing;

	internal static long Suppressed => _suppressed;

	internal static long Rescues => _rescues;

	internal static void SuppressAt(IntPtr track)
	{
		if (!ShouldHide || !Memory.LooksLikeObject(track))
		{
			return;
		}
		int num = 0;
		List<IntPtr> list = new List<IntPtr>(Parts.Length);
		int[] parts = Parts;
		foreach (int num2 in parts)
		{
			IntPtr intPtr = Memory.Ptr(track + num2);
			if (!Memory.LooksLikeObject(intPtr))
			{
				continue;
			}
			GameObject gameObject;
			try
			{
				gameObject = new Component(intPtr).gameObject;
			}
			catch (Exception e)
			{
				NoteFailure(e);
				continue;
			}
			if ((UnityEngine.Object)(object)gameObject == (UnityEngine.Object)null)
			{
				continue;
			}
			IntPtr pointer = ((Il2CppObjectBase)gameObject).Pointer;
			if (!list.Contains(pointer))
			{
				list.Add(pointer);
				if (gameObject.activeSelf)
				{
					gameObject.SetActive(false);
				}
				num++;
			}
		}
		_suppressed++;
		if (num > 0)
		{
			_partsAreHidden = true;
		}
		if (num != _lastShape)
		{
			_lastShape = num;
			Diagnostics.Detailed($"sky judgement point: {num}/{Parts.Length} objects " + "deactivated at Track.OnEnable");
		}
	}

	private static void Restore(IntPtr track)
	{
		if (!_partsAreHidden)
		{
			return;
		}
		_partsAreHidden = false;
		int num = 0;
		int[] parts = Parts;
		foreach (int num2 in parts)
		{
			if (num2 == Offsets.Track.SkyGhostCursor)
			{
				continue;
			}
			IntPtr intPtr = Memory.Ptr(track + num2);
			if (!Memory.LooksLikeObject(intPtr))
			{
				continue;
			}
			try
			{
				GameObject gameObject = new Component(intPtr).gameObject;
				if (!((UnityEngine.Object)(object)gameObject == (UnityEngine.Object)null) && !gameObject.activeSelf)
				{
					gameObject.SetActive(true);
					num++;
				}
			}
			catch (Exception e)
			{
				NoteFailure(e);
			}
		}
		Diagnostics.Detailed($"sky judgement point: {num} object(s) restored " + "(the mod is no longer driving the sky plane)");
	}

	internal static void KeepOff(IntPtr track)
	{
		if (!Memory.LooksLikeObject(track))
		{
			return;
		}
		if (!ShouldHide)
		{
			Restore(track);
			return;
		}
		IntPtr intPtr = Memory.Ptr(track + Offsets.Track.Engine);
		if (!Memory.LooksLikeObject(intPtr))
		{
			return;
		}
		float num = Memory.F32(intPtr + Offsets.Engine.CursorRaw);
		if (num >= 0f && num <= 1f)
		{
			return;
		}
		float v = ((num < 0f) ? 0f : 1f);
		Memory.WriteF32(intPtr + Offsets.Engine.CursorRaw, v);
		Memory.WriteF32(intPtr + Offsets.Engine.CursorClamped, v);
		IntPtr intPtr2 = Memory.Ptr(track + Offsets.Track.SkyGhostCursor);
		if (!Memory.LooksLikeObject(intPtr2))
		{
			return;
		}
		try
		{
			GameObject gameObject = new Component(intPtr2).gameObject;
			if ((UnityEngine.Object)(object)gameObject != (UnityEngine.Object)null && gameObject.activeSelf)
			{
				gameObject.SetActive(false);
				_rescues++;
			}
		}
		catch (Exception e)
		{
			NoteFailure(e);
		}
	}

	internal static void NoteFailure(Exception e)
	{
		_failures++;
		if (_failures <= 3)
		{
			Diagnostics.Warn($"the sky judgement point could not be hidden ({_failures}): " + Diagnostics.Describe(e));
		}
	}

	internal static void Reset()
	{
		_lastShape = -1;
		_failures = 0;
	}
}
