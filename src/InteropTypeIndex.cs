#define DEBUG
using System;
using System.Collections.Generic;
using System.Reflection;

namespace InFalsusAutoPlay;

/// <summary>
/// Every generated interop assembly is named <c>Il2Cpp&lt;Assembly&gt;</c> under
/// MelonLoader but just <c>&lt;Assembly&gt;</c> under BepInEx's Il2CppInterop
/// (<c>Game.dll</c>, <c>FastText.dll</c>, <c>Il2Cppmscorlib.dll</c>, ...).  The type-name
/// filter therefore cannot key on the <c>Il2Cpp</c> prefix any more; instead any assembly
/// that exposes a <c>Il2CppClassPointerStore</c>-style generated type is indexed.  In
/// practice the honest test is "does it reference Il2CppInterop.Runtime", which is true of
/// every generated assembly and of nothing else in this process.
/// </summary>
internal static class InteropTypeIndex
{
	private static Dictionary<string, List<Type>> _byName;

	internal static Dictionary<string, List<Type>> ByName()
	{
		if (_byName != null)
		{
			return _byName;
		}
		Dictionary<string, List<Type>> dictionary = new Dictionary<string, List<Type>>(StringComparer.Ordinal);
		int num = 0;
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			if (!IsInteropAssembly(assembly))
			{
				continue;
			}
			Type[] types;
			try
			{
				types = assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException ex)
			{
				types = ex.Types;
			}
			Type[] array = types;
			foreach (Type type in array)
			{
				if (!(type == null))
				{
					num++;
					if (!dictionary.TryGetValue(type.Name, out var value))
					{
						value = (dictionary[type.Name] = new List<Type>(1));
					}
					value.Add(type);
				}
			}
		}
		Diagnostics.Detailed($"indexed {num} interop types by name");
		return _byName = dictionary;
	}

	private static bool IsInteropAssembly(Assembly assembly)
	{
		string name = assembly.GetName().Name;
		if (name == null)
		{
			return false;
		}
		// MelonLoader named the generated assemblies "Il2Cpp<Assembly>" and the original
		// filter keyed on that prefix.  BepInEx keeps the plain assembly names instead
		// (Game.dll, FastText.dll, Il2Cppmscorlib.dll, ...), so fall back to "references
		// Il2CppInterop.Runtime" - true for every generated assembly and nothing else here.
		// Infrastructure is excluded first: "Il2CppInterop.*" also starts with "Il2Cpp",
		// and indexing it would only add noise.
		if (IsInfrastructure(name))
		{
			return false;
		}
		if (name.StartsWith("Il2Cpp", StringComparison.Ordinal))
		{
			return true;
		}
		try
		{
			AssemblyName[] refs = assembly.GetReferencedAssemblies();
			foreach (AssemblyName assemblyName in refs)
			{
				if (assemblyName.Name == "Il2CppInterop.Runtime")
				{
					return true;
				}
			}
		}
		catch
		{
		}
		return false;
	}

	/// <summary>
	/// BepInEx and the interop runtime reference Il2CppInterop.Runtime too, and indexing
	/// them would only add noise (and a chance of a name collision with a game type).
	/// </summary>
	private static bool IsInfrastructure(string name)
	{
		if (name.StartsWith("BepInEx", StringComparison.Ordinal))
		{
			return true;
		}
		if (name.StartsWith("Il2CppInterop", StringComparison.Ordinal))
		{
			return true;
		}
		if (name.StartsWith("MonoMod", StringComparison.Ordinal))
		{
			return true;
		}
		if (name.StartsWith("System.", StringComparison.Ordinal) || name == "System")
		{
			return true;
		}
		if (name == "0Harmony" || name == "HarmonyLib" || name == "netstandard" || name == "mscorlib")
		{
			return true;
		}
		return name == typeof(InteropTypeIndex).Assembly.GetName().Name;
	}
}
