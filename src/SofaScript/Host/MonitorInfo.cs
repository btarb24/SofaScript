using Microsoft.Win32;

namespace SofaScript.Host;

public static class MonitorInfo
{
    /// <summary>
    /// Reads the physical image size (mm) of attached monitors from their EDID in the registry.
    /// Used only for the first-run scale estimate; the credit-card calibration overrides it.
    /// </summary>
    public static List<PanelSize> GetActivePanelSizesMm()
    {
        var active = new List<PanelSize>();
        var all = new List<PanelSize>();

        try
        {
            using var display = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\DISPLAY");
            if (display is null)
            {
                return active;
            }

            foreach (var model in display.GetSubKeyNames())
            {
                using var modelKey = display.OpenSubKey(model);
                if (modelKey is null)
                {
                    continue;
                }

                foreach (var instance in modelKey.GetSubKeyNames())
                {
                    using var instanceKey = modelKey.OpenSubKey(instance);
                    using var parameters = instanceKey?.OpenSubKey("Device Parameters");
                    if (instanceKey is null || parameters?.GetValue("EDID") is not byte[] edid || edid.Length < 128)
                    {
                        continue;
                    }

                    // First detailed timing descriptor holds the size in whole millimetres.
                    int w = edid[66] | ((edid[68] & 0xF0) << 4);
                    int h = edid[67] | ((edid[68] & 0x0F) << 8);
                    if (w <= 0 || h <= 0)
                    {
                        // Fall back to the basic parameters block (centimetres).
                        w = edid[21] * 10;
                        h = edid[22] * 10;
                    }

                    if (w <= 0 || h <= 0)
                    {
                        continue;
                    }

                    var size = new PanelSize(w, h);
                    all.Add(size);
                    if (instanceKey.GetSubKeyNames().Contains("Control"))
                    {
                        active.Add(size);
                    }
                }
            }
        }
        catch (System.Security.SecurityException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return (active.Count > 0 ? active : all).Distinct().ToList();
    }
}
