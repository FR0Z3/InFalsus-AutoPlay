using System;
using UnityEngine;

namespace InFalsusAutoPlay;

/// <summary>
/// Per-frame driver.  Replaces the MelonMod's <c>OnUpdate</c> / <c>OnLateUpdate</c>
/// callbacks: BepInEx plugins have no update pump of their own, so a component is
/// injected through the chainloader's manager object.
/// </summary>
public sealed class AutoPlayBehaviour : MonoBehaviour
{
	private const float ConfigCheckSeconds = 1f;

	private float _nextReport;

	private float _nextConfigCheck;
	/// <summary>How often the settings row is re-checked, in frames (~12x/s at 60fps).</summary>
	private const int ReassertEveryNFrames = 5;

	private int Frame;

	/// <summary>
	/// Clock reading at the last heartbeat.  The chart object survives the run, so
	/// <c>Chart.Loaded</c> alone stops being a useful "is it running" answer once the song
	/// ends - the chart time freezes and the same line would repeat forever.
	/// </summary>
	private double _lastReportedMs = double.NaN;

	public AutoPlayBehaviour(IntPtr pointer)
		: base(pointer)
	{
	}

	public void Update()
	{
		long start = Cost.Now();
		try
		{
			PlayPrompt.Tick();
			_nextConfigCheck += Time.unscaledDeltaTime;
			if (_nextConfigCheck >= ConfigCheckSeconds)
			{
				_nextConfigCheck = 0f;
				// Editing the file mid-chart changes nothing: the values in force were read
				// when the chart started.  Say so rather than leaving the player to wonder
				// why the edit had no effect.
				ConfigFile.WatchForChange();
			}
			_nextReport += Time.unscaledDeltaTime;
			if (_nextReport >= Config.ReportSeconds)
			{
				_nextReport = 0f;
				// The heartbeat is only worth a line while a chart is actually running.  Outside
				// one it says nothing and repeats forever, which is how the log fills up in the
				// menus.  Chart.Publish already reports the moment a chart loads.
				Chart chart = Song.Current.Chart;
				if (!chart.Loaded)
				{
					_lastReportedMs = double.NaN;
					Cost.Reset();
				}
				else
				{
					double nowMs = Song.Current.NowMs;
					if (!double.IsNaN(_lastReportedMs) && nowMs == _lastReportedMs)
					{
						// The clock stopped: the run is over but the chart object is still around.
						Cost.Reset();
					}
					else
					{
						_lastReportedMs = nowMs;
						// Nothing here is worth a line while the mod is not the one playing:
						// the counters would all read zero and just fill the log.
						if (Config.Autoplay && !PlayPrompt.RunManually)
						{
							Diagnostics.Detailed(Report.Line());
							Diagnostics.Detailed(Cost.Line());
						}
						Cost.Reset();
					}
				}
			}
		}
		catch (Exception e)
		{
			Diagnostics.Error("update failed: " + Diagnostics.Describe(e));
		}
		Cost.Update(start);
	}

	public void LateUpdate()
	{
		long start = Cost.Now();
		try
		{
			// The settings page is a menu: checking whether its row is up every frame costs
			// an interop call and a wrapper allocation for a state that changes on click.
			Frame = (Frame + 1) % ReassertEveryNFrames;
			if (Frame == 0)
			{
				AssistRow.Reassert();
				AssistRow.ReassertPanel();
			}
			// LateUpdate runs after all GameScene / Track Update and mouse input callbacks:
			// drive the demo cursor last so rendering always shows our position.
			if (Hooks.Writing)
			{
				Song.Current.Sky.StepPlan(Song.Current.Chart, Song.Current.NowMs);
				Song.Current.Sky.DriveFrame(Hooks.ActiveTrackPtr);
				AutoWatermark.OnFrame(true, Hooks.ActiveTrackPtr);
			}
			else
			{
				AutoWatermark.OnFrame(false, IntPtr.Zero);
			}
		}
		catch (Exception e)
		{
			Diagnostics.Error("late update failed: " + Diagnostics.Describe(e));
		}
		Cost.Late(start);
	}
}
