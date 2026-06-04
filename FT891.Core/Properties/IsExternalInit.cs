// Polyfill required so C# 9 `record` types and `init` accessors compile on
// .NET Framework 4.8 (the type lives in the BCL only on .NET 5+).
namespace System.Runtime.CompilerServices
{
    using System.ComponentModel;

    [EditorBrowsable(EditorBrowsableState.Never)]
    internal static class IsExternalInit
    {
    }
}
