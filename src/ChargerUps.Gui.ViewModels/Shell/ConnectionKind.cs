namespace ChargerUps.Gui.ViewModels.Shell;

/// <summary>What the window connects through: a bus of the map with an adapter on a COM port, or the simulator.</summary>
public enum ConnectionKind
{
    Modbus,
    Can,
    Simulated,
}
