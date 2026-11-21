#if !NET
namespace System.Runtime.CompilerServices
{
    /// <summary>Enables records and init accessors on netstandard2.1 (Unity).</summary>
    internal static class IsExternalInit { }
}
#endif
