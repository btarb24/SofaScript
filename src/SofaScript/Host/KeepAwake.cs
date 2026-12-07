using System.Runtime.InteropServices;

namespace SofaScript.Host;

/// <summary>Keeps the display on and the PC awake while the app runs.</summary>
internal static class KeepAwake
{
    private const uint EsContinuous = 0x80000000;
    private const uint EsSystemRequired = 0x00000001;
    private const uint EsDisplayRequired = 0x00000002;

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    public static void Enable() => SetThreadExecutionState(EsContinuous | EsSystemRequired | EsDisplayRequired);

    public static void Disable() => SetThreadExecutionState(EsContinuous);
}
