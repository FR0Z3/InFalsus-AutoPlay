#define DEBUG
using System;
using System.Reflection;
using Il2CppInterop.Common;

namespace InFalsusAutoPlay;

internal static class MethodResolver
{
	private const BindingFlags AnyMethod = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private static int _byNameCount;

	private static int _viaMethodInfo;

	private static int _viaRva;

	private static int _unresolved;

	/// <summary>
	/// Startup summary: how many of the by-name lookups went through the RVA fallback.
	/// A non-zero fallback count means the game's method names moved and the code is
	/// guessing with an offset that was read from an older build - worth surfacing in one
	/// line rather than leaving it buried among per-hook warnings.
	/// </summary>
	internal static string Stats()
	{
		return $"resolved: {_byNameCount} by-name lookups - MethodInfo={_viaMethodInfo} RVA-fallback={_viaRva} unresolved={_unresolved}";
	}

	internal static bool AnyRvaFallback => _viaRva > 0;

	/// <summary>
	/// Resolve by name only, with no RVA fallback.  A stale or placeholder RVA would
	/// patch code that merely looks like a method pointer, so callers that only watch
	/// something (probes) use this: a rename then means "not watched" instead of
	/// "patched the wrong address".
	/// </summary>
	internal static IntPtr ByNameOnly(string typeName, string methodName, int parameterCount)
	{
		_byNameCount++;
		IntPtr intPtr = ViaMethodInfo(typeName, methodName, null, parameterCount);
		if (intPtr == IntPtr.Zero)
		{
			_unresolved++;
			Diagnostics.Verbose("could not resolve " + typeName + "." + methodName + " by name");
			return IntPtr.Zero;
		}
		_viaMethodInfo++;
		return intPtr;
	}

	internal static IntPtr ByName(string typeName, string methodName, long rva)
	{
		return ByName(typeName, methodName, rva, -1);
	}

	/// <summary>
	/// Resolve by name, optionally pinning the parameter count.
	///
	/// <paramref name="parameterCount"/> of -1 means "any".  Use it when the type has
	/// several methods whose names differ only in case (<c>_Ok()</c> vs <c>_ok(_nG)</c>
	/// on <c>GameScene</c>) - the name comparison is ordinal, so those are distinct
	/// methods and picking by name alone is already unambiguous, but pinning the arity
	/// turns "I assumed that" into "the code checked".
	/// </summary>
	internal static IntPtr ByName(string typeName, string methodName, long rva, int parameterCount)
	{
		_byNameCount++;
		IntPtr intPtr = ViaMethodInfo(typeName, methodName, null, parameterCount);
		if (intPtr != IntPtr.Zero)
		{
			_viaMethodInfo++;
			Diagnostics.Detailed($"{typeName}.{methodName} -> 0x{intPtr.ToInt64():X} (MethodInfo)");
			return intPtr;
		}
		// No RVA fallback: an address read from an older build points into arbitrary
		// code after an update, and detouring it patches a function the guards cannot
		// see.  A miss is reported once and the caller fails closed instead.
		_unresolved++;
		Diagnostics.Verbose(parameterCount >= 0
			? $"{typeName}.{methodName}: no {parameterCount}-parameter overload found; skipped without guessing an RVA"
			: $"{typeName}.{methodName}: not found by name; skipped without guessing an RVA");
		return IntPtr.Zero;
	}

	internal static IntPtr ByRva(long rva, string label)
	{
		IntPtr intPtr = GameAssembly.FromRva(rva);
		if (intPtr == IntPtr.Zero)
		{
			Diagnostics.Warn($"could not resolve {label} (RVA 0x{rva:X}); is GameAssembly.dll loaded?");
		}
		else
		{
			Diagnostics.Detailed($"{label} -> 0x{intPtr.ToInt64():X} (RVA 0x{rva:X})");
		}
		return intPtr;
	}

	internal static IntPtr BySignature(string typeName, string methodName, string firstParameter, long rva, string label)
	{
		_byNameCount++;
		IntPtr intPtr = ViaMethodInfo(typeName, methodName, firstParameter);
		if (intPtr != IntPtr.Zero)
		{
			_viaMethodInfo++;
			Diagnostics.Detailed($"{label} -> 0x{intPtr.ToInt64():X} (MethodInfo)");
			return intPtr;
		}
		intPtr = GameAssembly.FromRva(rva);
		if (intPtr == IntPtr.Zero)
		{
			_unresolved++;
			Diagnostics.Warn("could not resolve " + label);
			return IntPtr.Zero;
		}
		_viaRva++;
		Diagnostics.Warn($"{label} -> 0x{intPtr.ToInt64():X} (RVA 0x{rva:X}; the game may have been " + "patched since this RVA was read)");
		return intPtr;
	}

	private static IntPtr ViaMethodInfo(string typeName, string methodName)
	{
		return ViaMethodInfo(typeName, methodName, null);
	}

	private static unsafe IntPtr ViaMethodInfo(string typeName, string methodName, string firstParameter)
	{
		return ViaMethodInfo(typeName, methodName, firstParameter, -1);
	}

	private static unsafe IntPtr ViaMethodInfo(string typeName, string methodName, string firstParameter, int parameterCount)
	{
		try
		{
			if (!InteropTypeIndex.ByName().TryGetValue(typeName, out var value))
			{
				return IntPtr.Zero;
			}
			foreach (Type item in value)
			{
				MethodInfo[] methods = item.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				foreach (MethodInfo methodInfo in methods)
				{
					// methodInfo.Name != methodName is an ordinal comparison: _Ok and _ok
					// are different methods and are never confused for one another.
					if (methodInfo.Name != methodName || !FirstParameterMatches(methodInfo, firstParameter))
					{
						continue;
					}
					if (parameterCount >= 0 && methodInfo.GetParameters().Length != parameterCount)
					{
						continue;
					}
					FieldInfo il2CppMethodInfoPointerFieldForGeneratedMethod = Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod((MethodBase)methodInfo);
					if (il2CppMethodInfoPointerFieldForGeneratedMethod == null)
					{
						continue;
					}
					IntPtr intPtr = (IntPtr)il2CppMethodInfoPointerFieldForGeneratedMethod.GetValue(null);
					if (!(intPtr == IntPtr.Zero))
					{
						IntPtr intPtr2 = *(IntPtr*)(void*)intPtr;
						if (intPtr2 != IntPtr.Zero)
						{
							return intPtr2;
						}
					}
				}
			}
		}
		catch (Exception e)
		{
			Diagnostics.Warn($"MethodInfo lookup for {typeName}.{methodName} failed: " + Diagnostics.Describe(e));
		}
		return IntPtr.Zero;
	}

	private static bool FirstParameterMatches(MethodInfo mi, string firstParameter)
	{
		if (firstParameter == null)
		{
			return true;
		}
		ParameterInfo[] parameters = mi.GetParameters();
		if (parameters.Length == 0)
		{
			return false;
		}
		return parameters[0].ParameterType.FullName?.StartsWith(firstParameter, StringComparison.Ordinal) ?? false;
	}
}
