namespace OpenNDOF.App.Desktop;

public enum Trigger
{
    None, First, Second, Both,
    TxMinus, TxPlus, TyMinus, TyPlus, TzMinus, TzPlus,
    RxMinus, RxPlus, RyMinus, RyPlus, RzMinus, RzPlus
}

public sealed record SystemActions
{
    public Trigger Desktop { get; set; }
    public Trigger Plane { get; set; }
    public Trigger Axis { get; set; }
    public Trigger Radial { get; set; }

    internal bool Any => Desktop != 0 || Plane != 0 || Axis != 0 || Radial != 0;
    internal bool Uses(Trigger t) => t != Trigger.None &&
        (Desktop == t || Plane == t || Axis == t || Radial == t);

    internal bool Valid
    {
        get
        {
            var assigned = new HashSet<Trigger>();
            foreach (var t in new[] { Desktop, Plane, Axis, Radial })
                if (!Enum.IsDefined(t) || (t != Trigger.None && !assigned.Add(t))) return false;
            return true;
        }
    }
}
