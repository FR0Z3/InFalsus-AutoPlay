using System;

namespace InFalsusAutoPlay;

/// <summary>
/// Pure helpers for identifying and owning the settings assist-mode row.
/// Shared by AssistRow and the offline simulation harness so row-matching rules
/// and scene ownership rules cannot drift apart.
/// </summary>
internal static class SettingsRowLogic
{
	/// <summary>
	/// Non-title rows become the independent AutoPlay switch only when enabled and
	/// settings_row are on. TitleSceneV2 always keeps the original assist-mode switch.
	/// </summary>
	internal static bool ShouldOwnIndependentRow(bool enabled, bool settingsRow, string currentScene)
	{
		return enabled && settingsRow && currentScene != "TitleSceneV2";
	}

	/// <summary>True for CHN Key_Display decoration of key 1400 ("#01400" or "#01400 ...").</summary>
	internal static bool IsDecoratedAssistKey(string text)
	{
		if (string.IsNullOrEmpty(text) || text.Length < 6) return false;
		if (text[0] != '#') return false;
		for (int i = 1; i <= 5; i++)
		{
			if (text[i] < '0' || text[i] > '9') return false;
		}
		if (text.Substring(1, 5) != "01400") return false;
		return text.Length == 6 || text[6] == ' ';
	}

	/// <summary>
	/// Recognize the assist-mode row by its rendered title, configured override,
	/// localized key 1400 text, or CHN Key_Display tag. Never matches a random other
	/// row just because the user renamed their own title.
	/// </summary>
	internal static bool IsAssistRowTitle(string text, string configuredTitle, string localizedKey1400)
	{
		if (string.IsNullOrEmpty(text)) return false;
		if (IsDecoratedAssistKey(text)) return true;
		if (text.Contains("辅助")) return true;
		if (text.IndexOf("Assist", StringComparison.OrdinalIgnoreCase) >= 0) return true;
		if (!string.IsNullOrEmpty(configuredTitle) && text == configuredTitle) return true;
		if (!string.IsNullOrEmpty(localizedKey1400) && text == localizedKey1400) return true;
		return false;
	}
}
