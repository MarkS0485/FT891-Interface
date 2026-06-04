namespace FT891.Core
{
    /// <summary>
    /// Tiny numeric helper. .NET Framework 4.8 has no <c>Math.Clamp</c>, so the
    /// protocol layer routes its range-limiting through here.
    /// </summary>
    internal static class Num
    {
        public static int Clamp(int value, int min, int max)
            => value < min ? min : (value > max ? max : value);
    }
}
