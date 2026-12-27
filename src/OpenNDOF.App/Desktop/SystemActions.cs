namespace OpenNDOF.App.Desktop;

public enum Trigger
{
    None, First, Second, Both,
    TxMinus, TxPlus, TyMinus, TyPlus, TzMinus, TzPlus,
    RxMinus, RxPlus, RyMinus, RyPlus, RzMinus, RzPlus
}

public enum SystemCommand { None, Desktop, Plane, Axis, Radial }

public sealed record SystemActions
{
    public Trigger Desktop { get; set; }
    public Trigger Plane { get; set; }
    public Trigger Axis { get; set; }
    public Trigger Radial { get; set; }

    // Keep the four Preview 8 properties readable. New assignments are keyed by input.
    public Dictionary<Trigger, SystemCommand> Inputs { get; set; } = new();

    internal bool Any => Inputs.Count != 0 || Desktop != 0 || Plane != 0 || Axis != 0 || Radial != 0;
    internal bool Uses(Trigger t) => Get(t) != SystemCommand.None;

    internal SystemCommand Get(Trigger t)
    {
        if (t == Trigger.None) return SystemCommand.None;
        if (Inputs.TryGetValue(t, out var command)) return command;
        if (Desktop == t) return SystemCommand.Desktop;
        if (Plane == t) return SystemCommand.Plane;
        if (Axis == t) return SystemCommand.Axis;
        return Radial == t ? SystemCommand.Radial : SystemCommand.None;
    }

    internal void Set(Trigger t, SystemCommand command)
    {
        if (Desktop == t) Desktop = Trigger.None;
        if (Plane == t) Plane = Trigger.None;
        if (Axis == t) Axis = Trigger.None;
        if (Radial == t) Radial = Trigger.None;
        if (command == SystemCommand.None) Inputs.Remove(t);
        else Inputs[t] = command;
    }

    internal bool Valid
    {
        get
        {
            if (Inputs == null || Inputs.Any(p => !Enum.IsDefined(p.Key) || p.Key == Trigger.None ||
                !Enum.IsDefined(p.Value) || p.Value == SystemCommand.None)) return false;
            var assigned = new HashSet<Trigger>(Inputs.Keys);
            foreach (var t in new[] { Desktop, Plane, Axis, Radial })
                if (!Enum.IsDefined(t) || (t != Trigger.None && !assigned.Add(t))) return false;
            return true;
        }
    }
}
