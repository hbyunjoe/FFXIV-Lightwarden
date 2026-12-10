using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Graphics.Environment;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using SceneCameraManager = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.CameraManager;

namespace Lightwarden;

internal sealed unsafe class SunReader
{
    public bool Valid { get; private set; }
    public Vector3 WorldToLight { get; private set; }
    public Vector3 ViewToLight { get; private set; }
    public float ElevationDegrees { get; private set; }
    public float AzimuthDegrees { get; private set; }
    public string Problem { get; private set; } = "not read yet";
    public bool UsedRows { get; private set; }
    public Vector3 SkySun { get; private set; }
    public float LightIntensity { get; private set; }
    public Vector3 SkyView { get; private set; }
    public float SkyStrength { get; private set; }
    public bool SunInFront { get; private set; }
    public Vector2 SunUv { get; private set; } = new(0.5f, 0.5f);
    public bool BuildVerified { get; set; }

    public void Clear() { Valid = false; Problem = "off"; SkyView = Vector3.Zero; SkyStrength = 0; SunInFront = false; }

    public void Update()
    {
        Valid = false;
        SkyView = Vector3.Zero;
        SkyStrength = 0;
        SunInFront = false;
        try { Read(); }
        catch (Exception ex) { Problem = ex.Message; }
    }

    private void Read()
    {
        if (!BuildVerified) { Problem = "off: the game-memory self-test (Diagnostics, Game memory)"; return; }
        var env = EnvManager.Instance();
        if (env == null) { Problem = "environment not loaded"; return; }

        var sceneCameras = SceneCameraManager.Instance();
        if (sceneCameras == null || sceneCameras->CameraIndex < 0 || sceneCameras->CameraIndex >= 14) { Problem = "no camera"; return; }
        var camera = sceneCameras->CurrentCamera;
        if (camera == null || camera->RenderCamera == null) { Problem = "no camera"; return; }
        var device = Device.Instance();
        if (device == null || device->Width == 0 || device->Height == 0) { Problem = "no device"; return; }

        Matrix4x4 view = camera->RenderCamera->ViewMatrix;
        Vector3 origin = camera->RenderCamera->Origin;
        var look = (Vector3)camera->LookAtVector - origin;
        if (look.LengthSquared() < 1e-8f) { Problem = "camera has no direction"; return; }
        var forwardTrue = Vector3.Normalize(look);

        var colF = new Vector3(view.M13, view.M23, view.M33);
        var rowF = new Vector3(view.M31, view.M32, view.M33);
        bool rows = MathF.Abs(Vector3.Dot(SafeNormalize(rowF), forwardTrue)) > MathF.Abs(Vector3.Dot(SafeNormalize(colF), forwardTrue));
        UsedRows = rows;
        var right = SafeNormalize(rows ? new Vector3(view.M11, view.M12, view.M13) : new Vector3(view.M11, view.M21, view.M31));
        var up = SafeNormalize(rows ? new Vector3(view.M21, view.M22, view.M23) : new Vector3(view.M12, view.M22, view.M32));
        var forward = SafeNormalize(rows ? rowF : colF);
        if (MathF.Abs(Vector3.Dot(forward, forwardTrue)) < 0.95f) { Problem = "camera matrix doesn't match the view direction"; return; }
        if (Vector3.Dot(forward, forwardTrue) < 0) forward = -forward;

        var centre = origin + forwardTrue * 10f;
        if (!camera->WorldToScreen(centre, out var c)) { Problem = "projection test failed"; return; }
        camera->WorldToScreen(centre + right, out var r);
        camera->WorldToScreen(centre + up, out var u);
        if (r.X < c.X) right = -right;
        var down = u.Y > c.Y ? up : -up;

        var envBytes = (byte*)env;
        var travel = *(Vector3*)(envBytes + 0x4F0);
        SkySun = SafeNormalize(*(Vector3*)(envBytes + 0x690));
        LightIntensity = *(float*)(envBytes + 0x500);

        SkyStrength = 0;
        SkyView = Vector3.Zero;
        if (SkySun != Vector3.Zero)
        {
            var sunElevation = MathF.Asin(Math.Clamp(SkySun.Y, -1f, 1f)) * 180f / MathF.PI;
            var horizon = Math.Clamp((sunElevation + 1f) / 4f, 0f, 1f);
            var brightness = Math.Clamp(*(float*)(envBytes + 0x680), 0f, 4f);
            SkyStrength = horizon * brightness;
            SkyView = new Vector3(Vector3.Dot(SkySun, right), Vector3.Dot(SkySun, down), Vector3.Dot(SkySun, forward)) * SkyStrength;
            if (!float.IsFinite(SkyView.X) || !float.IsFinite(SkyView.Y) || !float.IsFinite(SkyView.Z)) { SkyView = Vector3.Zero; SkyStrength = 0; }
            if (SkyStrength > 0 && SkyView.Z > 0.05f * SkyStrength && camera->WorldToScreen(origin + SkySun * 10f, out var sp))
            {
                var uv = new Vector2(sp.X / device->Width, sp.Y / device->Height);
                if (float.IsFinite(uv.X) && float.IsFinite(uv.Y)) { SunUv = uv; SunInFront = true; }
            }
        }
        var light = SafeNormalize(-travel);
        if (light == Vector3.Zero || MathF.Abs(travel.Length() - 1f) > 0.05f) { Problem = "light direction not set (loading?)"; return; }
        if (light.Y < 0) { Problem = "light is below the horizon"; return; }

        WorldToLight = light;
        ViewToLight = new Vector3(Vector3.Dot(light, right), Vector3.Dot(light, down), Vector3.Dot(light, forward));
        ElevationDegrees = MathF.Asin(Math.Clamp(light.Y, -1f, 1f)) * 180f / MathF.PI;
        AzimuthDegrees = MathF.Atan2(light.X, light.Z) * 180f / MathF.PI;
        if (!float.IsFinite(ViewToLight.X) || !float.IsFinite(ViewToLight.Y) || !float.IsFinite(ViewToLight.Z)) { Problem = "invalid numbers"; return; }
        Problem = "";
        Valid = true;
    }

    private static Vector3 SafeNormalize(Vector3 v)
    {
        var l = v.Length();
        return l > 1e-6f && float.IsFinite(l) ? v / l : Vector3.Zero;
    }
}
