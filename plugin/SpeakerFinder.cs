using System.Numerics;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using FFXIVClientStructs.FFXIV.Component.GUI;
using NativeGameObject = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObject;
using SceneCameraManager = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.CameraManager;

namespace Lightwarden;

internal sealed unsafe class SpeakerFinder
{
    private readonly IGameGui gameGui;
    private readonly IObjectTable objects;

    public bool Found { get; private set; }
    public nint Object { get; private set; }
    public string Name { get; private set; } = "";
    public Vector2 ScreenUv { get; private set; }
    public float Height { get; private set; }
    public float ViewDepth { get; private set; }
    public int Matches { get; private set; }
    public int Hidden { get; private set; }
    public int OffScreen { get; private set; }
    public float LastHeight { get; private set; }
    public Vector2 LastUv { get; private set; }
    public bool UseEyes;
    public readonly EyeFinder Eyes = new();
    public EyeFinder.Source PointSource { get; private set; }
    public int EyeMisses { get; private set; }

    public SpeakerFinder(IGameGui gui, IObjectTable objectTable)
    {
        gameGui = gui;
        objects = objectTable;
    }

    public void Update(bool active)
    {
        Found = false;
        Object = 0;
        ViewDepth = 0;
        if (!active)
        {
            Name = "";
            return;
        }

        Name = ReadSpeakerName();
        if (Name.Length == 0) return;

        var sceneCameras = SceneCameraManager.Instance();
        if (sceneCameras == null || sceneCameras->CameraIndex < 0 || sceneCameras->CameraIndex >= 14) return;
        var camera = sceneCameras->CurrentCamera;
        if (camera == null || camera->RenderCamera == null) return;
        var device = Device.Instance();
        if (device == null || device->Width == 0 || device->Height == 0) return;
        Vector3 cameraOrigin = camera->RenderCamera->Origin;
        var toLook = (Vector3)camera->LookAtVector - cameraOrigin;
        var forward = toLook.LengthSquared() > 1e-8f ? Vector3.Normalize(toLook) : Vector3.Zero;

        Matches = Hidden = OffScreen = EyeMisses = 0;
        var bestScore = float.MaxValue;
        foreach (var obj in objects)
        {
            if (obj == null || obj.Address == 0) continue;
            var native = (NativeGameObject*)obj.Address;
            var namePtr = native->GetName();
            var raw = namePtr.HasValue ? namePtr.AsSpan() : ReadOnlySpan<byte>.Empty;
            var match = nameAscii && IsPlainAscii(raw)
                ? System.Text.Ascii.EqualsIgnoreCase(raw, nameBytes)
                : string.Equals(obj.Name.TextValue, Name, StringComparison.OrdinalIgnoreCase);
            if (!match) continue;
            Matches++;

            var hidden = native->DrawObject == null
                || (native->RenderFlags & FFXIVClientStructs.FFXIV.Client.Game.Object.VisibilityFlags.Model) != 0;
            if (hidden) Hidden++;

            Vector3 root = obj.Position;
            if (native->DrawObject != null)
                root = ((FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object*)native->DrawObject)->Position;

            var height = native->GetHeight();
            if (!float.IsFinite(height) || height < 0.3f || height > 6f) height = native->Height;
            if (!float.IsFinite(height) || height < 0.3f || height > 6f) height = 1.0f;
            LastHeight = height;

            var onScreen = false;
            Vector2 uv = default;
            Vector3 point = root;
            var source = EyeFinder.Source.None;
            if (UseEyes && native->DrawObject != null
                && native->DrawObject->Object.GetObjectType() == FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType.CharacterBase)
            {
                if (Eyes.TryFind((FFXIVClientStructs.FFXIV.Client.Graphics.Scene.CharacterBase*)native->DrawObject, cameraOrigin, out var eyes))
                {
                    var visible = camera->WorldToScreen(eyes.Point, out var screen);
                    if (visible)
                    {
                        point = eyes.Point;
                        uv = new Vector2(screen.X / device->Width, screen.Y / device->Height);
                        LastUv = uv;
                        onScreen = true;
                        source = eyes.Source;
                    }
                }
                else EyeMisses++;
            }
            foreach (var f in onScreen ? Array.Empty<float>() : HeadHeights)
            {
                point = root + new Vector3(0, height * f, 0);
                var visible = camera->WorldToScreen(point, out var screen);
                uv = new Vector2(screen.X / device->Width, screen.Y / device->Height);
                LastUv = uv;
                if (visible) { onScreen = true; break; }
            }
            if (!onScreen) { OffScreen++; continue; }

            var score = Vector3.Distance(point, cameraOrigin) + (hidden ? 10000f : 0f);
            if (score >= bestScore) continue;
            bestScore = score;
            ScreenUv = uv;
            Height = height;
            PointSource = source;
            Object = obj.Address;
            ViewDepth = forward == Vector3.Zero ? 0 : Vector3.Dot(point - cameraOrigin, forward);
            Found = true;
        }
    }

    private string ReadSpeakerName()
    {
        var addon = gameGui.GetAddonByName("Talk");
        if (addon.Address == 0) return "";
        var unit = (AtkUnitBase*)addon.Address;
        if (!unit->IsVisible && !gameGui.GameUiHidden) return "";
        var talk = (FFXIVClientStructs.FFXIV.Client.UI.AddonTalk*)addon.Address;
        var nameNode = talk->AtkTextNode220;
        if (nameNode == null) return "";
        var raw = nameNode->NodeText.AsSpan();
        if (!raw.SequenceEqual(talkBytes))
        {
            talkBytes = raw.ToArray();
            talkName = nameNode->NodeText.ToString().Trim();
            nameBytes = System.Text.Encoding.UTF8.GetBytes(talkName);
            nameAscii = IsPlainAscii(nameBytes);
        }
        return talkName;
    }

    private static readonly float[] HeadHeights = { 1.6f, 1.45f, 1.25f, 1.0f, 0.75f, 0.5f };

    private byte[] talkBytes = Array.Empty<byte>();
    private string talkName = "";
    private byte[] nameBytes = Array.Empty<byte>();
    private bool nameAscii = true;

    private static bool IsPlainAscii(ReadOnlySpan<byte> s)
    {
        foreach (var b in s)
            if (b == 0 || b == 0x02 || b >= 0x80) return false;
        return true;
    }
}
