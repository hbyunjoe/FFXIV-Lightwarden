using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Lightwarden;

/// <summary>Marks of the full build's own.</summary>
internal static class PartTimes
{
    [Conditional("LW_NEVER")] public static void At(string step) { }
    [Conditional("LW_NEVER")] public static void End() { }
}
