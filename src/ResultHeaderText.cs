namespace InFalsusAutoPlay;

/// <summary>
/// Pure helpers for the hard-coded AUTOPLAY results-screen overrides.
/// Applied only while Guards.RunByMod is true (a results screen belonging to a run
/// played by this mod). Never touches GameResultV4 data or save storage - display only.
/// </summary>
internal static class ResultHeaderText
{
	/// <summary>TopBar_DiveResults ("顶栏 313").</summary>
	public const int KeyResultsTitle = 313;
	public const int KeyScoreLabel = 458;

	// Clear / Full Link (FC) / Perfect Dive (AP) uppercase label keys observed in CHN dumps
	// on ResultsScene child objects named Clear / FullLink / PerfectDive:
	public const int KeyDiveClearedUpper = 301;
	public const int KeyFullLinkUpper = 302;
	public const int KeyPerfectDiveUpper = 303;

	public const string ScoreDisplayText = "AUTO-PLAY-ED";

	/// <summary>
	/// Hard-coded localization mapping for key 313 by Str.Strings.Localization int value:
	/// 1 = English -> "AUTOPLAY RESULT", 4 = ChineseTC -> "自動演奏結果", others (5 = ChineseSC) -> "自动演奏结果".
	/// </summary>
	/// <summary>
	/// Hard-coded score label for key 458 by Str.Strings.Localization int value:
	/// 1 = English -> "SCORE\n(REF-ONLY)", 4 = ChineseTC -> "得分(僅參考)", others -> "得分(仅参考)".
	/// </summary>
	internal static string ScoreLabelForLocalization(int localizationValue)
	{
		if (localizationValue == 1) return "SCORE\n(REF-ONLY)";
		if (localizationValue == 4) return "得分(僅參考)";
		return "得分(仅参考)";
	}
	internal static string ForLocalization(int localizationValue)
	{
		if (localizationValue == 1) return "AUTOPLAY RESULT";
		if (localizationValue == 4) return "自動演奏結果";
		return "自动演奏结果";
	}

	/// <summary>
	/// Hard-coded label text for Clear (301), FullLink/FC (302), PerfectDive/AP (303).
	/// Keeps Clear / FC / AP recognizable while tagging AUTOPLAY ownership; short enough
	/// not to overflow the badge slot. English for all locales (badge labels are uppercase
	/// English words in this game: DIVE CLEARED / FULL LINK / PERFECT DIVE).
	/// </summary>
	internal static bool TryGetBadgeLabel(int key, out string replacement)
	{
		switch (key)
		{
			case KeyDiveClearedUpper:
				replacement = "AUTO-CLEAR";
				return true;
			case KeyFullLinkUpper:
				replacement = "AUTO-FULLCOMBO";
				return true;
			case KeyPerfectDiveUpper:
				replacement = "AUTO-PERFECT";
				return true;
			default:
				replacement = null;
				return false;
		}
	}

	/// <summary>
	/// Recognize the main score readout on ResultsScene: text containing digit-group
	/// separators (' or ’ or ,) and at least 6 digits (ignoring any rich-text tags),
	/// e.g. "100'001'862". Ordinary integer counters like "1862" or "166193" are excluded.
	/// </summary>
	internal static bool LooksLikeMainScore(string text)
	{
		if (string.IsNullOrEmpty(text)) return false;
		bool hasSeparator = false;
		int digits = 0;
		foreach (char c in text)
		{
			if (c == '\'' || c == '’' || c == ',') { hasSeparator = true; continue; }
			if (c < '0' || c > '9') return false;
			digits++;
		}
		return hasSeparator && digits >= 6 && digits <= 12;
	}

	internal static string StripRichText(string text)
	{
		if (string.IsNullOrEmpty(text)) return text;
		var sb = new System.Text.StringBuilder(text.Length);
		bool inTag = false;
		foreach (char c in text)
		{
			if (c == '<') { inTag = true; continue; }
			if (c == '>') { inTag = false; continue; }
			if (!inTag) sb.Append(c);
		}
		return sb.ToString();
	}
}
