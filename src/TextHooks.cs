#define DEBUG
using System;
using System.Reflection;
using HarmonyLib;
using Str;

namespace InFalsusAutoPlay;

/// <summary>
/// Postfixes on <see cref="Str.Strings"/>'s two lookup overloads.
///
/// Both have to be patched: most UI uses the plain one, and the <c>out Localization</c>
/// overload is used where the caller cares which language it got.  Patching only one
/// would leave part of the text unreplaced.
///
/// The patches are attached by reflection rather than with <c>[HarmonyPatch]</c>
/// attributes: the second overload's signature contains a by-ref parameter, and
/// <c>typeof(...).MakeByRefType()</c> is not a constant expression, so the attribute form
/// cannot name it.
/// </summary>
internal static class TextHooks
{
	/// <summary>
	/// Attach both postfixes.  Nothing is replaced unless the config listed a key, so an
	/// install with no overrides leaves the game's own text untouched.
	/// </summary>
	internal static void Install()
	{
		try
		{
			Harmony harmony = new Harmony(Plugin.Guid);
			MethodInfo plain = typeof(Str.Strings).GetMethod("Get", new[] { typeof(Str.Strings.Key) });
			MethodInfo localized = typeof(Str.Strings).GetMethod("Get", new[]
			{
				typeof(Str.Strings.Key),
				typeof(Str.Strings.Localization).MakeByRefType()
			});
			HarmonyMethod after = new HarmonyMethod(typeof(TextHooks).GetMethod(
				nameof(AfterGet), BindingFlags.Static | BindingFlags.NonPublic))
			{
				// Run last so an override wins over any other mod translating the same key.
				priority = Priority.Last
			};
			HarmonyMethod afterLocalized = new HarmonyMethod(typeof(TextHooks).GetMethod(
				nameof(AfterGetLocalized), BindingFlags.Static | BindingFlags.NonPublic))
			{
				priority = Priority.Last
			};
			bool any = false;
			if (plain != null)
			{
				harmony.Patch(plain, null, after);
				any = true;
			}
			else
			{
				Diagnostics.Warn("Str.Strings.Get(Key) not found; that text cannot be replaced");
			}
			if (localized != null)
			{
				harmony.Patch(localized, null, afterLocalized);
				any = true;
			}
			else
			{
				Diagnostics.Warn("Str.Strings.Get(Key, out Localization) not found; that text cannot be replaced");
			}
			if (any)
			{
				Diagnostics.Load($"text overrides installed ({TextOverrides.Count} key(s) replaced)");
			}
		}
		catch (Exception e)
		{
			Diagnostics.Error("text overrides failed: " + Diagnostics.Describe(e));
		}
	}

	private static void AfterGet(Str.Strings.Key __0, ref string __result)
	{
		__result = TextOverrides.Apply((int)__0, __result);
	}

	private static void AfterGetLocalized(Str.Strings.Key __0, ref Str.Strings.Localization __1, ref string __result)
	{
		__result = TextOverrides.Apply((int)__0, __result);
	}
}
