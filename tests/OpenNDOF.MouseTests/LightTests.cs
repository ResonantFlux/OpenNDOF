using OpenNDOF.Core.Devices;
using OpenNDOF.UnitTests;

public class LightTests
{
    private sealed class Clock : TimeProvider
    {
        public long Milliseconds;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Milliseconds;
    }

    private readonly Clock _time = new();
    private readonly FakeHidDevice _hid = new() { VendorId = 0x046D, ProductId = 0xC628, OutputReportLength = 2 };

    [Theory]
    [InlineData(0x046D, 0xC626, 2)]
    [InlineData(0x256F, 0xC628, 2)]
    [InlineData(0x046D, 0xC628, 0)]
    [InlineData(0x046D, 0xC628, 1)]
    [InlineData(0x046D, 0xC628, 65)]
    public void UnsupportedDevicesReceiveNoWrites(int vid, int pid, int length)
    {
        var device = new FakeHidDevice { VendorId = vid, ProductId = pid, OutputReportLength = (ushort)length };
        using var light = new NavigatorLight(device);
        Assert.False(light.Supported);
        light.Start(LightTest.On);
        light.Start(LightTest.Pulse);
        light.Tick();
        light.Dispose();
        Assert.Empty(device.OutputReports);
        Assert.Empty(device.FeatureReports);
        Assert.Empty(device.RawReports);
    }

    [Fact]
    public void OptInAndDispose()
    {
        var light = new NavigatorLight(_hid, _time);
        light.Tick();
        Assert.Empty(_hid.OutputReports);
        light.Start(LightTest.On);
        light.Dispose();
        light.Start(LightTest.On);
        Assert.Equal(2, _hid.OutputReports.Count);
        Assert.Equal(new byte[] { 4, 1 }, _hid.OutputReports[0]);
        Assert.Equal(new byte[] { 4, 0 }, _hid.OutputReports[1]);
    }

    [Theory]
    [InlineData(LightTest.Slow, 500)]
    [InlineData(LightTest.Fast, 250)]
    public void BlinkRestoresLevel(LightTest test, int halfPeriod)
    {
        using var light = new NavigatorLight(_hid, _time);
        light.Start(LightTest.Level, 5);
        light.Start(test);
        Assert.Equal(new byte[] { 4, 1 }, _hid.OutputReports.Last());
        _time.Milliseconds = halfPeriod - 1;
        light.Tick();
        Assert.Equal(2, _hid.OutputReports.Count);
        _time.Milliseconds++;
        light.Tick();
        Assert.Equal(0, _hid.OutputReports.Last()[1]);
        _time.Milliseconds = 2 * halfPeriod;
        light.Tick();
        Assert.Equal(new byte[] { 4, 1 }, _hid.OutputReports.Last());
        _time.Milliseconds = 6000;
        light.Tick();
        Assert.False(light.Running);
        Assert.Equal(5, _hid.OutputReports.Last()[1]);
    }

    [Fact]
    public void PulseUsesOnlyOddCodesAndStopsImmediately()
    {
        using var light = new NavigatorLight(_hid, _time);
        light.Start(LightTest.Pulse);
        for (int i = 1; i <= 40; i++)
        {
            _time.Milliseconds = i * 50;
            light.Tick();
        }
        Assert.Equal(8, _hid.OutputReports.Select(r => r[1]).Distinct().Count());
        Assert.All(_hid.OutputReports, report => Assert.Equal(1, report[1] % 2));
        light.Start(LightTest.Off);
        int count = _hid.OutputReports.Count;
        _time.Milliseconds = 3000;
        light.Tick();
        Assert.Equal(count, _hid.OutputReports.Count);
        Assert.Equal(0, _hid.OutputReports.Last()[1]);
    }

    [Fact]
    public void PadsToAdvertisedReportLength()
    {
        var device = new FakeHidDevice { VendorId = 0x046D, ProductId = 0xC628, OutputReportLength = 5 };
        using var light = new NavigatorLight(device);
        light.Start(LightTest.Level, 7);
        Assert.Equal(new byte[] { 4, 7, 0, 0, 0 }, Assert.Single(device.OutputReports));
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Start(LightTest.Level, 16));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FallbackOrStopOnFailure(bool acceptRaw)
    {
        var device = new FakeHidDevice
        {
            VendorId = 0x046D, ProductId = 0xC628, OutputReportLength = 2,
            AcceptOutput = false, AcceptRaw = acceptRaw
        };
        using var light = new NavigatorLight(device, _time);
        light.Start(LightTest.Slow);
        _time.Milliseconds = 500;
        light.Tick();
        Assert.Equal(acceptRaw, light.Running);
        Assert.Single(device.OutputReports);
        Assert.Equal(acceptRaw ? 2 : 1, device.RawReports.Count);
        Assert.Contains(acceptRaw ? "WriteFile" : "failed", light.Status);
        Assert.Empty(device.FeatureReports);
    }
}
