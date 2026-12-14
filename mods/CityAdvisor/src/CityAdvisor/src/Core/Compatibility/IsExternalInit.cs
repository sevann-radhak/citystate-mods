#if !NET5_0_OR_GREATER
// Lets "init" accessors compile for netstandard2.1 (the mod's target). Newer targets already define it.
// The compiler requires this exact namespace: do not change it to match the folder ("Sync Namespaces").
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit
    {
    }
}
#endif
