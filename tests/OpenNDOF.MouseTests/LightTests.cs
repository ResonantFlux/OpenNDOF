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
        light.SetMode(LightMode.On);
        light.Alert(LightMode.Fast);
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
        light.SetMode(LightMode.On);
        light.Dispose();
        light.SetMode(LightMode.On);
        Assert.Equal(2, _hid.OutputReports.Count);
        Assert.Equal(new byte[] { 4, 1 }, _hid.OutputReports[0]);
        Assert.Equal(new byte[] { 4, 0 }, _hid.OutputReports[1]);
    }

    [Theory]
    [InlineData(LightMode.Slow, 500)]
    [InlineData(LightMode.Fast, 250)]
    public void AlertRestoresSteadyMode(LightMode test, int halfPeriod)
    {
        using var light = new NavigatorLight(_hid, _time);
        light.SetMode(LightMode.On);
        light.Alert(test);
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
        Assert.Equal(1, _hid.OutputReports.Last()[1]);
    }

    [Theory]
    [InlineData(LightMode.Slow, LightMode.Fast, 500)]
    [InlineData(LightMode.Fast, LightMode.Slow, 250)]
    public void ContinuousBlinkResumesAfterAlert(LightMode normal, LightMode alert, int halfPeriod)
    {
        using var light = new NavigatorLight(_hid, _time);
        light.SetMode(normal);
        _time.Milliseconds = 12000 + halfPeriod;
        light.Tick();
        Assert.True(light.Running);
        Assert.Equal(0, _hid.OutputReports.Last()[1]);
        light.Alert(alert);
        _time.Milliseconds += 5000;
        light.Alert(alert);
        _time.Milliseconds += 1000;
        light.Tick();
        Assert.False(light.AlertActive);
        Assert.True(light.Running);
        _time.Milliseconds += halfPeriod;
        light.Tick();
        Assert.Equal(0, _hid.OutputReports.Last()[1]);
        light.SetMode(LightMode.Off);
        Assert.False(light.Running);
        Assert.All(_hid.OutputReports, report => Assert.InRange((int)report[1], 0, 1));
    }

    [Fact]
    public void OffBetweenAlertsAndImmediateCancellation()
    {
        using var light = new NavigatorLight(_hid, _time);
        light.SetMode(LightMode.Off);
        light.Alert(LightMode.Fast);
        _time.Milliseconds = 6000;
        light.Tick();
        Assert.False(light.Running);
        Assert.Equal(0, _hid.OutputReports.Last()[1]);
        light.Alert(LightMode.Slow);
        light.SetMode(LightMode.Off);
        Assert.False(light.AlertActive);
        Assert.Equal(0, _hid.OutputReports.Last()[1]);
    }

    [Fact]
    public void LightingPersistsAndInvalidFilesFallBackToOff()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            Assert.Equal(new LightingSettings(), LightingSettings.Load(path));
            var settings = new LightingSettings(LightMode.On, true, LightMode.Fast);
            settings.Save(path);
            Assert.Equal(settings, LightingSettings.Load(path));
            settings = settings with { Mode = LightMode.Slow, Alerts = false };
            settings.Save(path);
            Assert.Equal(settings, LightingSettings.Load(path));
            File.WriteAllText(path, """{"Alerts":true,"Mode":98}""");
            Assert.Equal(new LightingSettings(), LightingSettings.Load(path));
            File.WriteAllText(path, "{");
            Assert.Equal(new LightingSettings(), LightingSettings.Load(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void PadsToAdvertisedReportLength()
    {
        var device = new FakeHidDevice { VendorId = 0x046D, ProductId = 0xC628, OutputReportLength = 5 };
        using var light = new NavigatorLight(device);
        light.SetMode(LightMode.On);
        Assert.Equal(new byte[] { 4, 1, 0, 0, 0 }, Assert.Single(device.OutputReports));
        Assert.Throws<ArgumentOutOfRangeException>(() => light.Alert(LightMode.On));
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
        light.SetMode(LightMode.Slow);
        _time.Milliseconds = 500;
        light.Tick();
        Assert.Equal(acceptRaw, light.Running);
        Assert.Single(device.OutputReports);
        Assert.Equal(acceptRaw ? 2 : 1, device.RawReports.Count);
        Assert.Equal(!acceptRaw, light.Failed);
        Assert.Empty(device.FeatureReports);
    }
}
