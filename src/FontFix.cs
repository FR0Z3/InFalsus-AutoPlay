#define DEBUG
using System;

namespace InFalsusAutoPlay;

/// <summary>
/// Makes a FastText widget render Chinese.
///
/// The settings row is drawn with the "Unset" font family, and that family is a subset
/// (ShinGoPr6N, ~3.9k glyphs) which is missing exactly the characters this mod writes -
/// 动, 辅, 闭, 时 render as nothing at all rather than as a box.  The game picks the font
/// family from <c>FastText.targetLocalization</c>, so pointing that widget at a family
/// that covers the text fixes it without touching the game's fonts.
///
/// This mirrors what the CHN overlay does for its own strings; it does not modify or
/// depend on CHN, and CHN's files are untouched.
/// </summary>
internal static class FontFix
{
	private static bool _reported;

	private static bool _failed;
	/// <summary>Last localization reported, so a change is logged once.</summary>
	private static Str.Strings.Localization _lastTarget = (Str.Strings.Localization)(-1);

	/// <summary>
	/// Point the widget at the Simplified-Chinese family and rebuild its mesh, but only
	/// when it is still on the wrong family.  Callers run this from a per-frame path, and
	/// rebuilding a mesh every frame costs tens of milliseconds.
	/// </summary>
	/// <summary>
	/// The localization this widget should use.  Following the game's own choice is
	/// what makes a cold start work: the family the game is already rendering its
	/// own text with has its font set loaded.  A locale without CJK glyphs falls back
	/// to Simplified Chinese, which is the family this mod's copy is written for.
	/// </summary>
	private static Str.Strings.Localization Target()
	{
		try
		{
			// Exactly what the game is using for its own text.  That family is loaded by
			// definition, which is what makes a cold start work; a locale the game has
			// not switched to yet simply means "check again later".
			return Str.Strings.GetCurrentLocalization();
		}
		catch (Exception e)
		{
			Diagnostics.Warn("could not read the current localization: " + Diagnostics.Describe(e));
			return Str.Strings.Localization.Unset;
		}
	}

	internal static void Apply(IntPtr fastText, bool forceRebuild = false)
	{
		if (fastText == IntPtr.Zero || _failed)
		{
			return;
		}
		try
		{
			FastText.FastText fastText2 = new FastText.FastText(fastText);
			Str.Strings.Localization wanted = Target();
			if (wanted != _lastTarget)
			{
				_lastTarget = wanted;
				Diagnostics.Verbose($"font fix: the game's localization is now {wanted}");
			}

			if (wanted == Str.Strings.Localization.Unset)
			{
				// The game has not settled on a locale yet.  Leave the widget alone and let
				// the periodic re-check try again; forcing a family now is what produced the
				// cold-start blank glyphs.
				return;
			}
			if (fastText2.targetLocalization == wanted && !forceRebuild)
			{
				return;
			}
			fastText2.targetLocalization = wanted;
			// The mesh was generated with the old family; ask for it again.  Without this
			// the widget keeps showing the previous subset until something else dirties it.
			fastText2.ProcessDirtyFlags();
			if (!_reported)
			{
				_reported = true;
				Diagnostics.Verbose("font fix: moved a widget to the Simplified-Chinese family");
			}
		}
		catch (Exception e)
		{
			_failed = true;
			Diagnostics.Warn("font fix failed; text may render with missing glyphs: " + Diagnostics.Describe(e));
		}
	}
}
