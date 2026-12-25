#define DEBUG
namespace InFalsusAutoPlay;

internal static class Report
{
	private static string _lastTrace = "";

	internal static string Line()
	{
		Song current = Song.Current;
		return $"chart: {current.Chart.Status} | lanes: t={((current.NowMs < 0.0) ? "n/a" : $"{current.NowMs:F0}ms")} {Lanes(current)} | sky: skyPins={current.Bar.Pins} aims={current.Sky.Aims} cursor={((current.Sky.LastAim < 0f) ? "n/a" : current.Sky.LastAim.ToString("F3"))} | {Verdicts(current)} | judgementPoint={JudgementPoint.Suppressed} ghostRescues={JudgementPoint.Rescues} | {Row()} | resultsSkipped={ResultsSkip.Skips} | prompts={PlayPrompt.Prompts} manual={PlayPrompt.RunManually} guard={JudgementGuard.Converted} | hooks: skyJudgements={Hooks.SkyJudgements} trackEnables={Hooks.TrackEnables}";
	}

	private static string Lanes(Song song)
	{
		ChartNote[] notes = song.Chart.Notes;
		int cursor = song.Floor.Cursor;
		string value = ((cursor < notes.Length) ? $"{notes[cursor].StartMs}ms" : "end");
		return $"next={value} ticks={song.Floor.Ticks} presses={song.Floor.Presses} late={song.Floor.Late}";
	}

	private static string Verdicts(Song song)
	{
		int num = song.Chart.Notes.Length;
		return (num == 0) ? "verdicts=n/a" : $"verdicts={song.Verdicts.Tallied}/{num} bad={song.Verdicts.Unjudged + song.Verdicts.Unreadable}";
	}

	private static string Row()
	{
		AssistRow current = AssistRow.Current;
		if (current != null)
		{
			return $"autoRow=taken on={(Config.Autoplay ? 1 : 0)} syncs={current.Syncs} presses={current.Presses}";
		}
		return "autoRow=idle";
	}

	internal static void DryRunTrace()
	{
		Song current = Song.Current;
		string text = $"t={current.NowMs:F0}ms next={current.Floor.Cursor}/{current.Chart.Notes.Length} hold=[{current.Floor.ScheduleText()}]";
		if (!(text == _lastTrace))
		{
			_lastTrace = text;
			Diagnostics.Detailed(text);
		}
	}

	internal static string GradeName(byte g)
	{
		return g switch
		{
			0 => "None", 
			1 => "Miss", 
			2 => "FarEarly", 
			3 => "FarLate", 
			4 => "NearEarly", 
			5 => "NearLate", 
			6 => "Perfect", 
			_ => $"#{g}", 
		};
	}
}
