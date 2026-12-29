#nullable disable
using Android.Content;
using Java.Lang;
using Java.Lang.Reflect;

namespace PKForge.App.Services;

/// <summary>
/// Puente por reflexión a com.bpdpkg.Ds4Hid (el mismo HID directo de Arceus Native) para que el
/// DualShock 4 vibre también en PKForge. Si la clase o el mando no están, no pasa nada.
/// </summary>
internal static class Ds4Vibe
{
    private static bool _loaded;
    private static bool _available;
    private static Method _startGameFx;
    private static Method _stopGameFx;
    private static Method _rumble;
    private static Method _oneShot;

    private static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            var type = Class.ForName("com.bpdpkg.Ds4Hid");
            if (type == null) return;
            var methods = type.GetMethods();
            if (methods == null) return;
            foreach (var method in methods)
            {
                if (method == null) continue;
                var count = method.ParameterTypes == null ? 0 : method.ParameterTypes.Length;
                switch (method.Name)
                {
                    case "startGameFx" when count == 1: _startGameFx = method; break;
                    case "stopGameFx" when count == 0: _stopGameFx = method; break;
                    case "rumble" when count == 2: _rumble = method; break;
                    case "oneShot" when count == 2: _oneShot = method; break;
                }
            }
            _available = _startGameFx != null && (_rumble != null || _oneShot != null);
        }
        catch
        {
            _available = false;
        }
    }

    private static void Call(Method method, params Java.Lang.Object[] args)
    {
        if (method == null) return;
        try { method.Invoke(null, args); } catch { }
    }

    public static void Start(Context context)
    {
        Load();
        if (_available) Call(_startGameFx, context);
    }

    public static void StopGame()
    {
        Load();
        if (_available) Call(_stopGameFx);
    }

    public static void Rumble(float intensity, int milliseconds)
    {
        Load();
        if (!_available) return;
        if (_rumble != null)
            Call(_rumble, Java.Lang.Float.ValueOf(intensity), Java.Lang.Integer.ValueOf(milliseconds));
        else if (_oneShot != null)
            Call(_oneShot, Java.Lang.Integer.ValueOf(System.Math.Clamp((int)(intensity * 255f), 0, 255)), Java.Lang.Integer.ValueOf(milliseconds));
    }
}
