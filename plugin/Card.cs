namespace Lightwarden;

/// <summary>The graphics card the game draws on.</summary>
internal static unsafe class Card
{
    public static string Name { get; private set; } = "";
    public static uint Vendor { get; private set; }
    public static uint Id { get; private set; }
    private static bool asked;

    public static bool Nvidia => Vendor == 0x10DEu;
    public static bool Amd => Vendor == 0x1002u;
    /// <summary>NVIDIA's cards with cores for its networks.</summary>
    public static bool Rtx => Nvidia && Name.Contains("RTX", System.StringComparison.OrdinalIgnoreCase);
    /// <summary>... and the ones DLSS Frame Generation runs on.</summary>
    public static bool MakesFrames
    {
        get
        {
            if (!Rtx) return false;
            if (Name.Contains("Ada", System.StringComparison.Ordinal) || Name.Contains("Blackwell", System.StringComparison.OrdinalIgnoreCase) || Name.Contains("RTX PRO", System.StringComparison.OrdinalIgnoreCase)) return true;
            var m = System.Text.RegularExpressions.Regex.Match(Name, @"GeForce RTX (\d{4})");
            return m.Success && int.Parse(m.Groups[1].Value) >= 4000;
        }
    }
    /// <summary>AMD's RX 9000 (the numbers as the add-on has them).</summary>
    public static bool Rx9000 => Amd && (Id is >= 0x7550u and <= 0x75FFu || Name.Contains("RX 90", System.StringComparison.OrdinalIgnoreCase));

    /// <summary>On the game's thread, now and then, until it is known.</summary>
    public static void Look()
    {
        if (asked) return;
        var d = FFXIVClientStructs.FFXIV.Client.Graphics.Kernel.Device.Instance();
        if (d == null || d->D3D11Forwarder == null) return;
        asked = true;
        void* dxgi = null, adapter = null;
        try
        {
            var iid = new System.Guid("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
            var it = (void*)d->D3D11Forwarder;
            if (((delegate* unmanaged[Stdcall]<void*, System.Guid*, void**, int>)(*(void***)it)[0])(it, &iid, &dxgi) < 0 || dxgi == null) return;
            if (((delegate* unmanaged[Stdcall]<void*, void**, int>)(*(void***)dxgi)[7])(dxgi, &adapter) < 0 || adapter == null) return;
            var desc = stackalloc byte[512];
            if (((delegate* unmanaged[Stdcall]<void*, void*, int>)(*(void***)adapter)[8])(adapter, desc) < 0) return;
            Name = new string((char*)desc, 0, 128).Split('\0')[0].Trim();
            Vendor = *(uint*)(desc + 256);
            Id = *(uint*)(desc + 260);
            Plugin.Log.Information($"Lightwarden: the game draws on {Name} ({Vendor:X4}:{Id:X4}).");
        }
        catch (System.Exception ex) { Plugin.Log.Warning($"Lightwarden: the graphics card's name couldn't be read ({ex.Message})."); }
        finally { Let(adapter); Let(dxgi); }
    }
    private static void Let(void* p) { if (p != null) ((delegate* unmanaged[Stdcall]<void*, uint>)(*(void***)p)[2])(p); }
}
