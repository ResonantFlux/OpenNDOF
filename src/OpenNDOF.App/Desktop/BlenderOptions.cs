namespace OpenNDOF.App.Desktop;

public sealed record BlenderOptions
{
    public bool Enabled { get; set; }
    public double Translation { get; set; } = 4;
    public double Rotation { get; set; } = 4;
    public double DeadZone { get; set; } = .05;
    public bool VerticalZoom { get; set; }
    public bool FlipPanX { get; set; }
    public bool FlipPanY { get; set; }
    public bool FlipZoom { get; set; }
    public bool FlipPitch { get; set; }
    public bool FlipYaw { get; set; }
    public bool FlipRoll { get; set; }
    internal bool Valid => Translation is >= .1 and <= 40 && Rotation is >= .1 and <= 40 &&
        DeadZone is >= 0 and <= 1;
}
