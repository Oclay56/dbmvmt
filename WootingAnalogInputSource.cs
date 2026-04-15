using System.Runtime.InteropServices;

internal sealed class WootingAnalogInputSource : IDisposable
{
    private const int WootingKeycodeModeVirtualKey = 2;
    private const int WootingResultOk = 1;

    private readonly ushort _forwardKey;
    private readonly ushort _backwardKey;
    private readonly ushort _leftKey;
    private readonly ushort _rightKey;

    private bool _initialised;
    private int _readErrorCounter;

    public WootingAnalogInputSource(int forwardKey, int backwardKey, int leftKey, int rightKey)
    {
        _forwardKey = checked((ushort)forwardKey);
        _backwardKey = checked((ushort)backwardKey);
        _leftKey = checked((ushort)leftKey);
        _rightKey = checked((ushort)rightKey);

        var initResult = WootingAnalogNative.wooting_analog_initialise();
        if (initResult < 0)
        {
            throw new InvalidOperationException($"wooting_analog_initialise failed ({initResult}).");
        }

        var modeResult = WootingAnalogNative.wooting_analog_set_keycode_mode(WootingKeycodeModeVirtualKey);
        if (modeResult < 0)
        {
            _ = WootingAnalogNative.wooting_analog_uninitialise();
            throw new InvalidOperationException($"wooting_analog_set_keycode_mode failed ({modeResult}).");
        }

        _initialised = true;
    }

    public MovementInput Snapshot()
    {
        if (!_initialised)
        {
            return MovementInput.FromAnalog(0, 0, 0, 0);
        }

        var forward = ReadAnalog(_forwardKey);
        var backward = ReadAnalog(_backwardKey);
        var left = ReadAnalog(_leftKey);
        var right = ReadAnalog(_rightKey);
        return MovementInput.FromAnalog(forward, backward, left, right);
    }

    public void Dispose()
    {
        if (!_initialised)
        {
            return;
        }

        _initialised = false;
        _ = WootingAnalogNative.wooting_analog_uninitialise();
    }

    private float ReadAnalog(ushort key)
    {
        var value = WootingAnalogNative.wooting_analog_read_analog(key);
        if (value >= 0f)
        {
            _readErrorCounter = 0;
            return Math.Clamp(value, 0f, 1f);
        }

        _readErrorCounter++;
        if (_readErrorCounter == 1 || _readErrorCounter % 250 == 0)
        {
            Console.WriteLine($"Wooting analog read warning ({value}) for VK {key}.");
        }

        return 0f;
    }

    private static class WootingAnalogNative
    {
        [DllImport("wooting_analog_wrapper", CallingConvention = CallingConvention.Cdecl)]
        public static extern int wooting_analog_initialise();

        [DllImport("wooting_analog_wrapper", CallingConvention = CallingConvention.Cdecl)]
        public static extern int wooting_analog_uninitialise();

        [DllImport("wooting_analog_wrapper", CallingConvention = CallingConvention.Cdecl)]
        public static extern int wooting_analog_set_keycode_mode(int mode);

        [DllImport("wooting_analog_wrapper", CallingConvention = CallingConvention.Cdecl)]
        public static extern float wooting_analog_read_analog(ushort code);
    }
}
