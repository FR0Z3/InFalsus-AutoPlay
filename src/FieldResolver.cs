#define DEBUG
using System;
using System.Collections.Generic;
using System.Reflection;
using Il2CppInterop.Common;
using Il2CppInterop.Runtime;

namespace InFalsusAutoPlay;

internal static class FieldResolver
{
	private const BindingFlags AnyMember = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private static int _agreed;

	private static int _moved;

	private static int _failed;

	private static readonly Dictionary<string, int> Measured = new Dictionary<string, int>(StringComparer.Ordinal);

	private const int ObjectHeader = 16;

	/// <summary>True when at least one field had to keep a stale offset.</summary>
	internal static bool AnyUnresolved => _failed > 0;

	/// <summary>How many field offsets had to fall back, for one aggregated warning.</summary>
	internal static int Unresolved => _failed;
	internal static string Stats()
	{
		return $"offsets agreed={_agreed} moved={_moved} unresolved={_failed}";
	}

	internal static int Field(string typeName, string fieldName, int fallback)
	{
		if (!TryField(typeName, fieldName, out var offset))
		{
			return Missed(typeName, fieldName, fallback);
		}
		return Adopt(typeName + "." + fieldName, offset, fallback);
	}

	internal static int Embedded(string typeName, string structField, string structType, string fieldName, int fallback)
	{
		if (!TryField(typeName, structField, out var offset) || !TryField(structType, fieldName, out var offset2))
		{
			return Missed(typeName, structField + "." + fieldName, fallback);
		}
		return Adopt($"{typeName}.{structField}.{fieldName}", offset + offset2, fallback);
	}

	internal static int TupleItem(string typeName, string tupleField, string itemName, int fallback)
	{
		if (!TryField(typeName, tupleField, out var offset))
		{
			return Missed(typeName, tupleField, fallback);
		}
		IntPtr intPtr = TupleClass(typeName, tupleField);
		if (intPtr == IntPtr.Zero)
		{
			return Missed(typeName, tupleField + "." + itemName, fallback);
		}
		IntPtr intPtr2 = IL2CPP.il2cpp_class_get_field_from_name(intPtr, itemName);
		if (intPtr2 == IntPtr.Zero)
		{
			return Missed(typeName, tupleField + "." + itemName, fallback);
		}
		int num = Reported(intPtr2, intPtr);
		return Adopt($"{typeName}.{tupleField}.{itemName}", offset + num, fallback);
	}

	internal static int Lookup(string typeName, string fieldName)
	{
		int offset;
		return TryField(typeName, fieldName, out offset) ? offset : (-1);
	}

	internal static IntPtr ClassPointer(string typeName)
	{
		if (!InteropTypeIndex.ByName().TryGetValue(typeName, out var value))
		{
			return IntPtr.Zero;
		}
		foreach (Type item in value)
		{
			try
			{
				FieldInfo field = typeof(Il2CppClassPointerStore<>).MakeGenericType(item).GetField("NativeClassPtr", BindingFlags.Static | BindingFlags.Public);
				if (!(field == null))
				{
					IntPtr intPtr = (IntPtr)field.GetValue(null);
					if (intPtr != IntPtr.Zero)
					{
						return intPtr;
					}
				}
			}
			catch (Exception e)
			{
				Diagnostics.Warn(typeName + " class pointer could not be read: " + Diagnostics.Describe(e));
			}
		}
		return IntPtr.Zero;
	}

	internal static int ElementSize(IntPtr array, string label, int fallback)
	{
		if (Measured.TryGetValue(label, out var value))
		{
			return value;
		}
		int num = fallback;
		bool flag = false;
		try
		{
			if (Memory.LooksLikeObject(array))
			{
				uint num2 = IL2CPP.il2cpp_array_length(array);
				uint num3 = ((num2 != 0) ? IL2CPP.il2cpp_array_get_byte_length(array) : 0u);
				if (num2 != 0 && num2 <= 1000000 && num3 != 0 && num3 % num2 == 0)
				{
					num = Adopt(label, (int)(num3 / num2), fallback);
					flag = true;
				}
			}
		}
		catch (Exception e)
		{
			Diagnostics.Warn(label + " could not be measured: " + Diagnostics.Describe(e));
			_failed++;
		}
		if (flag)
		{
			Measured[label] = num;
		}
		return num;
	}

	internal static int Between(string label, int from, int to, int fallback)
	{
		if (from < 0 || to <= from)
		{
			_failed++;
			Diagnostics.Warn($"could not measure {label}; keeping 0x{fallback:X}");
			return fallback;
		}
		return Adopt(label, to - from, fallback);
	}

	private static int Adopt(string label, int resolved, int fallback)
	{
		if (resolved == fallback)
		{
			_agreed++;
			return fallback;
		}
		_moved++;
		Diagnostics.Detailed($"{label} has moved to 0x{resolved:X} (this build was reversed with 0x{fallback:X}); using 0x{resolved:X}");
		return resolved;
	}

	private static int Missed(string typeName, string fieldName, int fallback)
	{
		_failed++;
		// One line per miss is noise at startup; the summary carries the meaning.
		Diagnostics.Verbose($"{typeName}.{fieldName} did not resolve; using the offset this build was reversed with (0x{fallback:X})");
		return fallback;
	}

	/// <summary>the native field pointer (not its offset), for type introspection</summary>
	private static bool TryFieldPointerOn(Type type, string fieldName, out IntPtr fieldPointer)
	{
		fieldPointer = IntPtr.Zero;
		FieldInfo fieldInfo = PointerField(type, fieldName);
		if (fieldInfo == null)
		{
			return false;
		}
		IntPtr pointer = (IntPtr)fieldInfo.GetValue(null);
		if (pointer == IntPtr.Zero)
		{
			return false;
		}
		fieldPointer = pointer;
		return true;
	}

	private static bool TryFieldPointer(string typeName, string fieldName, out IntPtr fieldPointer)
	{
		fieldPointer = IntPtr.Zero;
		try
		{
			if (!InteropTypeIndex.ByName().TryGetValue(typeName, out var value))
			{
				return false;
			}
			foreach (Type item in value)
			{
				if (TryFieldPointerOn(item, fieldName, out fieldPointer))
				{
					return true;
				}
				if (Initialize(item) && TryFieldPointerOn(item, fieldName, out fieldPointer))
				{
					return true;
				}
			}
			return false;
		}
		catch (Exception e)
		{
			Diagnostics.Warn(typeName + "." + fieldName + " pointer could not be resolved: " + Diagnostics.Describe(e));
			return false;
		}
	}
	private static bool TryFieldOn(Type type, string fieldName, out int offset)
	{
		offset = 0;
		FieldInfo fieldInfo = PointerField(type, fieldName);
		if (fieldInfo == null)
		{
			return false;
		}
		IntPtr pointer = (IntPtr)fieldInfo.GetValue(null);
		if (pointer == IntPtr.Zero)
		{
			return false;
		}
		offset = (int)(type.IsValueType
			? (IL2CPP.il2cpp_field_get_offset(pointer) - 16)
			: IL2CPP.il2cpp_field_get_offset(pointer));
		return true;
	}

	/// <summary>Run the interop type's static constructor, which fills its field pointers.</summary>
	private static bool Initialize(Type type)
	{
		try
		{
			System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(type.TypeHandle);
			return true;
		}
		catch (Exception e)
		{
			Diagnostics.Verbose(type.Name + " could not be initialised: " + Diagnostics.Describe(e));
			return false;
		}
	}

	private static bool TryField(string typeName, string fieldName, out int offset)
	{
		offset = 0;
		try
		{
			if (!InteropTypeIndex.ByName().TryGetValue(typeName, out var value))
			{
				return false;
			}
			foreach (Type item in value)
			{
				if (TryFieldOn(item, fieldName, out offset))
				{
					return true;
				}
				// A struct's field pointers are filled by its static constructor, which
				// may not have run yet when the plugin resolves offsets at load.  Force
				// it once and look again before reporting a miss.
				if (Initialize(item) && TryFieldOn(item, fieldName, out offset))
				{
					return true;
				}
			}
			return false;
		}
		catch (Exception e)
		{
			Diagnostics.Warn(typeName + "." + fieldName + " could not be resolved: " + Diagnostics.Describe(e));
			return false;
		}
	}

	private static int Reported(IntPtr field, IntPtr klass)
	{
		return (int)IL2CPP.il2cpp_field_get_offset(field) - (IsValueType(klass) ? 16 : 0);
	}

	private static bool IsValueType(IntPtr klass)
	{
		IntPtr intPtr = IL2CPP.il2cpp_class_get_parent(klass);
		if (intPtr == IntPtr.Zero)
		{
			return false;
		}
		return IL2CPP.il2cpp_class_get_name_(intPtr) == "ValueType";
	}

	private static IntPtr TupleClass(string typeName, string fieldName)
	{
		if (!InteropTypeIndex.ByName().TryGetValue(typeName, out var value))
		{
			return IntPtr.Zero;
		}
		foreach (Type item in value)
		{
			FieldInfo fieldInfo = PointerField(item, fieldName);
			if (fieldInfo == null)
			{
				continue;
			}
			IntPtr intPtr = (IntPtr)fieldInfo.GetValue(null);
			if (!(intPtr == IntPtr.Zero))
			{
				IntPtr intPtr2 = IL2CPP.il2cpp_field_get_type(intPtr);
				if (!(intPtr2 == IntPtr.Zero))
				{
					return IL2CPP.il2cpp_class_from_type(intPtr2);
				}
			}
		}
		return IntPtr.Zero;
	}

	private static FieldInfo PointerField(Type type, string fieldName)
	{
		MethodInfo methodInfo = type.GetProperty(fieldName, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetGetMethod(nonPublic: true);
		if (methodInfo != null)
		{
			FieldInfo il2CppFieldInfoPointerFieldForGeneratedFieldAccessor = Il2CppInteropUtils.GetIl2CppFieldInfoPointerFieldForGeneratedFieldAccessor((MethodBase)methodInfo);
			if (il2CppFieldInfoPointerFieldForGeneratedFieldAccessor != null)
			{
				return il2CppFieldInfoPointerFieldForGeneratedFieldAccessor;
			}
		}
		return type.GetField("NativeFieldInfoPtr_" + fieldName, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
	}
}
