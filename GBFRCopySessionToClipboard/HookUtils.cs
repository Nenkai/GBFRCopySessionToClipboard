using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GBFRCopySessionToClipboard;

public static class HookUtils
{
    public const string PushCallerRegistersX64 = """
    push rcx
    push rdx
    push r8
    push r9
    """;

    public const string PopCallerRegistersX64 = """
    pop r9
    pop r8
    pop rdx
    pop rcx
    """;
}
