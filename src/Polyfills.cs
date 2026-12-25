#define DEBUG
// Polyfills for attributes the compiler emits but .NET 6's reference assemblies do not define.
//
// The IL2CPP interop assemblies for 1.5.0 are compiled with a newer language version and
// carry ref-safety metadata, so compiling against them makes Roslyn emit
// [assembly: RefSafetyRules(…)] - an attribute that only exists from .NET 7 onwards.  Our
// plugin targets net6.0 (the runtime BepInEx hosts), so the attribute has to be supplied
// here.  It carries no runtime behaviour; it is metadata for the ref-safety rules.
#if NET6_0
namespace System.Runtime.CompilerServices
{
	[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
	internal sealed class RefSafetyRulesAttribute : Attribute
	{
		public RefSafetyRulesAttribute(int version)
		{
			Version = version;
		}

		public int Version { get; }
	}
}
#endif
