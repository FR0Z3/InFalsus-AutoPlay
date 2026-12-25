#define DEBUG
using System;
using System.Collections.Generic;

namespace InFalsusAutoPlay;

/// <summary>
/// Replaces a handful of the game's own strings by key.
///
/// The settings row is only one place where the assist-mode text appears: the enable /
/// disable confirmation dialogs and the "disabled by assist mode" label on the results
/// screen read their own keys, so renaming the borrowed row cannot reach them.  The
/// replacement therefore happens where the text is looked up, and only for keys the
/// player explicitly listed in the config - nothing is rewritten unless asked for, which
/// keeps the mod from fighting a separate localization overlay for the same keys.
/// </summary>
internal static class TextOverrides
{
	// Key ids, read from the game's own string table.
	internal const int KeyRowTitle = 1400;

	internal const int KeyDisabledLabel = 1401;

	internal const int KeyRowExplain = 1403;

	internal const int KeyEnableTitle = 1404;

	internal const int KeyDisableTitle = 1405;

	internal const int KeyEnableBody = 1409;

	internal const int KeyEnableConfirmBody = 1410;

	internal const int KeyDisableBody = 1411;

	private static readonly Dictionary<int, string> Map = new Dictionary<int, string>();

	internal static int Count => Map.Count;

	internal static string RowTitle => Get(KeyRowTitle);

	internal static string RowExplain => Get(KeyRowExplain);

	internal static string Get(int key)
	{
		return Map.TryGetValue(key, out string value) ? value : null;
	}

	/// <summary>
	/// Rebuild the table from the config.  Empty values mean "leave this key alone".
	/// Backslash-n is turned into a real newline: the game's own table decodes that escape
	/// when it loads, but a replacement returned from a lookup never passes through that
	/// step, so it has to arrive already decoded.
	/// </summary>
	internal static void Load()
	{
		Map.Clear();
		if (!Config.TextOverrides)
		{
			return;
		}
		string lang = CurrentLangTag();
		bool english = lang == "en";
		Add(KeyEnableTitle, english ? EnableTitleEn : EnableTitle);
		Add(KeyEnableBody, english ? EnableBodyEn : EnableBody);
		Add(KeyEnableConfirmBody, english ? EnableBodyEn : EnableBody);
		Add(KeyDisableTitle, english ? DisableTitleEn : DisableTitle);
		Add(KeyDisableBody, english ? DisableBodyEn : DisableBody);
		Add(KeyRowTitle, english ? RowTitleEn : RowTitleZh);
		Add(KeyRowExplain, english ? RowExplainEn : RowExplainZh);
		Add(KeyDisabledLabel, FirstNonEmpty(Config.TextDisabledLabel, english ? DisabledLabelEn : DisabledLabelZh));
	}

	/// <summary>Language tag for built-in copy: English for English locale, Chinese (preserving user's wording) otherwise.</summary>
	internal static string CurrentLangTag()
	{
		try
		{
			return Str.Strings.GetCurrentLocalization() == Str.Strings.Localization.English ? "en" : "zh";
		}
		catch { return "zh"; }
	}

	internal static string RowTitleZh => "自动演奏（辅助模式）";
	internal static string RowTitleEn => "AutoPlay (Assist Mode)";
	internal static string RowExplainZh => "激活或关闭自动演奏，\n" + "若从游戏标题界面进行更改时，\n" + "会同时影响辅助模式的开关。";
	internal static string RowExplainEn => "Toggle AutoPlay.\n" + "Changing it from the title screen\n" + "also toggles Assist Mode.";
	private static string DisabledLabelEn => "Disabled by AutoPlay and Assist Mode";
	private static string DisabledLabelZh => "被自动演奏与辅助模式禁用";
	private static string EnableTitleEn => "Enable AutoPlay and Assist Mode?";
	private static string EnableBodyEn => "This turns on AutoPlay and the game's built-in Assist Mode.\n"
		+ "Before starting a chart from Song Select or Story preparation, you will be asked to confirm AutoPlay.\n\n"
		+ "Note: results played by AutoPlay are never written to your save file and earn no particles, remnants or achievements.\n"
		+ "You can choose in the config file whether to show the results screen or return directly to song select.";
	private static string DisableTitleEn => "Turn off AutoPlay?";
	private static string DisableBodyEn => "Turning this off also turns off AutoPlay and the game's built-in Assist Mode.\n"
		+ "Card crafting, encounters and character progression return to normal.";

	private const string EnableTitle = "确定要激活自动演奏与辅助模式吗？";
	private const string EnableBody = "开启后将启用自动演奏相关功能，并同时开启游戏内置的辅助模式。\n"
		+ "在选歌界面或剧情遭遇战准备页面启动谱面游玩前，会弹出自动演奏确认框。\n\n"
		+ "<b>注意</b>：开启后，除手动演奏的成绩外，以自动演奏完成的成绩<b>均不写入存档（自动作废）</b>，"
		+ "且不获得粒子、残迹奖励或成就。\n"
		+ "你可以在配置文件中选择结束后直接返回选歌界面或显示结算页面。\n\n"
		+ "在每次点击“开始”后的确认框中，你可以选择本次以自动演奏还是手动演奏进行。";
	private const string DisableTitle = "确定要关闭自动演奏相关功能吗？";
	private const string DisableBody = "关闭后将同时停用自动演奏相关功能与游戏内置的辅助模式。\n"
		+ "卡牌制成、遭遇战与角色养成等玩法将恢复正常，被跳过的解谜内容也会自动解锁（仍需你手动完成）。\n"
		+ "你可能需要补完部分解谜并强化卡组与角色，才能正常推进剧情进度。";

	private static void Add(int key, string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		Map[key] = text.Replace("\\n", "\n");
	}

	private static string FirstNonEmpty(string configured, string fallback)
	{
		return string.IsNullOrEmpty(configured) ? fallback : configured;
	}

	/// <summary>
	/// Look a key up on the way out of the game's string lookup.  Returning the original
	/// unchanged is the default, and also what happens for every key not in the table.
	/// </summary>
	/// <summary>Per-key hit counters, so the log can show that the game really does
	/// look these up - which is what makes the row and its tooltip game-driven.</summary>
	private static readonly Dictionary<int, int> Reported = new Dictionary<int, int>();
	internal static string Apply(int key, string original)
	{
		// Hard-coded AUTOPLAY results-screen copy for a mod-driven run's results screen only
		// (Guards.RunByMod is true only for that run's results window and closes on exit).
		// Intentionally ignores Config.TextOverrides and config strings.
		if (Guards.RunByMod)
		{
			if (key == ResultHeaderText.KeyScoreLabel)
			{
				int locVal = -1;
				try { locVal = (int)Str.Strings.GetCurrentLocalization(); }
				catch { }
				return ResultHeaderText.ScoreLabelForLocalization(locVal);
			}
			if (key == ResultHeaderText.KeyResultsTitle)
			{
				int locValue = -1;
				try { locValue = (int)Str.Strings.GetCurrentLocalization(); }
				catch { }
				return ResultHeaderText.ForLocalization(locValue);
			}
			if (ResultHeaderText.TryGetBadgeLabel(key, out string badgeText))
			{
				return badgeText;
			}
		}
		if (key == KeyRowTitle || key == KeyRowExplain)
		{
			if (!Reported.TryGetValue(key, out int count) || count < 3)
			{
				Reported[key] = count + 1;
				Diagnostics.Verbose($"text override: the game looked up key {key}");
			}
		}
		// A localization overlay's Key_Display debug mode decorates lookups first (its Harmony
		// postfix runs before ours).  Leave those "#01400 ..." markers alone instead of
		// overwriting them with our configured copy.
		if (LooksDecorated(original))
		{
			return original;
		}
		if (Map.Count == 0)
		{
			return original;
		}
		return Map.TryGetValue(key, out string value) ? value : original;
	}

	private static bool LooksDecorated(string s)
	{
		if (string.IsNullOrEmpty(s) || s[0] != '#')
		{
			return false;
		}
		if (s.Length == 6)
		{
			for (int i = 1; i < 6; i++)
			{
				if (!char.IsDigit(s[i]))
				{
					return false;
				}
			}
			return true;
		}
		if (s.Length < 7 || s[6] != ' ')
		{
			return false;
		}
		for (int i = 1; i < 6; i++)
		{
			if (!char.IsDigit(s[i]))
			{
				return false;
			}
		}
		return true;
	}
}
